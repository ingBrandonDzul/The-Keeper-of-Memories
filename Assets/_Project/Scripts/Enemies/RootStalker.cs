using KeeperOfMemories.Audio;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Enemies
{
    /// <summary>
    /// Root Stalker (Bosque de los Susurros): una maraña de raíces con un cráneo de ciervo que duerme enterrada.
    /// Solo asoman sus raíces (invulnerable y sin daño de contacto). Cuando el Guardián se acerca, emerge, lo
    /// acecha caminando y, a corta distancia, se prepara (frames de aviso en rojo) y se lanza en una embestida
    /// de raíces. Si lo pierde de vista un rato, vuelve a enterrarse donde esté.
    /// Animator con estados buried / emerge / walk / windup / lunge / burrow.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(Health))]
    public class RootStalker : MonoBehaviour
    {
        private enum State { Buried, Emerge, Stalk, Windup, Lunge, Recover, Burrow }

        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;
        [Tooltip("Hijo con el ContactDamage: se apaga mientras está enterrado.")]
        [SerializeField] private GameObject hurtbox;
        [SerializeField] private LayerMask groundMask = 1;

        [Header("Detección")]
        [SerializeField, Min(0f)] private float wakeRange = 6f;
        [SerializeField, Min(0f)] private float wakeHeight = 3.5f;
        [SerializeField, Min(0f)] private float loseRange = 11f;
        [SerializeField, Min(0f)] private float loseTime = 2.5f;

        [Header("Movimiento y ataque")]
        [SerializeField, Min(0f)] private float stalkSpeed = 2.4f;
        [SerializeField, Min(0f)] private float lungeRange = 2.8f;
        [Tooltip("Duraciones de las animaciones emerge / burrow (5 frames).")]
        [SerializeField, Min(0.05f)] private float emergeTime = 0.5f;
        [SerializeField, Min(0.05f)] private float windupTime = 0.36f;
        [SerializeField, Min(0f)] private float lungeSpeed = 9f;
        [SerializeField, Min(0.05f)] private float lungeDuration = 0.32f;
        [SerializeField, Min(0f)] private float recoverTime = 0.65f;
        [SerializeField, Range(0f, 1f)] private float knockbackResistance = 0.4f;

        private readonly RaycastHit2D[] _hits = new RaycastHit2D[4];
        private Rigidbody2D _body;
        private Collider2D _collider;
        private Health _health;
        private ContactFilter2D _filter;
        private State _state = State.Buried;
        private float _stateTime;
        private float _lostTime;
        private int _direction = 1;
        private float _stunnedUntil;

        private bool Underground => _state == State.Buried || _state == State.Emerge || _state == State.Burrow;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<Collider2D>();
            _health = GetComponent<Health>();
            _body.freezeRotation = true;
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

        private void Start() => Enter(State.Buried);

        private void Enter(State state)
        {
            _state = state;
            _stateTime = 0f;
            if (hurtbox != null) hurtbox.SetActive(!Underground);
            switch (state)
            {
                case State.Buried: EnemyUtility.Play(animator, "buried"); break;
                case State.Emerge:
                    EnemyUtility.Play(animator, "emerge", true);
                    AudioManager.PlaySfxAt(Sfx.Land, transform.position, 0.9f, 0.6f);
                    SpriteFx.Burst((Vector2)transform.position + Vector2.up * 0.3f, new Color(0.32f, 0.24f, 0.18f), 14, 3f, 0.5f, 6f);
                    break;
                case State.Stalk: EnemyUtility.Play(animator, "walk"); break;
                case State.Windup: EnemyUtility.Play(animator, "windup", true); break;
                case State.Lunge:
                    EnemyUtility.Play(animator, "lunge", true);
                    AudioManager.PlaySfxAt(Sfx.Dash, transform.position, 0.8f, 0.7f);
                    break;
                case State.Recover: EnemyUtility.Play(animator, "walk"); break;
                case State.Burrow: EnemyUtility.Play(animator, "burrow", true); break;
            }
        }

        private void FixedUpdate()
        {
            if (!_health.IsAlive) return;
            _stateTime += Time.fixedDeltaTime;
            float vy = _body.linearVelocity.y;
            if (Underground) _health.GrantInvulnerability(0.1f); // bajo tierra la espada no lo alcanza

            switch (_state)
            {
                case State.Buried:
                    _body.linearVelocity = new Vector2(0f, vy);
                    if (PlayerOffset(out Vector2 d) && Mathf.Abs(d.x) < wakeRange && Mathf.Abs(d.y) < wakeHeight)
                    {
                        Face(d.x);
                        Enter(State.Emerge);
                    }
                    break;

                case State.Emerge:
                    _body.linearVelocity = new Vector2(0f, vy);
                    if (_stateTime >= emergeTime) Enter(State.Stalk);
                    break;

                case State.Stalk:
                    if (!PlayerOffset(out Vector2 offset))
                    {
                        Enter(State.Burrow);
                        break;
                    }
                    bool far = Mathf.Abs(offset.x) > loseRange || Mathf.Abs(offset.y) > wakeHeight + 2f;
                    _lostTime = far ? _lostTime + Time.fixedDeltaTime : 0f;
                    if (_lostTime >= loseTime)
                    {
                        Enter(State.Burrow);
                        break;
                    }
                    if (Time.time >= _stunnedUntil)
                    {
                        Face(offset.x);
                        bool blocked = HitsWall() || !HasGroundAhead();
                        _body.linearVelocity = new Vector2(blocked ? 0f : _direction * stalkSpeed, vy);
                    }
                    if (Mathf.Abs(offset.x) < lungeRange && Mathf.Abs(offset.y) < 1.8f) Enter(State.Windup);
                    break;

                case State.Windup:
                    _body.linearVelocity = new Vector2(0f, vy);
                    if (_stateTime >= windupTime) Enter(State.Lunge);
                    break;

                case State.Lunge:
                    bool stop = HitsWall() || !HasGroundAhead();
                    _body.linearVelocity = new Vector2(stop ? 0f : _direction * lungeSpeed, vy);
                    if (_stateTime >= lungeDuration || stop) Enter(State.Recover);
                    break;

                case State.Recover:
                    _body.linearVelocity = new Vector2(Mathf.MoveTowards(_body.linearVelocity.x, 0f, 30f * Time.fixedDeltaTime), vy);
                    if (_stateTime >= recoverTime) Enter(State.Stalk);
                    break;

                case State.Burrow:
                    _body.linearVelocity = new Vector2(0f, vy);
                    if (_stateTime >= emergeTime) Enter(State.Buried);
                    break;
            }
        }

        /// <summary>Jugador relativo a los pies del Root Stalker.</summary>
        private bool PlayerOffset(out Vector2 offset)
        {
            offset = Vector2.zero;
            Transform player = PlayerEvents.PlayerTransform;
            if (player == null) return false;
            offset = player.position - transform.position;
            return true;
        }

        private void Face(float dx)
        {
            if (Mathf.Abs(dx) < 0.05f) return;
            _direction = dx > 0f ? 1 : -1;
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

        private void OnDamaged(DamageInfo info)
        {
            if (_state == State.Lunge) return; // embestida con armadura de raíces
            _stunnedUntil = Time.time + 0.25f;
            _body.linearVelocity = info.Knockback * (1f - knockbackResistance);
        }

        private void OnDied(DamageInfo info)
        {
            if (hurtbox != null) hurtbox.SetActive(false);
            EnemyUtility.Die(this, new Color(0.45f, 0.33f, 0.22f), 0.7f);
        }
    }
}
