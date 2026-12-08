using System.Collections;
using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Bibliotecario Espectral: flota (traslación senoidal en Y), mantiene la distancia con el jugador
    /// dentro de su zona y le lanza proyectiles de tinta. Los libros que orbitan a su alrededor son hijos
    /// con GeometricTransform2D en modo Orbit (rotación alrededor de un centro).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Health))]
    public class SpecterLibrarian : MonoBehaviour
    {
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private InkProjectile projectilePrefab;
        [SerializeField] private LayerMask groundMask = 1;
        [Tooltip("Boca del disparo relativa al pivote, mirando a la derecha.")]
        [SerializeField] private Vector2 fireOffset = new Vector2(0.9f, 1.9f);

        [Header("Movimiento")]
        [SerializeField, Min(0f)] private float detectRange = 9f;
        [SerializeField, Min(0f)] private float preferredDistance = 4.5f;
        [SerializeField, Min(0f)] private float moveSpeed = 1.6f;
        [SerializeField, Min(0f)] private float leashRadius = 4f;
        [SerializeField, Min(0f)] private float hoverAmplitude = 0.35f;
        [SerializeField, Min(0.01f)] private float hoverFrequency = 0.45f;

        [Header("Ataque")]
        [SerializeField, Min(0.2f)] private float fireCooldown = 2.6f;
        [Tooltip("Hasta el frame 3 de la animación attack (0,14 + 0,14 + 0,08).")]
        [SerializeField, Min(0f)] private float windup = 0.36f;
        [SerializeField, Min(0f)] private float attackRecovery = 0.24f;
        [SerializeField, Min(0)] private int projectileDamage = 12;
        [SerializeField, Min(0.1f)] private float projectileSpeed = 5.5f;

        private Rigidbody2D _body;
        private Health _health;
        private Vector2 _home;
        private float _nextFire;
        private bool _attacking;
        private float _hoverPhase;
        private float _knockback;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _health = GetComponent<Health>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _home = transform.position;
            _hoverPhase = Random.Range(0f, Mathf.PI * 2f);
            _nextFire = Time.time + Random.Range(0.8f, fireCooldown);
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

        private void Start() => EnemyUtility.Play(animator, "idle");

        private Transform Target => PlayerEvents.PlayerTransform;

        private bool TargetInRange(out Vector2 targetPoint)
        {
            targetPoint = default;
            if (Target == null) return false;
            targetPoint = (Vector2)Target.position + Vector2.up * 1.2f;
            return (targetPoint - (Vector2)transform.position).sqrMagnitude < detectRange * detectRange;
        }

        private void FixedUpdate()
        {
            if (!_health.IsAlive) return;
            Vector2 position = _body.position;
            float desiredX = _home.x;
            if (TargetInRange(out Vector2 targetPoint))
            {
                float side = Mathf.Sign(position.x - targetPoint.x);
                if (Mathf.Approximately(side, 0f)) side = 1f;
                desiredX = Mathf.Clamp(targetPoint.x + side * preferredDistance, _home.x - leashRadius, _home.x + leashRadius);
                EnemyUtility.Face(visualRoot, targetPoint.x - position.x);
            }

            float x = Mathf.MoveTowards(position.x, desiredX, moveSpeed * Time.fixedDeltaTime) + _knockback * Time.fixedDeltaTime;
            _knockback = Mathf.MoveTowards(_knockback, 0f, 20f * Time.fixedDeltaTime);
            // Traslación senoidal: y(t) = y0 + A·sin(2π·f·t + φ)
            float y = _home.y + hoverAmplitude * Mathf.Sin(2f * Mathf.PI * hoverFrequency * Time.time + _hoverPhase);
            _body.MovePosition(new Vector2(x, y));
        }

        private void Update()
        {
            if (!_health.IsAlive || _attacking || Time.time < _nextFire) return;
            if (!TargetInRange(out _)) return;
            StartCoroutine(Attack());
        }

        private IEnumerator Attack()
        {
            _attacking = true;
            EnemyUtility.Play(animator, "attack", true);
            yield return new WaitForSeconds(windup);
            if (_health.IsAlive && TargetInRange(out Vector2 targetPoint)) Fire(targetPoint);
            yield return new WaitForSeconds(attackRecovery);
            if (_health.IsAlive) EnemyUtility.Play(animator, "idle");
            _nextFire = Time.time + fireCooldown * Random.Range(0.85f, 1.15f);
            _attacking = false;
        }

        private void Fire(Vector2 targetPoint)
        {
            if (projectilePrefab == null) return;
            float facing = visualRoot != null && visualRoot.localScale.x < 0f ? -1f : 1f;
            Vector2 origin = (Vector2)transform.position + new Vector2(fireOffset.x * facing, fireOffset.y);
            InkProjectile projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.Configure(projectileDamage, groundMask);
            projectile.Launch(targetPoint - origin, projectileSpeed);
            AudioManager.PlaySfx(Sfx.InkShot);
        }

        private void OnDamaged(DamageInfo info) => _knockback = Mathf.Sign(info.Knockback.x) * 6f;

        private void OnDied(DamageInfo info)
        {
            StopAllCoroutines();
            EnemyUtility.Die(this, new Color(0.6f, 0.75f, 1f), 0.7f);
        }

        private void OnDrawGizmosSelected()
        {
            Vector2 home = Application.isPlaying ? _home : (Vector2)transform.position;
            Gizmos.color = new Color(0.56f, 0.66f, 0.85f, 0.6f);
            Gizmos.DrawLine(home + Vector2.left * leashRadius, home + Vector2.right * leashRadius);
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
