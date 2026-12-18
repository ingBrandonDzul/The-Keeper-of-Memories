using System;
using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Contexto del jugador: física, tuning, bookkeeping del salto y propiedad de la máquina de estados.
    /// Los estados (carpeta States/) deciden qué hacer en cada tick; este componente les da las primitivas.
    ///
    /// Física: Rigidbody2D dinámico con gravityScale 0. La gravedad y la velocidad se calculan aquí y se
    /// escriben en linearVelocity cada FixedUpdate (50 Hz), así se conserva la resolución de colisiones de
    /// Unity con control total de la sensación. Eje Y hacia arriba.
    /// Números derivados con platformer/scripts/jump_tuner.py: ver la tabla "Valores iniciales" del GDD.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(Health))]
    [RequireComponent(typeof(PlayerInputReader), typeof(PlayerAbilities), typeof(PlayerCombat))]
    public class PlayerController : MonoBehaviour
    {
        [Serializable]
        public class MovementSettings
        {
            [Tooltip("Velocidad horizontal instantánea en el suelo (u/s). Sin aceleración: nada de patinar.")]
            [Min(0f)] public float runSpeed = 7f;
            [Tooltip("Velocidad horizontal en el aire (u/s). Control total en el aire, como en SotN.")]
            [Min(0f)] public float airSpeed = 7f;
        }

        [Serializable]
        public class JumpSettings
        {
            [Tooltip("Altura de la fórmula en tiles. Medido en juego a 50 Hz: el integrador recorta ~5 % y el apex hang " +
                     "suma ~12 %, así que 3,8 da ~4,0 tiles reales con Salto mantenido.")]
            [Min(0.5f)] public float jumpHeight = 3.8f;
            [Min(0.1f)] public float timeToApex = 0.38f;
            [Min(1f)] public float fallGravityMultiplier = 1.6f;
            [Tooltip("Mantener por debajo de 0,5 tiles por tick (25 u/s a 50 Hz) para no atravesar suelos.")]
            [Min(1f)] public float maxFallSpeed = 20f;
            [Tooltip("Multiplica la velocidad de subida al soltar Salto: altura variable.")]
            [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.5f;
            [Tooltip("Cerca del ápice, con Salto mantenido, la gravedad se reduce para dar control fino.")]
            [Min(0f)] public float apexHangThreshold = 3f;
            [Range(0.1f, 1f)] public float apexHangGravityMultiplier = 0.75f;
            [Min(0f)] public float coyoteTime = 0.1f;
            [Min(0f)] public float jumpBufferTime = 0.1f;

            [Header("Habilidades")]
            [Min(0.5f)] public float doubleJumpHeight = 3f;
            [Min(0.1f)] public float glideFallSpeed = 2.5f;
            [Range(0.1f, 1f)] public float glideHorizontalMultiplier = 0.85f;
        }

        [Serializable]
        public class DashSettings
        {
            [Tooltip("Velocidad inicial del backdash; decae con curva 1 - t².")]
            [Min(0f)] public float backdashSpeed = 11f;
            [Min(0.02f)] public float backdashDuration = 0.3f;
            [Min(0f)] public float backdashInvulnerability = 0.15f;
            [Min(0f)] public float backdashCooldown = 0.1f;
            [Min(0f)] public float airDashSpeed = 15f;
            [Min(0.02f)] public float airDashDuration = 0.18f;
        }

        [Serializable]
        public class HurtSettings
        {
            public Vector2 knockback = new Vector2(5f, 6f);
            [Min(0.02f)] public float stunDuration = 0.35f;
            [Min(0f)] public float invulnerability = 1f;
        }

        [Serializable]
        public class GroundCheckSettings
        {
            [Tooltip("Capas que cuentan como suelo. Crea una capa 'Ground' y selecciónala aquí.")]
            public LayerMask groundMask = 1;
            [Min(0.005f)] public float probeDistance = 0.05f;
            [Range(0f, 89f)] public float maxGroundAngle = 50f;
        }

        private const int Never = int.MinValue / 2;

        [SerializeField] private MovementSettings movement = new MovementSettings();
        [SerializeField] private JumpSettings jump = new JumpSettings();
        [SerializeField] private DashSettings dash = new DashSettings();
        [SerializeField] private HurtSettings hurt = new HurtSettings();
        [SerializeField] private GroundCheckSettings groundCheck = new GroundCheckSettings();
        [Tooltip("Hijo con los sprites. Se voltea con scale.x (no flipX) para que el normal map también se voltee.")]
        [SerializeField] private Transform visualRoot;

        private readonly RaycastHit2D[] _groundHits = new RaycastHit2D[4];
        private ContactFilter2D _groundFilter;
        private CapsuleCollider2D _collider;
        private float _damageInvulnerableUntil;

        // --- Componentes ---
        public Rigidbody2D Body { get; private set; }
        public PlayerInputReader InputReader { get; private set; }
        public PlayerAbilities Abilities { get; private set; }
        public PlayerCombat Combat { get; private set; }
        public Health Health { get; private set; }
        /// <summary>Arco: el estado de disparo le pide la flecha en el frame de soltar.</summary>
        public PlayerRangedAttack RangedAttack { get; private set; }
        /// <summary>Bolsa de pociones: el estado de beber le pide la curación al tragar.</summary>
        public PlayerPotionUser Potions { get; private set; }

        // --- Tuning (solo lectura para los estados) ---
        public MovementSettings Movement => movement;
        public JumpSettings Jump => jump;
        public DashSettings Dash => dash;
        public HurtSettings Hurt => hurt;

        // --- Física derivada ---
        public float RiseGravity { get; private set; }
        public float FallGravity { get; private set; }
        public float JumpVelocity { get; private set; }
        public float DoubleJumpVelocity { get; private set; }
        public int CoyoteTicks { get; private set; }
        public int BufferTicks { get; private set; }

        // --- Estado de tick ---
        public int Tick { get; private set; }
        public bool IsGrounded { get; private set; }
        public int Facing { get; private set; } = 1;
        public bool JumpReleasedThisTick { get; private set; }
        public bool JumpCutPending { get; set; }
        public bool AirJumpUsed { get; set; }
        public bool AirDashUsed { get; set; }
        public bool IsGliding { get; set; }
        /// <summary>Combos aéreos hechos desde el último aterrizaje (los dos primeros frenan la caída).</summary>
        public int AirCombosThisJump { get; set; }
        /// <summary>El Corte Ascendente se puede usar una vez por salto.</summary>
        public bool RisingSlashUsed { get; set; }
        /// <summary>Raíz visual (sprite + Animator): los ataques aéreos la giran.</summary>
        public Transform VisualRoot => visualRoot;
        /// <summary>Capas de suelo (los proyectiles del jugador se deshacen contra ellas).</summary>
        public LayerMask GroundMask => groundCheck.groundMask;
        public int BackdashReadyTick { get; set; }
        public int LastGroundedTick { get; private set; } = Never;
        public int KnockbackDirection { get; private set; } = -1;
        public bool IsInDamageInvulnerability => Time.time < _damageInvulnerableUntil;
        /// <summary>Alcance del backdash y del air dash (amuletos como la Cinta Roja). 1 = valores del GDD.</summary>
        public float DashDistanceMultiplier { get; set; } = 1f;

        private int _lastJumpPressTick = Never;
        private int _lastAttackPressTick = Never;
        private int _lastDashPressTick = Never;

        // --- Máquina de estados ---
        public PlayerStateMachine StateMachine { get; private set; }
        public PlayerStateId CurrentStateId => StateMachine?.Current?.Id ?? PlayerStateId.Idle;
        public PlayerIdleState IdleState { get; private set; }
        public PlayerRunState RunState { get; private set; }
        public PlayerAirborneState AirborneState { get; private set; }
        public PlayerBackdashState BackdashState { get; private set; }
        public PlayerAirDashState AirDashState { get; private set; }
        public PlayerAttackState AttackState { get; private set; }
        public PlayerAirAttackState AirAttackState { get; private set; }
        public PlayerHurtState HurtState { get; private set; }
        public PlayerDeadState DeadState { get; private set; }
        public PlayerShootState ShootState { get; private set; }
        public PlayerDrinkState DrinkState { get; private set; }

        // --- Eventos para animación, audio y FX ---
        public event Action Jumped;
        public event Action AirJumped;
        public event Action Landed;
        /// <summary>Índice del golpe del combo (0, 1, 2).</summary>
        public event Action<int> AttackStarted;

        #region Ciclo de vida

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<CapsuleCollider2D>();
            InputReader = GetComponent<PlayerInputReader>();
            Abilities = GetComponent<PlayerAbilities>();
            Combat = GetComponent<PlayerCombat>();
            Health = GetComponent<Health>();

            ConfigureBody();
            RecalculatePhysics();
            BuildGroundFilter();

            StateMachine = new PlayerStateMachine();
            IdleState = new PlayerIdleState(this);
            RunState = new PlayerRunState(this);
            AirborneState = new PlayerAirborneState(this);
            BackdashState = new PlayerBackdashState(this);
            AirDashState = new PlayerAirDashState(this);
            AttackState = new PlayerAttackState(this);
            AirAttackState = new PlayerAirAttackState(this);
            HurtState = new PlayerHurtState(this);
            DeadState = new PlayerDeadState(this);
            ShootState = new PlayerShootState(this);
            DrinkState = new PlayerDrinkState(this);

            // Arco, pociones y transformación: se añaden solos, sin tocar el prefab ni las escenas.
            RangedAttack = GetComponent<PlayerRangedAttack>();
            if (RangedAttack == null) RangedAttack = gameObject.AddComponent<PlayerRangedAttack>();
            Potions = GetComponent<PlayerPotionUser>();
            if (Potions == null) Potions = gameObject.AddComponent<PlayerPotionUser>();
            if (GetComponent<PlayerTransformation>() == null) gameObject.AddComponent<PlayerTransformation>();
        }

        private void OnEnable()
        {
            Health.Damaged += OnDamaged;
            Health.Died += OnDied;
            Health.Changed += OnHealthChanged;
            Jumped += RaiseJumpAction;
            AirJumped += RaiseAirJumpAction;
            Landed += RaiseLandAction;
            AttackStarted += RaiseAttackAction;
            StateMachine.StateChanged += OnStateChanged;
        }

        private void Start()
        {
            SetFacing(Facing);
            StateMachine.Initialize(IdleState);
            PlayerEvents.RaiseSpawned(Abilities);
            PlayerEvents.RaiseHealthChanged(Health.Current, Health.Max);
        }

        private void OnDisable()
        {
            Health.Damaged -= OnDamaged;
            Health.Died -= OnDied;
            Health.Changed -= OnHealthChanged;
            Jumped -= RaiseJumpAction;
            AirJumped -= RaiseAirJumpAction;
            Landed -= RaiseLandAction;
            AttackStarted -= RaiseAttackAction;
            StateMachine.StateChanged -= OnStateChanged;
            PlayerEvents.RaiseDespawned(Abilities);
        }

        private void OnValidate()
        {
            RecalculatePhysics();
            BuildGroundFilter();
        }

        private void FixedUpdate()
        {
            Tick++;
            LatchInput();
            UpdateGrounded();
            StateMachine.FixedTick();
        }

        #endregion

        #region Configuración

        private void ConfigureBody()
        {
            Body.bodyType = RigidbodyType2D.Dynamic;
            Body.gravityScale = 0f;
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // Sin fricción: con fricción el jugador se queda "pegado" a las paredes al saltar contra ellas.
            if (_collider.sharedMaterial == null)
                _collider.sharedMaterial = new PhysicsMaterial2D("PlayerFrictionless") { friction = 0f, bounciness = 0f };
        }

        /// <summary>Deriva gravedad y velocidades de altura y tiempo (Pittman, GDC 2016).</summary>
        public void RecalculatePhysics()
        {
            float h = Mathf.Max(0.01f, jump.jumpHeight);
            float t = Mathf.Max(0.01f, jump.timeToApex);
            RiseGravity = 2f * h / (t * t);
            JumpVelocity = 2f * h / t;
            FallGravity = RiseGravity * jump.fallGravityMultiplier;
            DoubleJumpVelocity = Mathf.Sqrt(2f * RiseGravity * Mathf.Max(0.01f, jump.doubleJumpHeight));

            CoyoteTicks = SecondsToTicks(jump.coyoteTime, 0);
            BufferTicks = SecondsToTicks(jump.jumpBufferTime, 0);
        }

        private void BuildGroundFilter()
        {
            _groundFilter = new ContactFilter2D { useTriggers = false };
            _groundFilter.SetLayerMask(groundCheck.groundMask);
            // Normales que apuntan hacia arriba (90° = arriba); excluye paredes y techos.
            _groundFilter.SetNormalAngle(90f - groundCheck.maxGroundAngle, 90f + groundCheck.maxGroundAngle);
        }

        /// <summary>Segundos → ticks fijos, redondeando (un countdown en float pierde un tick a 50 Hz).</summary>
        public int SecondsToTicks(float seconds, int minimum = 1)
        {
            float dt = Time.fixedDeltaTime > 0f ? Time.fixedDeltaTime : 0.02f;
            return Mathf.Max(minimum, Mathf.RoundToInt(seconds / dt));
        }

        #endregion

        #region Entrada (enganchada en Update, consumida aquí)

        private void LatchInput()
        {
            if (InputReader.ConsumeJumpPressed()) _lastJumpPressTick = Tick;
            JumpReleasedThisTick = InputReader.ConsumeJumpReleased();
            if (InputReader.ConsumeAttackPressed()) _lastAttackPressTick = Tick;
            if (InputReader.ConsumeDashPressed()) _lastDashPressTick = Tick;
        }

        public float MoveX => InputReader.MoveX;
        public float MoveY => InputReader.MoveY;
        public bool JumpHeld => InputReader.JumpHeld;
        public bool HasBufferedJump => Tick - _lastJumpPressTick <= BufferTicks;
        public bool HasBufferedDash => Tick - _lastDashPressTick <= BufferTicks;
        public bool HasBufferedAttack => Tick - _lastAttackPressTick <= BufferTicks;
        public bool WithinCoyote => Tick - LastGroundedTick <= CoyoteTicks;

        public bool TryConsumeAttack()
        {
            if (!HasBufferedAttack) return false;
            _lastAttackPressTick = Never;
            return true;
        }

        public void ConsumeJumpBuffer() => _lastJumpPressTick = Never;
        public void ConsumeDashBuffer() => _lastDashPressTick = Never;

        #endregion

        #region Suelo

        private void UpdateGrounded()
        {
            bool wasGrounded = IsGrounded;
            int hits = _collider.Cast(Vector2.down, _groundFilter, _groundHits, groundCheck.probeDistance);
            // Solo cuenta como suelo si no estamos subiendo: evita refrescar el coyote en el tick del salto.
            IsGrounded = hits > 0 && Body.linearVelocity.y <= 0.01f;

            if (!IsGrounded) return;
            LastGroundedTick = Tick;
            AirJumpUsed = false;
            AirDashUsed = false;
            AirCombosThisJump = 0;
            RisingSlashUsed = false;
            if (!wasGrounded) Landed?.Invoke();
        }

        #endregion

        #region Primitivas para los estados

        public void SetVelocity(float x, float y) => Body.linearVelocity = new Vector2(x, y);

        public void SetFacing(int direction)
        {
            Facing = direction >= 0 ? 1 : -1;
            if (visualRoot == null) return;
            Vector3 scale = visualRoot.localScale;
            scale.x = Mathf.Abs(scale.x) * Facing;
            visualRoot.localScale = scale;
        }

        public void FaceInput()
        {
            if (MoveX != 0f) SetFacing(MoveX > 0f ? 1 : -1);
        }

        /// <summary>
        /// Velocidad vertical del siguiente tick: corte de salto al soltar, gravedad asimétrica, apex hang
        /// y velocidad de caída máxima. Parte de la velocidad que dejó el solver (techo = vy 0).
        /// </summary>
        public float ComputeVerticalVelocity(bool allowApexHang = true)
        {
            float vy = Body.linearVelocity.y;

            if (JumpCutPending && JumpReleasedThisTick && vy > 0f)
            {
                vy *= jump.jumpCutMultiplier;
                JumpCutPending = false;
            }
            if (vy <= 0f) JumpCutPending = false;

            float gravity = vy > 0f ? RiseGravity : FallGravity;
            if (allowApexHang && JumpHeld && Mathf.Abs(vy) < jump.apexHangThreshold)
                gravity *= jump.apexHangGravityMultiplier;

            vy -= gravity * Time.fixedDeltaTime;
            return Mathf.Max(vy, -jump.maxFallSpeed);
        }

        /// <summary>Salto desde el suelo o dentro del coyote time, si hay una pulsación en el buffer.</summary>
        public bool TryGroundJump()
        {
            if (!HasBufferedJump || !WithinCoyote) return false;
            // Consumir ambos: sin esto, el coyote permitiría un segundo salto "gratis".
            ConsumeJumpBuffer();
            LastGroundedTick = Never;
            LaunchJump(JumpVelocity);
            Jumped?.Invoke();
            return true;
        }

        public bool TryAirJump()
        {
            if (!HasBufferedJump || AirJumpUsed || !Abilities.HasAbility(AbilityType.DoubleJump)) return false;
            ConsumeJumpBuffer();
            AirJumpUsed = true;
            LaunchJump(DoubleJumpVelocity);
            AirJumped?.Invoke();
            return true;
        }

        private void LaunchJump(float velocity)
        {
            IsGrounded = false;
            // Pulsación en el buffer ya soltada antes de despegar → salto corto directo.
            bool held = JumpHeld;
            JumpCutPending = held;
            SetVelocity(Body.linearVelocity.x, held ? velocity : velocity * jump.jumpCutMultiplier);
        }

        public bool CanBackdash =>
            IsGrounded && Tick >= BackdashReadyTick && HasBufferedDash && Abilities.HasAbility(AbilityType.Backdash);

        public bool CanAirDash =>
            !IsGrounded && !AirDashUsed && HasBufferedDash && Abilities.HasAbility(AbilityType.AirDash);

        public void GrantBackdashInvulnerability() => Health.GrantInvulnerability(dash.backdashInvulnerability);

        public void ChangeToGroundedOrAirborne()
        {
            if (!IsGrounded) StateMachine.ChangeState(AirborneState);
            else if (MoveX != 0f) StateMachine.ChangeState(RunState);
            else StateMachine.ChangeState(IdleState);
        }

        /// <param name="stepIndex">Golpe del Animator (0, 1, 2).</param>
        /// <param name="sound">Acción que oye el audio: Attack (el tercer golpe pasa a AttackFinisher solo),
        /// RisingSlash o Plunge.</param>
        internal void NotifyAttackStarted(int stepIndex, PlayerAction sound = PlayerAction.Attack)
        {
            _attackSound = sound;
            AttackStarted?.Invoke(stepIndex);
        }

        private PlayerAction _attackSound = PlayerAction.Attack;

        #endregion

        #region Daño

        private void OnDamaged(DamageInfo info)
        {
            if (!Health.IsAlive) return;

            float dx = info.Knockback.x != 0f ? info.Knockback.x : transform.position.x - info.HitPoint.x;
            KnockbackDirection = dx >= 0f ? 1 : -1;

            Health.GrantInvulnerability(hurt.invulnerability);
            _damageInvulnerableUntil = Time.time + hurt.invulnerability;
            StateMachine.ChangeState(HurtState, allowReentry: true);
        }

        private void OnDied(DamageInfo info)
        {
            StateMachine.ChangeState(DeadState);
            PlayerEvents.RaiseAction(PlayerAction.Death, transform.position);
            PlayerEvents.RaiseDied();
        }

        private void OnHealthChanged(int current, int max) => PlayerEvents.RaiseHealthChanged(current, max);

        /// <summary>Reaparece en un punto de control: vida llena, sin velocidad y de vuelta a Idle.</summary>
        public void Respawn(Vector2 position)
        {
            Body.position = position;
            transform.position = position;
            SetVelocity(0f, 0f);
            IsGliding = false;
            AirJumpUsed = false;
            AirDashUsed = false;
            AirCombosThisJump = 0;
            RisingSlashUsed = false;
            Health.Revive();
            Health.GrantInvulnerability(1f);
            _damageInvulnerableUntil = Time.time + 1f;
            InputReader.ClearLatches();
            StateMachine.ChangeState(IdleState, allowReentry: true);
            PlayerEvents.RaiseAction(PlayerAction.Respawn, position);
        }

        #endregion

        #region Eventos para audio y FX

        private void RaiseJumpAction() => PlayerEvents.RaiseAction(PlayerAction.Jump, transform.position);
        private void RaiseAirJumpAction() => PlayerEvents.RaiseAction(PlayerAction.AirJump, transform.position);
        private void RaiseLandAction() => PlayerEvents.RaiseAction(PlayerAction.Land, transform.position);
        private void RaiseAttackAction(int step)
        {
            PlayerAction action = _attackSound == PlayerAction.Attack && step >= 2 ? PlayerAction.AttackFinisher : _attackSound;
            PlayerEvents.RaiseAction(action, transform.position);
        }

        private void OnStateChanged(PlayerState previous, PlayerState next)
        {
            if (next == null) return;
            switch (next.Id)
            {
                case PlayerStateId.Backdash: PlayerEvents.RaiseAction(PlayerAction.Backdash, transform.position); break;
                case PlayerStateId.AirDash: PlayerEvents.RaiseAction(PlayerAction.AirDash, transform.position); break;
                case PlayerStateId.Hurt: PlayerEvents.RaiseAction(PlayerAction.Hurt, transform.position); break;
            }
        }

        #endregion
    }
}
