using System.Collections.Generic;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Datos del combo y detección de golpes. El cuándo (fases, encadenado) lo decide PlayerAttackState;
    /// aquí solo se resuelve qué toca el hitbox en un tick y se aplica el daño una vez por objetivo y golpe.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerCombat : MonoBehaviour
    {
        [SerializeField] private AttackStep[] comboSteps =
        {
            new AttackStep("Barrido", 10, 0.06f, 0.08f, 0.18f, new Vector2(1.1f, 1.3f), new Vector2(1.8f, 1.1f), new Vector2(3.5f, 1.5f), 0.05f, 1.5f),
            new AttackStep("Corte", 12, 0.06f, 0.08f, 0.20f, new Vector2(1.15f, 1.2f), new Vector2(1.9f, 1.3f), new Vector2(4f, 2f), 0.06f, 2f),
            new AttackStep("Estocada", 18, 0.10f, 0.10f, 0.28f, new Vector2(1.35f, 1.25f), new Vector2(2.3f, 0.9f), new Vector2(7f, 3.5f), 0.10f, 4f),
        };

        [Header("Ataques aéreos")]
        [Tooltip("Combo en el aire (Atacar sin dirección): tajo, revés y giro completo que golpea alrededor.")]
        [SerializeField] private AttackStep[] airComboSteps =
        {
            new AttackStep("Tajo Aéreo", 11, 0.05f, 0.08f, 0.14f, new Vector2(1.1f, 1.2f), new Vector2(2.0f, 1.5f), new Vector2(3f, 3f), 0.05f, 0f),
            new AttackStep("Revés Aéreo", 12, 0.05f, 0.08f, 0.16f, new Vector2(1.0f, 1.0f), new Vector2(2.0f, 1.7f), new Vector2(3.5f, 3.5f), 0.06f, 0f),
            new AttackStep("Giro del Guardián", 16, 0.06f, 0.22f, 0.18f, new Vector2(0f, 1.2f), new Vector2(3.4f, 2.8f), new Vector2(6f, 4f), 0.08f, 0f),
        };
        [Tooltip("Arriba + Atacar en el aire: corte que sube y lanza al enemigo hacia arriba.")]
        [SerializeField] private AttackStep risingSlash =
            new AttackStep("Corte Ascendente", 15, 0.05f, 0.12f, 0.18f, new Vector2(0.4f, 2.6f), new Vector2(2.4f, 2.2f), new Vector2(1.5f, 9f), 0.07f, 0f);
        [Tooltip("Abajo + Atacar en el aire: picada con la espada hacia abajo; rebota al golpear.")]
        [SerializeField] private AttackStep plungeStrike =
            new AttackStep("Picada de Tinta", 18, 0.08f, 0.6f, 0.0f, new Vector2(0.2f, -0.1f), new Vector2(1.8f, 1.6f), new Vector2(2f, -2f), 0.08f, 0f);
        [Tooltip("Onda al aterrizar de la picada (golpea a ambos lados).")]
        [SerializeField] private AttackStep plungeShockwave =
            new AttackStep("Onda de Tinta", 12, 0f, 0.08f, 0.22f, new Vector2(0f, 0.5f), new Vector2(5f, 1.2f), new Vector2(6f, 4f), 0.06f, 0f);

        [Tooltip("Capas que el ataque puede golpear (enemigos, libros, objetos rompibles).")]
        [SerializeField] private LayerMask hittableLayers = ~0;
        [SerializeField] private Team team = Team.Player;

        private readonly List<Collider2D> _overlaps = new List<Collider2D>(16);
        private readonly HashSet<IDamageable> _hitThisSwing = new HashSet<IDamageable>();
        private ContactFilter2D _filter;

        /// <summary>1 = normal. Los Fragmentos de Reloj lo suben: las fases del golpe duran menos.</summary>
        public float AttackSpeedMultiplier { get; set; } = 1f;

        /// <summary>1 = normal. Los Amuletos de Tinta lo suben: cada golpe hace más daño.</summary>
        public float DamageMultiplier { get; set; } = 1f;

        /// <summary>Bonificación temporal (Ascensión del Guardián). Aparte de los ítems para no pisarlos.</summary>
        public float BuffDamageMultiplier { get; set; } = 1f;
        public float BuffSpeedMultiplier { get; set; } = 1f;

        /// <summary>Velocidad de ataque real: ítems × bonificación temporal.</summary>
        public float EffectiveAttackSpeed => AttackSpeedMultiplier * BuffSpeedMultiplier;

        /// <summary>Daño final de un golpe con ítems y bonificación.</summary>
        public int ScaleDamage(int baseDamage) => Mathf.Max(1, Mathf.RoundToInt(baseDamage * DamageMultiplier * BuffDamageMultiplier));

        public int ComboLength => comboSteps != null ? comboSteps.Length : 0;
        public int AirComboLength => airComboSteps != null ? airComboSteps.Length : 0;
        public AttackStep RisingSlash => risingSlash;
        public AttackStep PlungeStrike => plungeStrike;
        public AttackStep PlungeShockwave => plungeShockwave;

        public AttackStep GetAirStep(int index) => airComboSteps[Mathf.Clamp(index, 0, airComboSteps.Length - 1)];

        private void Awake()
        {
            _filter = new ContactFilter2D { useTriggers = true };
            _filter.SetLayerMask(hittableLayers);
        }

        private void OnValidate() => _filter.SetLayerMask(hittableLayers);

        public AttackStep GetStep(int index) => comboSteps[Mathf.Clamp(index, 0, comboSteps.Length - 1)];

        /// <summary>Llamar al empezar cada golpe: un objetivo puede recibir cada golpe del combo una vez.</summary>
        public void BeginSwing() => _hitThisSwing.Clear();

        /// <summary>Resuelve el hitbox de un tick activo. Devuelve cuántos objetivos recibieron daño.</summary>
        public int ProcessHitbox(AttackStep step, int facing)
        {
            Vector2 center = HitboxCenter(step, facing);
            int count = Physics2D.OverlapBox(center, step.hitboxSize, 0f, _filter, _overlaps);
            int hits = 0;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _overlaps[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (DamageableUtility.IsMissing(target) || !target.IsAlive || _hitThisSwing.Contains(target)) continue;
                _hitThisSwing.Add(target);

                Vector2 point = col.ClosestPoint(center);
                int damage = ScaleDamage(step.damage);
                var info = new DamageInfo(damage, new Vector2(step.knockback.x * facing, step.knockback.y),
                                          point, team, gameObject, step.hitStop);
                if (!target.TryTakeDamage(info)) continue;

                hits++;
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, team, point, damage, step.hitStop));
                // Un choque de espada por golpe, aunque el tajo alcance a varios enemigos.
                if (hits == 1) PlayerEvents.RaiseAction(PlayerAction.SwordHit, point);
            }

            return hits;
        }

        private Vector2 HitboxCenter(AttackStep step, int facing) =>
            (Vector2)transform.position + new Vector2(step.hitboxOffset.x * facing, step.hitboxOffset.y);

        private void OnDrawGizmosSelected()
        {
            if (comboSteps == null) return;
            int facing = 1;
            var controller = GetComponent<PlayerController>();
            if (controller != null && Application.isPlaying) facing = controller.Facing;

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            foreach (AttackStep step in comboSteps)
                Gizmos.DrawWireCube(HitboxCenter(step, facing), step.hitboxSize);
            Gizmos.color = new Color(0.6f, 0.8f, 1f, 0.8f);
            if (airComboSteps != null)
                foreach (AttackStep step in airComboSteps)
                    Gizmos.DrawWireCube(HitboxCenter(step, facing), step.hitboxSize);
            foreach (AttackStep step in new[] { risingSlash, plungeStrike, plungeShockwave })
                if (step != null) Gizmos.DrawWireCube(HitboxCenter(step, facing), step.hitboxSize);
        }
    }
}
