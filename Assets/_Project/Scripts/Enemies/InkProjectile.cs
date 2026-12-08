using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Proyectil de tinta espectral. Su trayectoria es una traslación lineal con una oscilación senoidal
    /// perpendicular: p(t) = p0 + d·v·t + n·A·sin(2π·f·t), y el sprite rota para apuntar a la tangente
    /// (derivada de p). Daña al jugador y se deshace contra el escenario.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    public class InkProjectile : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float speed = 6f;
        [SerializeField, Min(0.1f)] private float lifetime = 4f;
        [SerializeField, Min(0)] private int damage = 12;
        [SerializeField] private Vector2 knockback = new Vector2(4f, 4f);
        [SerializeField, Min(0f)] private float wobbleAmplitude = 0.25f;
        [SerializeField, Min(0f)] private float wobbleFrequency = 2.5f;
        [SerializeField] private LayerMask groundMask = 1;
        [SerializeField, Min(0.01f)] private float groundProbeRadius = 0.15f;
        [SerializeField] private Color splashColor = new Color(0.55f, 0.35f, 0.85f, 1f);

        private Rigidbody2D _body;
        private Vector2 _origin;
        private Vector2 _direction = Vector2.right;
        private float _age;
        private bool _launched;
        private bool _dead;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            GetComponent<Collider2D>().isTrigger = true;
        }

        private void Start()
        {
            if (!_launched) Launch(transform.right);
        }

        public void Launch(Vector2 direction, float speedOverride = -1f, float wobbleOverride = -1f)
        {
            _direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
            if (speedOverride > 0f) speed = speedOverride;
            if (wobbleOverride >= 0f) wobbleAmplitude = wobbleOverride;
            _origin = transform.position;
            _age = 0f;
            _launched = true;
            float angle = Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>Configura daño y capas al instanciarlo desde un enemigo.</summary>
        public void Configure(int newDamage, LayerMask ground)
        {
            damage = newDamage;
            groundMask = ground;
        }

        private void FixedUpdate()
        {
            if (_dead) return;
            _age += Time.fixedDeltaTime;
            if (_age >= lifetime)
            {
                Splash();
                return;
            }

            Vector2 normal = new Vector2(-_direction.y, _direction.x);
            float w = 2f * Mathf.PI * wobbleFrequency;
            Vector2 position = _origin + _direction * (speed * _age) + normal * (wobbleAmplitude * Mathf.Sin(w * _age));
            // Tangente = derivada de la trayectoria: d·v + n·A·w·cos(w·t)
            Vector2 tangent = _direction * speed + normal * (wobbleAmplitude * w * Mathf.Cos(w * _age));
            _body.MovePosition(position);
            _body.MoveRotation(Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg);

            if (_age > 0.08f && Physics2D.OverlapCircle(position, groundProbeRadius, groundMask) != null) Splash();
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_dead) return;
            IDamageable target = other.GetComponentInParent<IDamageable>();
            if (DamageableUtility.IsMissing(target) || target.Team != Team.Player || !target.IsAlive) return;
            Vector2 point = other.ClosestPoint(transform.position);
            var info = new DamageInfo(damage, new Vector2(Mathf.Sign(_direction.x) * knockback.x, knockback.y), point,
                                      Team.Enemy, gameObject, 0.05f);
            if (target.TryTakeDamage(info))
                CombatEvents.RaiseHitConfirmed(new HitEvent(gameObject, Team.Enemy, point, damage, 0.05f));
            Splash();
        }

        private void Splash()
        {
            if (_dead) return;
            _dead = true;
            SpriteFx.Burst(transform.position, splashColor, 8, 2f, 0.45f, 2f);
            Destroy(gameObject);
        }
    }
}
