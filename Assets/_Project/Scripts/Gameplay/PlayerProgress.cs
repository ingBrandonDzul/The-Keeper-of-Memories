using System;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>Sección de PlayerProgress en la partida guardada (SaveSystem).</summary>
    [Serializable]
    public class ProgressSaveData
    {
        public List<string> collectedIds = new List<string>();
        public List<string> litCheckpoints = new List<string>();
        public List<string> defeatedBosses = new List<string>();
        public int lostPages;
        public int clockShards;
        public int inkAmulets;
        public int potions = 1;
        public int coins;
        public int potionCapacityUpgrades;
        public int potionHealUpgrades;
        public bool hasCheckpoint;
        public string checkpointScene;
        public string checkpointId;
        public float checkpointX;
        public float checkpointY;
    }

    /// <summary>
    /// Progreso de la partida que no son recuerdos: objetos recogidos, inventario (pociones y monedas),
    /// punto de control y bonificaciones. Estático (sobrevive a los cambios de escena) y se aplica al
    /// jugador cada vez que aparece.
    /// </summary>
    public static class PlayerProgress
    {
        public const int HealthPerLostPage = 20;
        public const float AttackSpeedPerClockShard = 0.15f;
        public const float DamagePerInkAmulet = 0.25f;
        /// <summary>Pociones de Éter que caben en la bolsa al empezar (la Herbolaria la agranda).</summary>
        public const int BaseMaxPotions = 5;
        /// <summary>Tope de la bolsa con todas las mejoras de la Herbolaria.</summary>
        public const int MaxPotionCapacityUpgrades = 3;
        /// <summary>PV que cura cada poción sin mejoras.</summary>
        public const int BasePotionHeal = 50;
        /// <summary>PV extra por cada destilado de la Herbolaria.</summary>
        public const int PotionHealPerUpgrade = 15;
        public const int MaxPotionHealUpgrades = 3;
        /// <summary>Precio de una poción en las velas encendidas.</summary>
        public const int PotionPrice = 30;
        public const int MaxCoins = 9999;

        private static readonly HashSet<string> CollectedIds = new HashSet<string>();
        private static readonly HashSet<string> LitCheckpoints = new HashSet<string>();
        private static readonly HashSet<string> DefeatedBosses = new HashSet<string>();
        private static bool _subscribed;

        public static int LostPages { get; private set; }
        public static int ClockShards { get; private set; }
        public static float AttackSpeedMultiplier => 1f + ClockShards * AttackSpeedPerClockShard;
        public static int InkAmulets { get; private set; }
        public static float DamageMultiplier => 1f + InkAmulets * DamagePerInkAmulet;
        /// <summary>Pociones de Éter en la bolsa (se beben con R / LT).</summary>
        public static int Potions { get; private set; }
        /// <summary>Monedas de Memoria (sueltan los enemigos; se gastan en pociones).</summary>
        public static int Coins { get; private set; }
        public static bool PotionsFull => Potions >= MaxPotions;

        /// <summary>Mejoras de la bolsa de pociones compradas a la Herbolaria (o dadas por misiones).</summary>
        public static int PotionCapacityUpgrades { get; private set; }
        /// <summary>Mejoras de curación compradas a la Herbolaria.</summary>
        public static int PotionHealUpgrades { get; private set; }
        /// <summary>Pociones de Éter que caben en la bolsa.</summary>
        public static int MaxPotions => BaseMaxPotions + PotionCapacityUpgrades;
        /// <summary>PV que cura cada poción.</summary>
        public static int PotionHeal => BasePotionHeal + PotionHealUpgrades * PotionHealPerUpgrade;

        /// <summary>Multiplica las monedas recogidas (lo fija el CharmManager con los amuletos equipados).</summary>
        public static float CoinGainMultiplier { get; set; } = 1f;

        /// <summary>Nueva partida desde el menú: los sistemas con estado propio (amuletos, armas, misiones) se reinician.</summary>
        public static event Action GameReset;

        public static bool HasCheckpoint { get; private set; }
        public static string CheckpointScene { get; private set; }
        public static Vector2 CheckpointPosition { get; private set; }
        public static string CheckpointId { get; private set; }

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ResetData();
            Changed = null;
            GameReset = null;
            _subscribed = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            PlayerEvents.Spawned += ApplyTo;
        }

        private static void ResetData()
        {
            CollectedIds.Clear();
            LitCheckpoints.Clear();
            DefeatedBosses.Clear();
            LostPages = 0;
            ClockShards = 0;
            InkAmulets = 0;
            Potions = 1; // empieza con una poción para enseñar el sistema
            Coins = 0;
            PotionCapacityUpgrades = 0;
            PotionHealUpgrades = 0;
            CoinGainMultiplier = 1f;
            HasCheckpoint = false;
            CheckpointScene = null;
            CheckpointId = null;
            CheckpointPosition = Vector2.zero;
        }

        /// <summary>Nueva partida desde el menú: borra objetos, puntos de control y recuerdos.</summary>
        public static void NewGame()
        {
            ResetData();
            ScoreManager.NewGame();
            if (MemoryManager.HasInstance) MemoryManager.Instance.RestoreState(null);
            GameReset?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>Herbolaria: una casilla más en la bolsa. Devuelve false si ya está al máximo.</summary>
        public static bool UpgradePotionCapacity()
        {
            if (PotionCapacityUpgrades >= MaxPotionCapacityUpgrades) return false;
            PotionCapacityUpgrades++;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Herbolaria: cada poción cura más. Devuelve false si ya está al máximo.</summary>
        public static bool UpgradePotionHeal()
        {
            if (PotionHealUpgrades >= MaxPotionHealUpgrades) return false;
            PotionHealUpgrades++;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Llena la bolsa de pociones (descanso en la cabaña de la Aldea, recompensas).</summary>
        public static void RefillPotions()
        {
            if (Potions >= MaxPotions) return;
            Potions = MaxPotions;
            Changed?.Invoke();
        }

        public static bool IsCollected(string id) => !string.IsNullOrEmpty(id) && CollectedIds.Contains(id);

        public static void MarkCollected(string id)
        {
            if (!string.IsNullOrEmpty(id)) CollectedIds.Add(id);
        }

        public static void AddLostPage()
        {
            LostPages++;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        public static void AddClockShard()
        {
            ClockShards++;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        public static void AddInkAmulet()
        {
            InkAmulets++;
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        /// <summary>Guarda una poción en la bolsa. Devuelve false si está llena.</summary>
        public static bool AddPotion()
        {
            if (PotionsFull) return false;
            Potions++;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Gasta una poción (al tragarla). Devuelve false si no quedaba ninguna.</summary>
        public static bool ConsumePotion()
        {
            if (Potions <= 0) return false;
            Potions--;
            Changed?.Invoke();
            return true;
        }

        public static void AddCoins(int amount)
        {
            if (amount <= 0) return;
            Coins = Mathf.Min(MaxCoins, Coins + amount);
            Changed?.Invoke();
        }

        /// <summary>Paga si alcanza. Devuelve false (sin cobrar) si no hay monedas suficientes.</summary>
        public static bool TrySpendCoins(int amount)
        {
            if (amount < 0 || Coins < amount) return false;
            Coins -= amount;
            Changed?.Invoke();
            return true;
        }

        public static bool IsCheckpointLit(string id) => LitCheckpoints.Contains(id);

        /// <summary>Jefes de zona vencidos (no reaparecen y sus puertas quedan abiertas).</summary>
        public static bool IsBossDefeated(string id) => !string.IsNullOrEmpty(id) && DefeatedBosses.Contains(id);

        public static void MarkBossDefeated(string id)
        {
            if (string.IsNullOrEmpty(id) || !DefeatedBosses.Add(id)) return;
            Changed?.Invoke();
        }

        public static int DefeatedBossCount => DefeatedBosses.Count;

        /// <summary>Descanso en una vela: vida al máximo y bolsa de pociones llena.</summary>
        public static void Rest(Combat.Health health)
        {
            if (health != null && health.IsAlive && health.Current < health.Max) health.Heal(health.Max);
            if (Potions < MaxPotions)
            {
                Potions = MaxPotions;
                Changed?.Invoke();
            }
        }

        public static void SetCheckpoint(string scene, string id, Vector2 position)
        {
            if (!string.IsNullOrEmpty(id) && !LitCheckpoints.Contains(id)) ScoreManager.Add(ScoreManager.CheckpointPoints);
            HasCheckpoint = true;
            CheckpointScene = scene;
            CheckpointId = id;
            CheckpointPosition = position;
            LitCheckpoints.Add(id);
            Changed?.Invoke();
        }

        /// <summary>Al pasar de nivel, el punto de control anterior deja de valer.</summary>
        public static void ClearCheckpoint()
        {
            HasCheckpoint = false;
            CheckpointScene = null;
            CheckpointId = null;
        }

        #region Guardado

        public static ProgressSaveData CaptureState() => new ProgressSaveData
        {
            collectedIds = new List<string>(CollectedIds),
            litCheckpoints = new List<string>(LitCheckpoints),
            defeatedBosses = new List<string>(DefeatedBosses),
            lostPages = LostPages,
            clockShards = ClockShards,
            inkAmulets = InkAmulets,
            potions = Potions,
            coins = Coins,
            potionCapacityUpgrades = PotionCapacityUpgrades,
            potionHealUpgrades = PotionHealUpgrades,
            hasCheckpoint = HasCheckpoint,
            checkpointScene = CheckpointScene,
            checkpointId = CheckpointId,
            checkpointX = CheckpointPosition.x,
            checkpointY = CheckpointPosition.y,
        };

        /// <summary>Restaura sin sumar puntaje ni emitir avisos (lo llama SaveSystem tras NewGame).</summary>
        public static void RestoreState(ProgressSaveData data)
        {
            if (data == null) return;
            CollectedIds.Clear();
            LitCheckpoints.Clear();
            DefeatedBosses.Clear();
            if (data.collectedIds != null) CollectedIds.UnionWith(data.collectedIds);
            if (data.litCheckpoints != null) LitCheckpoints.UnionWith(data.litCheckpoints);
            if (data.defeatedBosses != null) DefeatedBosses.UnionWith(data.defeatedBosses);
            LostPages = Mathf.Max(0, data.lostPages);
            ClockShards = Mathf.Max(0, data.clockShards);
            InkAmulets = Mathf.Max(0, data.inkAmulets);
            PotionCapacityUpgrades = Mathf.Clamp(data.potionCapacityUpgrades, 0, MaxPotionCapacityUpgrades);
            PotionHealUpgrades = Mathf.Clamp(data.potionHealUpgrades, 0, MaxPotionHealUpgrades);
            Potions = Mathf.Clamp(data.potions, 0, MaxPotions);
            Coins = Mathf.Clamp(data.coins, 0, MaxCoins);
            HasCheckpoint = data.hasCheckpoint && !string.IsNullOrEmpty(data.checkpointScene);
            CheckpointScene = HasCheckpoint ? data.checkpointScene : null;
            CheckpointId = HasCheckpoint ? data.checkpointId : null;
            CheckpointPosition = new Vector2(data.checkpointX, data.checkpointY);
            ApplyToCurrentPlayer();
            Changed?.Invoke();
        }

        #endregion

        private static void ApplyToCurrentPlayer()
        {
            if (PlayerEvents.PlayerTransform == null) return;
            var abilities = PlayerEvents.PlayerTransform.GetComponent<PlayerAbilities>();
            if (abilities != null) ApplyTo(abilities);
        }

        private static void ApplyTo(IProgressionReceiver receiver)
        {
            if (!(receiver is Component component) || component == null) return;
            if (component.TryGetComponent(out PlayerAbilities abilities))
                abilities.SetItemBonusMaxHealth(LostPages * HealthPerLostPage);
            if (component.TryGetComponent(out PlayerCombat combat))
            {
                combat.AttackSpeedMultiplier = AttackSpeedMultiplier;
                combat.DamageMultiplier = DamageMultiplier;
            }
        }
    }
}
