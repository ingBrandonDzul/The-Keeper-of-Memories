using System.Collections.Generic;
using System.Linq;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using KeeperOfMemories.Equipment;
using KeeperOfMemories.Gameplay;
using UnityEngine;

namespace KeeperOfMemories.Quests
{
    /// <summary>Una misión en la partida guardada.</summary>
    [System.Serializable]
    public class QuestSaveEntry
    {
        public string id;
        public int state;
        public int kills;
    }

    /// <summary>
    /// Estado de las misiones secundarias, desacoplado por eventos: escucha MaterialBag.ItemAdded (recolección y
    /// entregas de recuerdos) y CombatEvents.EnemyKilled + QuestTarget (derrotas), y emite QuestEvents. Los NPC
    /// solo llaman a <see cref="Start"/> y <see cref="TurnIn"/>. Estático como PlayerProgress: el progreso
    /// sobrevive a los cambios de escena (backtracking entre la Aldea, el Bosque y el Castillo) y se borra en una
    /// partida nueva.
    /// </summary>
    public static class QuestManager
    {
        /// <summary>Carpeta de Resources con los QuestSO (la rellena Build Expanded World).</summary>
        public const string ResourcesFolder = "Quests";

        private sealed class Record
        {
            public QuestSO Quest;
            public QuestState State;
            public int Kills;
        }

        private static readonly Dictionary<string, Record> Records = new Dictionary<string, Record>();
        private static QuestSO[] _catalog;
        private static bool _subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Records.Clear();
            _catalog = null;
            _subscribed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            MaterialBag.ItemAdded += OnItemAdded;
            CombatEvents.EnemyKilled += OnEnemyKilled;
            PlayerProgress.GameReset += Records.Clear;
        }

        #region Consulta

        /// <summary>Todas las misiones del juego (Resources/Quests).</summary>
        public static IReadOnlyList<QuestSO> Catalog
        {
            get
            {
                if (_catalog == null) _catalog = Resources.LoadAll<QuestSO>(ResourcesFolder).OrderBy(q => q.Title).ToArray();
                return _catalog;
            }
        }

        public static QuestState GetState(QuestSO quest)
        {
            if (quest == null || !Records.TryGetValue(quest.Id, out Record record)) return QuestState.NotStarted;
            Refresh(record, false);
            return record.State;
        }

        /// <summary>Progreso actual del objetivo (materiales en la bolsa o enemigos derrotados desde que se aceptó).</summary>
        public static int GetProgress(QuestSO quest)
        {
            if (quest == null) return 0;
            if (quest.Objective != QuestObjective.Defeat) return Mathf.Min(quest.RequiredAmount, MaterialBag.Count(quest.TargetId));
            return Records.TryGetValue(quest.Id, out Record record) ? Mathf.Min(quest.RequiredAmount, record.Kills) : 0;
        }

        public static string ProgressLabel(QuestSO quest) => $"{GetProgress(quest)}/{quest.RequiredAmount}";

        public static bool CanTurnIn(QuestSO quest) => GetState(quest) == QuestState.ReadyToTurnIn;

        /// <summary>Misiones aceptadas que aún no se han entregado (para el diario).</summary>
        public static IEnumerable<QuestSO> Active =>
            Records.Values.Where(r => r.State == QuestState.Active || r.State == QuestState.ReadyToTurnIn).Select(r => r.Quest);

        public static IEnumerable<QuestSO> Completed => Records.Values.Where(r => r.State == QuestState.Completed).Select(r => r.Quest);

        /// <summary>Misiones entregadas (cuenta para el Final Verdadero).</summary>
        public static int CompletedCount => Records.Values.Count(r => r.State == QuestState.Completed);

        public static List<QuestSaveEntry> CaptureState() =>
            Records.Values.Select(r => new QuestSaveEntry { id = r.Quest.Id, state = (int)r.State, kills = r.Kills }).ToList();

        /// <summary>Restaura sin avisos. Llamar después de MaterialBag.RestoreState (el progreso se recalcula).</summary>
        public static void RestoreState(List<QuestSaveEntry> entries)
        {
            Records.Clear();
            if (entries == null) return;
            foreach (QuestSaveEntry entry in entries)
            {
                QuestSO quest = Catalog.FirstOrDefault(q => q != null && q.Id == entry.id);
                if (quest == null) continue;
                var record = new Record { Quest = quest, State = (QuestState)entry.state, Kills = Mathf.Max(0, entry.kills) };
                Records[quest.Id] = record;
                Refresh(record, false);
            }
        }

        #endregion

        #region Acciones

        /// <summary>Acepta la misión. Si ya se cumple (llevabas los materiales), queda lista para entregar.</summary>
        public static bool Start(QuestSO quest)
        {
            if (quest == null || Records.ContainsKey(quest.Id)) return false;
            var record = new Record { Quest = quest, State = QuestState.Active };
            Records[quest.Id] = record;
            AudioManager.PlaySfx(Sfx.UiClick);
            GameNotifications.Post($"Misión: {quest.Title}", Objective(quest));
            QuestEvents.RaiseStarted(quest);
            Refresh(record, true);
            return true;
        }

        /// <summary>Entrega la misión cumplida y reparte las recompensas. False si aún no está lista.</summary>
        public static bool TurnIn(QuestSO quest)
        {
            if (!CanTurnIn(quest)) return false;
            Record record = Records[quest.Id];
            if (quest.ConsumeOnTurnIn && quest.Objective != QuestObjective.Defeat)
                MaterialBag.TrySpend(quest.TargetId, quest.RequiredAmount);
            record.State = QuestState.Completed;

            if (quest.RewardCoins > 0) PlayerProgress.AddCoins(quest.RewardCoins);
            if (quest.RewardScore > 0) ScoreManager.Add(quest.RewardScore);
            for (int i = 0; i < quest.RewardPotionCapacity; i++) PlayerProgress.UpgradePotionCapacity();
            if (quest.RewardPotionCapacity > 0) PlayerProgress.RefillPotions();
            if (quest.RewardCharmSlots > 0) CharmManager.AddSlots(quest.RewardCharmSlots, false);
            if (quest.RewardCharm != null) CharmManager.Acquire(quest.RewardCharm, false);
            if (quest.RewardWeapon != null) WeaponSystem.Acquire(quest.RewardWeapon, false, false);

            AudioManager.PlaySfx(Sfx.Checkpoint);
            GameNotifications.Post($"Misión completada: {quest.Title}", quest.RewardSummary);
            QuestEvents.RaiseCompleted(quest);
            return true;
        }

        /// <summary>Texto del objetivo para avisos y el diario ("Reúne Hierro Estelar 1/3").</summary>
        public static string Objective(QuestSO quest)
        {
            if (quest == null) return string.Empty;
            string target = MaterialBag.DisplayName(quest.TargetId);
            switch (quest.Objective)
            {
                case QuestObjective.Defeat: return $"Derrota {quest.RequiredAmount} · {ProgressLabel(quest)}";
                case QuestObjective.Deliver: return $"Encuentra: {target} · llévaselo a {quest.GiverName}";
                default: return $"Reúne {target} · {ProgressLabel(quest)}";
            }
        }

        #endregion

        #region Eventos

        private static void OnItemAdded(string id, int amount, int total)
        {
            foreach (Record record in Records.Values.ToArray())
                if (record.State != QuestState.Completed && record.Quest.Objective != QuestObjective.Defeat && record.Quest.TargetId == id)
                    Refresh(record, true);
        }

        private static void OnEnemyKilled(GameObject enemy, Vector2 position)
        {
            if (enemy == null || !enemy.TryGetComponent(out QuestTarget target)) return;
            foreach (Record record in Records.Values.ToArray())
            {
                if (record.State != QuestState.Active || record.Quest.Objective != QuestObjective.Defeat) continue;
                if (record.Quest.TargetId != target.TargetId) continue;
                record.Kills++;
                Refresh(record, true);
            }
        }

        /// <summary>
        /// Recalcula el estado. Una misión de recolección vuelve a "en curso" si se gastaron los materiales
        /// (p. ej., en la forja) antes de entregarla.
        /// </summary>
        private static void Refresh(Record record, bool notify)
        {
            if (record.State == QuestState.Completed) return;
            QuestSO quest = record.Quest;
            int progress = GetProgress(quest);
            bool done = progress >= quest.RequiredAmount;
            QuestState before = record.State;
            record.State = done ? QuestState.ReadyToTurnIn : QuestState.Active;
            if (!notify) return;

            if (record.State == QuestState.ReadyToTurnIn && before != QuestState.ReadyToTurnIn)
            {
                AudioManager.PlaySfx(Sfx.SealOpen, 0.6f, 1.2f);
                GameNotifications.Post($"{quest.Title} · lista", $"Vuelve con {quest.GiverName}");
                QuestEvents.RaiseReadyToTurnIn(quest);
            }
            else if (record.State == QuestState.Active && progress > 0)
            {
                GameNotifications.Post(quest.Title, Objective(quest));
                QuestEvents.RaiseProgressed(quest, progress, quest.RequiredAmount);
            }
        }

        #endregion
    }
}
