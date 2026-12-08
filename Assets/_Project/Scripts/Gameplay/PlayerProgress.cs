using System;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using KeeperOfMemories.Memories;
using KeeperOfMemories.Player;
using UnityEngine;

namespace KeeperOfMemories.Gameplay
{
    /// <summary>
    /// Progreso de la partida que no son recuerdos: objetos recogidos, punto de control y bonificaciones.
    /// Estático (sobrevive a los cambios de escena) y se aplica al jugador cada vez que aparece.
    /// </summary>
    public static class PlayerProgress
    {
        public const int HealthPerLostPage = 20;
        public const float AttackSpeedPerClockShard = 0.15f;
        public const float DamagePerInkAmulet = 0.25f;

        private static readonly HashSet<string> CollectedIds = new HashSet<string>();
        private static readonly HashSet<string> LitCheckpoints = new HashSet<string>();
        private static bool _subscribed;

        public static int LostPages { get; private set; }
        public static int ClockShards { get; private set; }
        public static float AttackSpeedMultiplier => 1f + ClockShards * AttackSpeedPerClockShard;
        public static int InkAmulets { get; private set; }
        public static float DamageMultiplier => 1f + InkAmulets * DamagePerInkAmulet;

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
            LostPages = 0;
            ClockShards = 0;
            InkAmulets = 0;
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

        public static bool IsCheckpointLit(string id) => LitCheckpoints.Contains(id);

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
