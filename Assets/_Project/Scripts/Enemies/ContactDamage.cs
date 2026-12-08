using KeeperOfMemories.Combat;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Daña a quien toque este colisionador (trigger o sólido). Las repeticiones las frena la
    /// invulnerabilidad del objetivo, así que funciona con OnStay sin temporizadores propios.
    /// </summary>
    public class ContactDamage : MonoBehaviour
    {
        [SerializeField, Min(0)] private int damage = 10;
        [SerializeField] private Vector2 knockback = new Vector2(5f, 6f);
        [SerializeField] private Team team = Team.Enemy;
        [SerializeField] private LayerMask targetLayers = ~0;
        [SerializeField, Min(0f)] private float hitStop = 0.06f;
        [Tooltip("Vida del dueño: si muere, deja de hacer daño. Vacío = se busca en los padres.")]
        [SerializeField] private Health ownerHealth;

        private void Awake()
        {
            if (ownerHealth == null) ownerHealth = GetComponentInParent<Health>();
        }

        private void OnTriggerStay2D(Collider2D other) => TryDamage(other);
        private void OnCollisionStay2D(Collision2D collision) => TryDamage(collision.collider);

        private void TryDamage(Collider2D other)
        {
            if (ownerHealth != null && !ownerHealth.IsAlive) return;
            if ((targetLayers.value & (1 << other.gameObject.layer)) == 0) return;
            Transform self = ownerHealth != null ? ownerHealth.transform : transform;
            if (other.transform.IsChildOf(self)) return;

            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (DamageableUtility.IsMissing(target) || target.Team == team || !target.IsAlive) return;

            float direction = other.bounds.center.x >= transform.position.x ? 1f : -1f;
            Vector2 point = other.ClosestPoint(transform.position);
            var info = new DamageInfo(damage, new Vector2(direction * knockback.x, knockback.y), point, team, gameObject, hitStop);
            if (target.TryTakeDamage(info))
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, team, point, damage, hitStop));
        }
    }
}
