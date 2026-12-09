using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Caballero Gárgola: patrulla pesadamente; al ver al jugador se prepara (frames de aviso en rojo)
    /// y embiste en horizontal o salta sobre él si está más alto o muy cerca. Resiste el retroceso.
    /// Animator con estados idle / walk / windup / charge / jump.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(Health))]
    public class GargoyleKnight : MonoBehaviour
    {
        private enum State { Patrol, Windup, Charge, Jump, Recover }

        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private LayerMask groundMask = 1;

        [Header("Patrulla")]
        [SerializeField, Min(0f)] private float walkSpeed = 1.3f;
        [SerializeField, Min(0f)] private float patrolRange = 3f;
        [SerializeField, Min(0f)] private float detectRange = 7f;
        [SerializeField, Min(0f)] private float detectHeight = 4f;

        [Header("Ataques")]
        [Tooltip("Duración de la animación windup (0,18 + 0,24).")]
        [SerializeField, Min(0f)] private float windupTime = 0.42f;
        [SerializeField, Min(0f)] private float chargeSpeed = 8.5f;
        [SerializeField, Min(0.05f)] private float chargeDuration = 0.85f;
        [SerializeField] private Vector2 jumpVelocity = new Vector2(5.5f, 12f);
        [SerializeField, Min(0f)] private float recoverTime = 0.8f;
        [SerializeField, Min(0f)] private float attackCooldown = 1.0f;
        [SerializeField, Range(0f, 1f)] private float knockbackResistance = 0.75f;

        [Header("Sonido")]
        [Tooltip("Segundos entre pisadas al patrullar y al embestir.")]
        [SerializeField, Min(0.05f)] private float walkStepSeconds = 0.55f;
        [SerializeField, Min(0.05f)] private float chargeStepSeconds = 0.18f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[4];
        private Rigidbody2D _body;
        private Collider2D _collider;
        private Health _health;
        private ContactFilter2D _filter;
        private State _state = State.Patrol;
        private float _stateTime;
        private float _nextAttack;
        private int _direction = 1;
        private float _homeX;
        private bool _leftGround;
        private float _stepTimer;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _health = GetComponent<Health>();
            _body.freezeRotation = true;
            _homeX = transform.position.x;
            _filter = new ContactFilter2D { useTriggers = false };
            _filter.SetLayerMask(groundMask);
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

        private void Start()
        {
            EnemyUtility.Face(visualRoot, _direction);
            Enter(State.Patrol);
        }

        private void Enter(State state)
        {
            _state = state;
            _stateTime = 0f;
            switch (state)
            {
                case State.Patrol: EnemyUtility.Play(animator, "walk"); break;
                case State.Windup: EnemyUtility.Play(animator, "windup", true); break;
                case State.Charge: EnemyUtility.Play(animator, "charge", true); break;
                case State.Jump:
                    EnemyUtility.Play(animator, "jump", true);
                    _leftGround = false;
                    _body.linearVelocity = new Vector2(_direction * jumpVelocity.x, jumpVelocity.y);
                    break;
                case State.Recover: EnemyUtility.Play(animator, "idle"); break;
            }
        }

        private void FixedUpdate()
        {
            if (!_health.IsAlive) return;
            _stateTime += Time.fixedDeltaTime;
            float vy = _body.linearVelocity.y;

            switch (_state)
            {
                case State.Patrol:
                    if (Mathf.Abs(transform.position.x - _homeX) > patrolRange && Mathf.Sign(transform.position.x - _homeX) == _direction)
                        Turn();
                    else if (HitsWall() || !HasGroundAhead()) Turn();
                    _body.linearVelocity = new Vector2(_direction * walkSpeed, vy);
                    Step(walkStepSeconds, 0.55f, 1f);
                    if (Time.time >= _nextAttack && SeesPlayer(out float dx))
                    {
                        _direction = dx >= 0f ? 1 : -1;
                        EnemyUtility.Face(visualRoot, _direction);
                        Enter(State.Windup);
                    }
                    break;

                case State.Windup:
                    _body.linearVelocity = new Vector2(0f, vy);
                    if (_stateTime >= windupTime) Enter(ChooseAttack());
                    break;

                case State.Charge:
                    _body.linearVelocity = new Vector2(_direction * chargeSpeed, vy);
                    Step(chargeStepSeconds, 0.8f, 1.12f);
                    if (HitsWall())
                    {
                        CameraShake.AddTrauma(0.25f);
                        Enter(State.Recover);
                    }
                    else if (_stateTime >= chargeDuration || !HasGroundAhead()) Enter(State.Recover);
                    break;

                case State.Jump:
                    if (!IsGrounded()) _leftGround = true;
                    else if (_leftGround && _stateTime > 0.15f)
                    {
                        CameraShake.AddTrauma(0.3f);
                        AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, 1f, 0.8f);
                        AudioManager.PlaySfxAt(Sfx.Land, transform.position, 1f, 0.7f);
                        SpriteFx.Burst(transform.position, new Color(0.55f, 0.53f, 0.6f), 12, 3f, 0.5f, 6f);
                        Enter(State.Recover);
                    }
                    break;

                case State.Recover:
                    _body.linearVelocity = new Vector2(Mathf.MoveTowards(_body.linearVelocity.x, 0f, 40f * Time.fixedDeltaTime), vy);
                    if (_stateTime >= recoverTime)
                    {
                        _nextAttack = Time.time + attackCooldown;
                        Enter(State.Patrol);
                    }
                    break;
            }
        }

        /// <summary>Pisada de armadura cada <paramref name="interval"/> segundos mientras camina o embiste.</summary>
        private void Step(float interval, float volume, float pitch)
        {
            _stepTimer -= Time.fixedDeltaTime;
            if (_stepTimer > 0f) return;
            _stepTimer = interval;
            AudioManager.PlaySfxAt(Sfx.HeavyStep, transform.position, volume, pitch);
        }

        private State ChooseAttack()
        {
            Transform player = PlayerEvents.PlayerTransform;
            if (player == null) return State.Charge;
            float dy = player.position.y - transform.position.y;
            float dx = Mathf.Abs(player.position.x - transform.position.x);
            return dy > 1.5f || dx < 2.5f ? State.Jump : State.Charge;
        }

        private bool SeesPlayer(out float dx)
        {
            dx = 0f;
            Transform player = PlayerEvents.PlayerTransform;
            if (player == null) return false;
            dx = player.position.x - transform.position.x;
            float dy = player.position.y - transform.position.y;
            return Mathf.Abs(dx) < detectRange && dy > -1.5f && dy < detectHeight;
        }

        private void Turn()
        {
            _direction = -_direction;
            EnemyUtility.Face(visualRoot, _direction);
        }

        private bool HitsWall()
        {
            int count = _collider.Cast(new Vector2(_direction, 0f), _filter, _hits, 0.1f);
            for (int i = 0; i < count; i++)
                if (Mathf.Abs(_hits[i].normal.x) > 0.5f) return true;
            return false;
        }

        private bool HasGroundAhead()
        {
            Bounds b = _collider.bounds;
            var origin = new Vector2(_direction > 0 ? b.max.x + 0.1f : b.min.x - 0.1f, b.min.y + 0.05f);
            return Physics2D.Raycast(origin, Vector2.down, 0.8f, groundMask).collider != null;
        }

        private bool IsGrounded()
        {
            Bounds b = _collider.bounds;
            return Physics2D.BoxCast(new Vector2(b.center.x, b.min.y + 0.05f), new Vector2(b.size.x * 0.9f, 0.05f), 0f,
                                     Vector2.down, 0.1f, groundMask).collider != null && _body.linearVelocity.y <= 0.05f;
        }

        private void OnDamaged(DamageInfo info)
        {
            if (_state == State.Charge || _state == State.Jump) return; // con armadura durante el ataque
            _body.linearVelocity = info.Knockback * (1f - knockbackResistance);
        }

        private void OnDied(DamageInfo info) => EnemyUtility.Die(this, new Color(0.62f, 0.6f, 0.68f), 0.8f);
    }
}
