using KeeperOfMemories.Equipment;
using UnityEngine;

namespace KeeperOfMemories.Quests
{
    public enum QuestObjective
    {
        /// <summary>Reunir <c>requiredAmount</c> del material <c>targetId</c> (cuenta lo que ya llevas encima).</summary>
        Collect = 0,
        /// <summary>Derrotar <c>requiredAmount</c> enemigos con un QuestTarget de id <c>targetId</c> tras aceptarla.</summary>
        Defeat = 1,
        /// <summary>Encontrar un recuerdo (objeto único <c>targetId</c>) y devolvérselo a quien lo pidió.</summary>
        Deliver = 2,
    }

    /// <summary>
    /// Misión secundaria. Solo datos: el QuestManager sigue el progreso escuchando eventos (MaterialBag.ItemAdded,
    /// CombatEvents.EnemyKilled) y el NPCInteractable la ofrece y la entrega. Las recompensas se reparten al
    /// entregarla. Los assets viven en Resources/Quests (el diario de misiones los lista en cualquier escena).
    /// </summary>
    [CreateAssetMenu(fileName = "QST_New", menuName = "Keeper of Memories/Misión secundaria", order = 20)]
    public class QuestSO : ScriptableObject
    {
        [Tooltip("Id estable (guardado). Vacío = nombre del asset.")]
        [SerializeField] private string questId;
        [SerializeField] private string title = "Misión";
        [SerializeField, TextArea(2, 4)] private string description;
        [Tooltip("Quien la encarga (aparece en el diario).")]
        [SerializeField] private string giverName = "Aldeano";

        [Header("Objetivo")]
        [SerializeField] private QuestObjective objective = QuestObjective.Collect;
        [Tooltip("Collect / Deliver: id del material (MaterialBag). Defeat: id del QuestTarget de los enemigos.")]
        [SerializeField] private string targetId;
        [SerializeField, Min(1)] private int requiredAmount = 1;
        [Tooltip("Al entregarla se quitan los materiales del objetivo de la bolsa.")]
        [SerializeField] private bool consumeOnTurnIn = true;

        [Header("Diálogo")]
        [SerializeField, TextArea(2, 4)] private string[] offerLines = { "..." };
        [Tooltip("Mientras sigue en curso. {progress} se sustituye por \"2/3\".")]
        [SerializeField, TextArea(2, 4)] private string[] progressLines = { "... ({progress})" };
        [SerializeField, TextArea(2, 4)] private string[] completeLines = { "Gracias." };

        [Header("Recompensas")]
        [SerializeField, Min(0)] private int rewardCoins;
        [SerializeField] private CharmSO rewardCharm;
        [SerializeField] private WeaponSO rewardWeapon;
        [SerializeField, Range(0, 3)] private int rewardCharmSlots;
        [SerializeField, Range(0, 2)] private int rewardPotionCapacity;
        [SerializeField, Min(0)] private int rewardScore = 300;

        public string Id => string.IsNullOrEmpty(questId) ? name : questId;
        public string Title => title;
        public string Description => description;
        public string GiverName => giverName;
        public QuestObjective Objective => objective;
        public string TargetId => targetId;
        public int RequiredAmount => Mathf.Max(1, requiredAmount);
        public bool ConsumeOnTurnIn => consumeOnTurnIn;
        public string[] OfferLines => offerLines;
        public string[] ProgressLines => progressLines;
        public string[] CompleteLines => completeLines;
        public int RewardCoins => rewardCoins;
        public CharmSO RewardCharm => rewardCharm;
        public WeaponSO RewardWeapon => rewardWeapon;
        public int RewardCharmSlots => rewardCharmSlots;
        public int RewardPotionCapacity => rewardPotionCapacity;
        public int RewardScore => rewardScore;

        /// <summary>Texto corto de las recompensas para el diario ("80 monedas · Lágrima de Ámbar").</summary>
        public string RewardSummary
        {
            get
            {
                var parts = new System.Collections.Generic.List<string>();
                if (rewardCoins > 0) parts.Add($"{rewardCoins} monedas");
                if (rewardCharm != null) parts.Add(rewardCharm.DisplayName);
                if (rewardWeapon != null) parts.Add(rewardWeapon.DisplayName);
                if (rewardCharmSlots > 0) parts.Add($"+{rewardCharmSlots} ranura de amuleto");
                if (rewardPotionCapacity > 0) parts.Add($"+{rewardPotionCapacity} poción en la bolsa");
                return parts.Count > 0 ? string.Join(" · ", parts) : "Gratitud";
            }
        }

#if UNITY_EDITOR
        /// <summary>Solo para el generador de contenido del editor (KeeperGameBuilder.RpgData).</summary>
        public void EditorConfigure(string id, string questTitle, string text, string giver, QuestObjective type,
                                    string target, int amount, bool consume, string[] offer, string[] progress,
                                    string[] complete, int coins, CharmSO charm, WeaponSO weapon, int slots,
                                    int potionCapacity, int score)
        {
            questId = id;
            title = questTitle;
            description = text;
            giverName = giver;
            objective = type;
            targetId = target;
            requiredAmount = amount;
            consumeOnTurnIn = consume;
            offerLines = offer;
            progressLines = progress;
            completeLines = complete;
            rewardCoins = coins;
            rewardCharm = charm;
            rewardWeapon = weapon;
            rewardCharmSlots = slots;
            rewardPotionCapacity = potionCapacity;
            rewardScore = score;
        }
#endif
    }
}
