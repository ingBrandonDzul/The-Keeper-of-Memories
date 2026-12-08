using System.Collections.Generic;
using KeeperOfMemories.Combat;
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

        public int ComboLength => comboSteps != null ? comboSteps.Length : 0;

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
                int damage = Mathf.Max(1, Mathf.RoundToInt(step.damage * DamageMultiplier));
                var info = new DamageInfo(damage, new Vector2(step.knockback.x * facing, step.knockback.y),
                                          point, team, gameObject, step.hitStop);
                if (!target.TryTakeDamage(info)) continue;

                hits++;
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, team, point, damage, step.hitStop));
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
        }
    }
}
