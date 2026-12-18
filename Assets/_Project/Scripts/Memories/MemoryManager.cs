using System;
using System.Collections.Generic;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Memories
{
    /// <summary>Estado serializable de las memorias, para el sistema de guardado.</summary>
    [Serializable]
    public class MemorySaveData
    {
        public List<string> unlockedMemoryIds = new List<string>();
        public bool truthRevealed;
    }

    /// <summary>
    /// Fuente de verdad de la progresión narrativa: qué recuerdos se recuperaron y qué habilidades dan.
    /// - Desbloquear un recuerdo emite <see cref="MemoryEvents"/> para la UI y concede sus habilidades al jugador.
    /// - El jugador se registra solo con <see cref="PlayerEvents.Spawned"/>: al cambiar de escena o reaparecer,
    ///   el manager le reenvía todas las habilidades sin emitir eventos de UI.
    /// Persiste entre escenas; colócalo una vez en la escena de arranque.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class MemoryManager : PersistentSingleton<MemoryManager>
    {
        [Tooltip("Todos los recuerdos del juego. Un recuerdo fuera de esta lista no se puede cargar de una partida.")]
        [SerializeField] private MemorySO[] memoryDatabase = Array.Empty<MemorySO>();
        [SerializeField] private bool logUnlocks = true;

        private readonly Dictionary<string, MemorySO> _byId = new Dictionary<string, MemorySO>();
        private readonly HashSet<string> _unlockedIds = new HashSet<string>();
        private readonly List<MemorySO> _unlocked = new List<MemorySO>();
        private readonly HashSet<AbilityType> _abilities = new HashSet<AbilityType>();
        private IProgressionReceiver _player;
        private bool _truthRevealed;

        public IReadOnlyList<MemorySO> UnlockedMemories => _unlocked;
        public IReadOnlyCollection<AbilityType> UnlockedAbilities => _abilities;
        public int RequiredCount { get; private set; }
        public int RecoveredRequiredCount { get; private set; }
        public bool TruthRevealed => _truthRevealed;

        protected override void Awake()
        {
            base.Awake();
            if (IsDuplicate) return;
            BuildDatabase();
            // CONTINUAR desde el menú: los recuerdos de la partida esperan a que exista el manager.
            if (SaveSystem.TryConsumePendingMemories(out MemorySaveData pending)) RestoreState(pending);
        }

        private void OnEnable()
        {
            PlayerEvents.Spawned += OnPlayerSpawned;
            PlayerEvents.Despawned += OnPlayerDespawned;
        }

        private void OnDisable()
        {
            PlayerEvents.Spawned -= OnPlayerSpawned;
            PlayerEvents.Despawned -= OnPlayerDespawned;
        }

        private void BuildDatabase()
        {
            _byId.Clear();
            RequiredCount = 0;
            foreach (MemorySO memory in memoryDatabase)
            {
                if (memory == null) continue;
                if (_byId.ContainsKey(memory.Id))
                {
                    Debug.LogError($"[MemoryManager] Id de memoria duplicado '{memory.Id}' ({memory.name}).", memory);
                    continue;
                }
                _byId.Add(memory.Id, memory);
                if (memory.RequiredForTruth) RequiredCount++;
            }
        }

        #region Consultas

        public bool IsUnlocked(MemorySO memory) => memory != null && _unlockedIds.Contains(memory.Id);
        public bool IsUnlocked(string memoryId) => _unlockedIds.Contains(memoryId);
        public bool HasAbility(AbilityType ability) => ability == AbilityType.None || _abilities.Contains(ability);
        public bool TryGetMemory(string memoryId, out MemorySO memory) => _byId.TryGetValue(memoryId, out memory);

        #endregion

        #region Desbloqueo

        /// <summary>Recupera un recuerdo (al purificar un Libro Maldito). Devuelve false si ya estaba.</summary>
        public bool Unlock(MemorySO memory)
        {
            if (memory == null) return false;
            if (!_byId.ContainsKey(memory.Id))
            {
                Debug.LogWarning($"[MemoryManager] '{memory.name}' no está en memoryDatabase; se registra igualmente.", memory);
                _byId.Add(memory.Id, memory);
                if (memory.RequiredForTruth) RequiredCount++;
            }

            if (!AddUnlocked(memory)) return false;
            if (logUnlocks) Debug.Log($"[MemoryManager] Recuerdo recuperado: {memory.Title} ({memory.Id})", memory);

            MemoryEvents.RaiseMemoryUnlocked(memory);
            foreach (AbilityType ability in memory.GrantedAbilities)
            {
                if (ability == AbilityType.None || !_abilities.Add(ability)) continue;
                if (HasPlayer) _player.GrantAbility(ability);
                MemoryEvents.RaiseAbilityGranted(ability, memory);
            }
            PushBonusHealth();

            MemoryEvents.RaiseProgressChanged(RecoveredRequiredCount, RequiredCount);
            CheckTruth();
            return true;
        }

        private bool AddUnlocked(MemorySO memory)
        {
            if (!_unlockedIds.Add(memory.Id)) return false;
            _unlocked.Add(memory);
            if (memory.RequiredForTruth) RecoveredRequiredCount++;
            return true;
        }

        private void CheckTruth()
        {
            if (_truthRevealed || RequiredCount == 0 || RecoveredRequiredCount < RequiredCount) return;
            _truthRevealed = true;
            MemoryEvents.RaiseTruthRevealed();
        }

        #endregion

        #region Jugador

        private bool HasPlayer => _player != null && !(_player is UnityEngine.Object unityObject && unityObject == null);

        private void OnPlayerSpawned(IProgressionReceiver player)
        {
            _player = player;
            foreach (AbilityType ability in _abilities) _player.GrantAbility(ability);
            PushBonusHealth();
        }

        private void OnPlayerDespawned(IProgressionReceiver player)
        {
            if (ReferenceEquals(_player, player)) _player = null;
        }

        private void PushBonusHealth()
        {
            if (!HasPlayer) return;
            int bonus = 0;
            foreach (MemorySO memory in _unlocked) bonus += memory.BonusMaxHealth;
            _player.SetBonusMaxHealth(bonus);
        }

        #endregion

        #region Guardado

        public MemorySaveData CaptureState()
        {
            var data = new MemorySaveData { truthRevealed = _truthRevealed };
            foreach (MemorySO memory in _unlocked) data.unlockedMemoryIds.Add(memory.Id);
            return data;
        }

        /// <summary>Restaura sin emitir MemoryUnlocked (no debe abrirse el panel narrativo al cargar).</summary>
        public void RestoreState(MemorySaveData data)
        {
            _unlockedIds.Clear();
            _unlocked.Clear();
            _abilities.Clear();
            RecoveredRequiredCount = 0;
            _truthRevealed = data != null && data.truthRevealed;

            if (data != null)
            {
                foreach (string id in data.unlockedMemoryIds)
                {
                    if (!_byId.TryGetValue(id, out MemorySO memory))
                    {
                        Debug.LogWarning($"[MemoryManager] El guardado referencia un recuerdo desconocido '{id}'.");
                        continue;
                    }
                    if (!AddUnlocked(memory)) continue;
                    foreach (AbilityType ability in memory.GrantedAbilities)
                        if (ability != AbilityType.None) _abilities.Add(ability);
                }
            }

            if (HasPlayer)
            {
                foreach (AbilityType ability in _abilities) _player.GrantAbility(ability);
                PushBonusHealth();
            }
            MemoryEvents.RaiseProgressChanged(RecoveredRequiredCount, RequiredCount);
        }

        #endregion

        [ContextMenu("Debug/Recuperar todos los recuerdos")]
        private void DebugUnlockAll()
        {
            if (!Application.isPlaying) return;
            foreach (MemorySO memory in memoryDatabase) Unlock(memory);
        }
    }
}
