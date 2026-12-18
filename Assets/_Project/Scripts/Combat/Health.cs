using System;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Combat
{
    /// <summary>Vida reutilizable por el jugador y los enemigos. Solo emite eventos: la reacción es de quien escucha.</summary>
    [DisallowMultipleComponent]
    public class Health : MonoBehaviour, IDamageable
    {
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField] private Team team = Team.Enemy;
        [Tooltip("Invulnerabilidad automática tras cada golpe, en segundos. 0 = ninguna (el jugador la gestiona en PlayerController).")]
        [SerializeField, Min(0f)] private float invulnerabilityOnHit;

        private float _invulnerableUntil;

        public event Action<DamageInfo> Damaged;
        public event Action<DamageInfo> Died;
        /// <summary>(actual, máximo)</summary>
        public event Action<int, int> Changed;

        public int Current { get; private set; }
        public int Max => maxHealth;
        public Team Team => team;
        public bool IsAlive => Current > 0;
        public bool IsInvulnerable => Time.time < _invulnerableUntil;
        /// <summary>Multiplica el daño recibido (la Ascensión del Guardián lo baja a la mitad).</summary>
        public float DamageTakenMultiplier { get; set; } = 1f;
        /// <summary>Armadura del equipo (amuletos como Corazón de Hierro). Aparte de la Ascensión para no pisarse.</summary>
        public float EquipmentDamageTakenMultiplier { get; set; } = 1f;
        /// <summary>Filtro opcional que ajusta el daño antes de aplicarlo (el escudo del Autómata del Juramento).
        /// Recibe el golpe y la cantidad; devuelve la cantidad final.</summary>
        public Func<DamageInfo, int, int> DamageFilter { get; set; }

        private void Awake()
        {
            // Dificultad: más (o menos) vida para enemigos y jefe. El jugador y los libros no cambian.
            if (team == Team.Enemy) maxHealth = Difficulty.ScaleEnemyHealth(maxHealth);
            Current = maxHealth;
        }

        public void GrantInvulnerability(float seconds)
        {
            _invulnerableUntil = Mathf.Max(_invulnerableUntil, Time.time + seconds);
        }

        public bool TryTakeDamage(in DamageInfo info)
        {
            if (!IsAlive || IsInvulnerable) return false;
            if (team != Team.Neutral && info.SourceTeam == team) return false;

            int amount = Mathf.Max(0, info.Amount);
            if (team == Team.Player && info.SourceTeam == Team.Enemy) amount = Difficulty.ScaleDamage(amount);
            if (DamageFilter != null) amount = Mathf.Max(0, DamageFilter(info, amount));
            float taken = DamageTakenMultiplier * EquipmentDamageTakenMultiplier;
            if (taken != 1f && amount > 0) amount = Mathf.Max(1, Mathf.RoundToInt(amount * taken));
            Current = Mathf.Max(0, Current - amount);
            if (invulnerabilityOnHit > 0f) GrantInvulnerability(invulnerabilityOnHit);

            Damaged?.Invoke(info);
            Changed?.Invoke(Current, maxHealth);
            if (Current == 0) Died?.Invoke(info);
            return true;
        }

        public void Heal(int amount)
        {
            if (!IsAlive || amount <= 0) return;
            Current = Mathf.Min(maxHealth, Current + amount);
            Changed?.Invoke(Current, maxHealth);
        }

        /// <summary>Cambia el máximo. Si sube, la diferencia se suma a la vida actual.</summary>
        public void SetMaxHealth(int newMax)
        {
            newMax = Mathf.Max(1, newMax);
            int delta = newMax - maxHealth;
            maxHealth = newMax;
            Current = Mathf.Clamp(Current + Mathf.Max(0, delta), 0, maxHealth);
            Changed?.Invoke(Current, maxHealth);
        }

        public void Revive()
        {
            Current = maxHealth;
            _invulnerableUntil = 0f;
            Changed?.Invoke(Current, maxHealth);
        }
    }
}
