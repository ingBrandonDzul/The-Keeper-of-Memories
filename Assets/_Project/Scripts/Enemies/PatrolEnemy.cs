using KeeperOfMemories.Combat;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Enemigo básico de patrulla (p. ej., Ink Drowned de The Sunken Archives): camina, gira en paredes
    /// y bordes, retrocede al recibir un golpe y muere con un retardo para el FX.
    /// Pon el enemigo en la capa "Enemy" y desactiva la colisión Player-Enemy en Physics 2D: el
    /// jugador lo atraviesa y recibe daño de su ContactDamage, como en Castlevania.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(Health))]
    public class PatrolEnemy : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float speed = 1.5f;
        [SerializeField] private int startDirection = 1;
        [SerializeField] private LayerMask groundMask = 1;
        [SerializeField, Min(0.01f)] private float wallCheckDistance = 0.1f;
        [SerializeField, Min(0.05f)] private float ledgeCheckDistance = 0.6f;

        [Header("Golpes")]
        [SerializeField, Min(0f)] private float hurtStun = 0.25f;
        [Tooltip("0 = recibe todo el retroceso, 1 = inamovible.")]
        [SerializeField, Range(0f, 1f)] private float knockbackResistance = 0.2f;
        [SerializeField, Min(0f)] private float deathDelay = 0.4f;
        [SerializeField] private GameObject deathVfxPrefab;
        [Tooltip("Hijo con los sprites; se voltea con scale.x.")]
        [SerializeField] private Transform visualRoot;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[4];
        private Rigidbody2D _body;
        private Collider2D _collider;
        private Health _health;
        private ContactFilter2D _wallFilter;
        private int _direction;
        private float _stunnedUntil;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _health = GetComponent<Health>();
            _body.freezeRotation = true;
            _direction = startDirection >= 0 ? 1 : -1;

            _wallFilter = new ContactFilter2D { useTriggers = false };
            _wallFilter.SetLayerMask(groundMask);
        }

        private void OnEnable()
        {
            _health.Damaged += OnDamaged;
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _health.Damaged -= OnDamaged;
            _health.Died -= OnDied;
        }

        private void Start() => ApplyFacing();

        private void FixedUpdate()
        {
            if (!_health.IsAlive || Time.time < _stunnedUntil) return;

            if (HitsWall() || !HasGroundAhead())
            {
                _direction = -_direction;
                ApplyFacing();
            }

            _body.linearVelocity = new Vector2(_direction * speed, _body.linearVelocity.y);
        }

        private bool HitsWall()
        {
            int count = _collider.Cast(new Vector2(_direction, 0f), _wallFilter, _hits, wallCheckDistance);
            for (int i = 0; i < count; i++)
                if (Mathf.Abs(_hits[i].normal.x) > 0.5f) return true;
            return false;
        }

        private bool HasGroundAhead()
        {
            Bounds bounds = _collider.bounds;
            var origin = new Vector2(_direction > 0 ? bounds.max.x + 0.05f : bounds.min.x - 0.05f, bounds.min.y + 0.05f);
            return Physics2D.Raycast(origin, Vector2.down, ledgeCheckDistance, groundMask).collider != null;
        }

        private void ApplyFacing()
        {
            if (visualRoot == null) return;
            Vector3 scale = visualRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * _direction;
            visualRoot.localScale = scale;
        }

        private void OnDamaged(DamageInfo info)
        {
            _stunnedUntil = Time.time + hurtStun;
            _body.linearVelocity = info.Knockback * (1f - knockbackResistance);
        }

        private void OnDied(DamageInfo info)
        {
            CombatEvents.RaiseEnemyKilled(gameObject, transform.position);
            if (deathVfxPrefab != null) Instantiate(deathVfxPrefab, transform.position, Quaternion.identity);

            foreach (Collider2D col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
            _body.linearVelocity = Vector2.zero;
            _body.bodyType = RigidbodyType2D.Kinematic;
            Destroy(gameObject, deathDelay);
        }
    }
}
