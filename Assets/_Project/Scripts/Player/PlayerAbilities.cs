using System;
using System.Collections.Generic;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Habilidades que el jugador tiene ahora mismo. La fuente de verdad persistente es el MemoryManager:
    /// al aparecer el jugador, el manager le reenvía todo lo desbloqueado (ver PlayerEvents.Spawned).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Health))]
    public class PlayerAbilities : MonoBehaviour, IProgressionReceiver
    {
        [Tooltip("Para pruebas y escenas de debug. En el juego normal empieza vacío.")]
        [SerializeField] private List<AbilityType> startingAbilities = new List<AbilityType>();

        private readonly HashSet<AbilityType> _owned = new HashSet<AbilityType>();
        private Health _health;
        private int _baseMaxHealth;
        private int _appliedBonus;
        private int _memoryBonus;
        private int _itemBonus;

        public event Action<AbilityType> AbilityGranted;

        public IReadOnlyCollection<AbilityType> Owned => _owned;

        private void Awake()
        {
            _health = GetComponent<Health>();
            _baseMaxHealth = _health.Max;
            foreach (AbilityType ability in startingAbilities)
                if (ability != AbilityType.None) _owned.Add(ability);
        }

        public bool HasAbility(AbilityType ability) => ability == AbilityType.None || _owned.Contains(ability);

        public void GrantAbility(AbilityType ability)
        {
            if (ability == AbilityType.None) return;
            if (_owned.Add(ability)) AbilityGranted?.Invoke(ability);
        }

        /// <summary>PV extra de los recuerdos (lo envía el MemoryManager).</summary>
        public void SetBonusMaxHealth(int totalBonus)
        {
            _memoryBonus = Mathf.Max(0, totalBonus);
            ApplyBonus();
        }

        /// <summary>PV extra de los objetos (Páginas Perdidas); total acumulado, no incremento.</summary>
        public void SetItemBonusMaxHealth(int totalBonus)
        {
            _itemBonus = Mathf.Max(0, totalBonus);
            ApplyBonus();
        }

        /// <summary>PV extra de los amuletos equipados (lo envía el CharmManager); total, no incremento.</summary>
        public void SetCharmBonusMaxHealth(int totalBonus)
        {
            _charmBonus = Mathf.Max(0, totalBonus);
            ApplyBonus();
        }

        private int _charmBonus;

        private void ApplyBonus()
        {
            int totalBonus = _memoryBonus + _itemBonus + _charmBonus;
            if (totalBonus == _appliedBonus) return;
            _appliedBonus = totalBonus;
            _health.SetMaxHealth(_baseMaxHealth + totalBonus);
        }

        [ContextMenu("Debug/Conceder todas las habilidades")]
        private void DebugGrantAll()
        {
            foreach (AbilityType ability in (AbilityType[])Enum.GetValues(typeof(AbilityType)))
                GrantAbility(ability);
        }
    }
}
