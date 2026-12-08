using KeeperOfMemories.Combat;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Pasa el estado de un enemigo al Animator: Speed (float, valor absoluto) y Attack (trigger) cuando
    /// un objetivo entra en la caja de alcance delante de él. Solo es presentación: el daño lo sigue
    /// haciendo ContactDamage. Los parámetros que el Animator Controller no tenga se ignoran.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public class EnemyAnimatorDriver : MonoBehaviour
    {
        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int AttackHash = Animator.StringToHash("Attack");

        [SerializeField] private Animator animator;
        [Tooltip("Hijo volteado con scale.x (el mismo visualRoot de PatrolEnemy): da la dirección del ataque.")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private LayerMask targetMask;
        [Tooltip("Centro de la caja de alcance, relativo a los pies y mirando a la derecha.")]
        [SerializeField] private Vector2 attackBoxOffset = new Vector2(1.1f, 1.0f);
        [SerializeField] private Vector2 attackBoxSize = new Vector2(1.4f, 1.6f);
        [SerializeField, Min(0.1f)] private float attackCooldown = 1.4f;

        private Rigidbody2D _body;
        private Health _health;
        private float _nextAttackTime;
        private bool _hasSpeed;
        private bool _hasAttack;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.nameHash == SpeedHash) _hasSpeed = true;
                if (parameter.nameHash == AttackHash) _hasAttack = true;
            }
        }

        private void Update()
        {
            if (animator == null) return;
            bool alive = _health == null || _health.IsAlive;
            if (_hasSpeed) animator.SetFloat(SpeedHash, alive ? Mathf.Abs(_body.linearVelocity.x) : 0f);
            if (!alive || !_hasAttack || Time.time < _nextAttackTime) return;

            if (Physics2D.OverlapBox(AttackBoxCenter(), attackBoxSize, 0f, targetMask) != null)
            {
                animator.SetTrigger(AttackHash);
                _nextAttackTime = Time.time + attackCooldown;
            }
        }

        private float Facing => visualRoot != null && visualRoot.localScale.x < 0f ? -1f : 1f;

        private Vector2 AttackBoxCenter() =>
            (Vector2)transform.position + new Vector2(attackBoxOffset.x * Facing, attackBoxOffset.y);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.69f, 0.15f, 0.23f, 0.6f);
            Gizmos.DrawWireCube(AttackBoxCenter(), attackBoxSize);
        }
    }
}
