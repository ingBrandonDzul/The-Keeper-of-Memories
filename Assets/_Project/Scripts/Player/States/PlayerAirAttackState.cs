using KeeperOfMemories.Combat;
using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Ataques en el aire. Se elige al pulsar Atacar según la dirección:
    /// - Sin dirección: combo aéreo de 3 golpes (Tajo → Revés → Giro del Guardián, que da una vuelta completa
    ///   y golpea alrededor). Los dos primeros combos de cada salto frenan la caída para poder encadenar.
    /// - Arriba: Corte Ascendente (una vez por salto): impulso hacia arriba y lanza al enemigo.
    /// - Abajo: Picada de Tinta: cae en picado con la espada; al golpear rebota (y recupera doble salto,
    ///   dash y corte ascendente); al tocar el suelo suelta una onda que golpea a ambos lados.
    /// La recuperación del combo y del corte se cancela con air dash o doble salto.
    /// Los sprites son los del combo de suelo; el giro y la picada rotan la raíz visual (rotación en Z
    /// alrededor del centro del cuerpo: T(c) · R(θ) · T(−c)).
    /// </summary>
    public sealed class PlayerAirAttackState : PlayerState
    {
        private enum Move { Combo, Rising, Plunge, Landing }
        private enum Phase { Startup, Active, Recovery }

        private const float HoverFallSpeed = 2.5f;
        private const float RisingLift = 8.5f;
        private const float PlungeSpeed = 22f;
        private static readonly Vector3 BodyCenter = new Vector3(0f, 1.1f, 0f);
        private static readonly Color SlashColor = new Color(0.95f, 0.85f, 0.55f);
        private static readonly Color InkColor = new Color(0.66f, 0.42f, 0.92f);

        private Move _move;
        private int _stepIndex;
        private AttackStep _step;
        private int _stepTick;
        private int _startupTicks;
        private int _activeTicks;
        private int _recoveryTicks;
        private int _linkTicks;
        private bool _queued;
        private bool _hover;
        private Vector3 _visualBase;
        private bool _visualCaptured;

        public PlayerAirAttackState(PlayerController player) : base(player) { }

        // Para el Animator, el audio y el resto del juego es un ataque normal.
        public override PlayerStateId Id => PlayerStateId.Attack;

        protected override void Enter()
        {
            Player.IsGliding = false;
            Transform visual = Player.VisualRoot;
            _visualCaptured = visual != null;
            if (_visualCaptured) _visualBase = visual.localPosition;

            if (Player.MoveY < -0.5f) BeginPlunge();
            else if (Player.MoveY > 0.5f && !Player.RisingSlashUsed) BeginRising();
            else BeginCombo(0);
        }

        public override void Exit() => SetVisualAngle(0f);

        #region Inicio de cada golpe

        private void BeginCombo(int index)
        {
            _move = Move.Combo;
            if (index == 0) Player.AirCombosThisJump++;
            _hover = Player.AirCombosThisJump <= 2;
            BeginStep(Player.Combat.GetAirStep(index), index, Mathf.Min(index, 2));
        }

        private void BeginRising()
        {
            _move = Move.Rising;
            Player.RisingSlashUsed = true;
            BeginStep(Player.Combat.RisingSlash, 0, 1, PlayerAction.RisingSlash);
        }

        private void BeginPlunge()
        {
            _move = Move.Plunge;
            BeginStep(Player.Combat.PlungeStrike, 0, 2, PlayerAction.Plunge);
        }

        private void BeginLanding()
        {
            _move = Move.Landing;
            BeginStep(Player.Combat.PlungeShockwave, 0, -1);
            SetVisualAngle(0f);
            Vector2 feet = Player.transform.position;
            CameraShake.AddTrauma(0.4f);
            PlayerEvents.RaiseAction(PlayerAction.PlungeLand, feet);
            SpriteFx.Burst(feet + Vector2.right * 0.8f, InkColor, 10, 4f, 0.5f, -2f);
            SpriteFx.Burst(feet + Vector2.left * 0.8f, InkColor, 10, 4f, 0.5f, -2f);
        }

        /// <param name="visualIndex">Golpe del Animator (0, 1, 2) cuyo sprite se usa; −1 = no cambiar.</param>
        /// <param name="sound">Lo que oye el audio al empezar el golpe.</param>
        private void BeginStep(AttackStep step, int index, int visualIndex, PlayerAction sound = PlayerAction.Attack)
        {
            _stepIndex = index;
            _step = step;
            _stepTick = 0;
            _queued = false;

            float speed = Mathf.Max(0.1f, Player.Combat.EffectiveAttackSpeed);
            _startupTicks = Player.SecondsToTicks(step.startup / speed, 0);
            _activeTicks = Player.SecondsToTicks(step.active);
            _recoveryTicks = Player.SecondsToTicks(step.recovery / speed, 0);
            _linkTicks = Player.SecondsToTicks(step.comboLinkDelay / speed, 0);

            if (_move != Move.Landing) Player.FaceInput();
            Player.Combat.BeginSwing();
            if (visualIndex >= 0) Player.NotifyAttackStarted(visualIndex, sound);
        }

        private Phase CurrentPhase
        {
            get
            {
                if (_stepTick <= _startupTicks) return Phase.Startup;
                if (_stepTick <= _startupTicks + _activeTicks) return Phase.Active;
                return Phase.Recovery;
            }
        }

        #endregion

        protected override void OnFixedTick()
        {
            _stepTick++;
            switch (_move)
            {
                case Move.Combo: TickCombo(); break;
                case Move.Rising: TickRising(); break;
                case Move.Plunge: TickPlunge(); break;
                case Move.Landing: TickLanding(); break;
            }
        }

        private void TickCombo()
        {
            Phase phase = CurrentPhase;
            bool hasNext = _stepIndex + 1 < Player.Combat.AirComboLength;
            if (hasNext && Player.TryConsumeAttack()) _queued = true;

            if (phase == Phase.Recovery)
            {
                if (TryCancelRecovery()) return;
                int recoveryElapsed = _stepTick - _startupTicks - _activeTicks;
                if (_queued && hasNext && recoveryElapsed >= _linkTicks)
                {
                    BeginCombo(_stepIndex + 1);
                    phase = Phase.Startup;
                }
            }

            if (phase == Phase.Active) Strike(_hover ? 3.5f : 0f);

            // El Giro del Guardián da una vuelta completa durante arranque + golpe.
            bool spin = _stepIndex == Player.Combat.AirComboLength - 1;
            if (spin)
            {
                float t = Mathf.Clamp01(_stepTick / (float)Mathf.Max(1, _startupTicks + _activeTicks));
                SetVisualAngle(-360f * Mathf.SmoothStep(0f, 1f, t) * Player.Facing);
            }

            float vy = Player.ComputeVerticalVelocity(false);
            if (_hover && vy < -HoverFallSpeed) vy = -HoverFallSpeed;
            Player.SetVelocity(Player.MoveX * Player.Movement.airSpeed * 0.8f, vy);

            if (Player.IsGrounded && vy <= 0f && phase != Phase.Active)
            {
                Player.ChangeToGroundedOrAirborne();
                return;
            }
            if (_stepTick >= _startupTicks + _activeTicks + _recoveryTicks) Player.ChangeToGroundedOrAirborne();
        }

        private void TickRising()
        {
            Phase phase = CurrentPhase;
            float vy = _stepTick == 1 ? RisingLift : Player.ComputeVerticalVelocity(false);

            if (phase == Phase.Recovery && TryCancelRecovery()) return;
            if (phase == Phase.Active) Strike(0f);

            // Inclinación hacia arriba durante el corte, que vuelve a 0 en la recuperación.
            float total = _startupTicks + _activeTicks;
            float tilt = phase == Phase.Recovery
                ? Mathf.Lerp(35f, 0f, (_stepTick - total) / Mathf.Max(1f, _recoveryTicks))
                : 35f * Mathf.Clamp01(_stepTick / Mathf.Max(1f, _startupTicks));
            SetVisualAngle(tilt * Player.Facing);

            Player.SetVelocity(Player.MoveX * Player.Movement.airSpeed * 0.6f, vy);
            if (_stepTick >= _startupTicks + _activeTicks + _recoveryTicks) Player.ChangeToGroundedOrAirborne();
        }

        private void TickPlunge()
        {
            if (_stepTick <= _startupTicks)
            {
                // Breve pausa en el aire antes de caer: se lee la intención.
                SetVisualAngle(-70f * Player.Facing * (_stepTick / Mathf.Max(1f, _startupTicks)));
                Player.SetVelocity(0f, 1.5f);
                return;
            }

            SetVisualAngle(-70f * Player.Facing);
            if (Player.IsGrounded)
            {
                BeginLanding();
                return;
            }

            int hits = Player.Combat.ProcessHitbox(_step, Player.Facing);
            if (hits > 0)
            {
                // Rebote (pogo): sube y recupera el doble salto, el dash y el corte ascendente.
                Player.AirJumpUsed = false;
                Player.AirDashUsed = false;
                Player.RisingSlashUsed = false;
                Player.AirCombosThisJump = 0;
                Player.SetVelocity(Player.MoveX * Player.Movement.airSpeed, Player.JumpVelocity * 0.85f);
                SpriteFx.Burst((Vector2)Player.transform.position, InkColor, 12, 3.5f, 0.45f);
                Machine.ChangeState(Player.AirborneState);
                return;
            }

            if (_stepTick % 3 == 0)
                SpriteFx.Burst((Vector2)Player.transform.position + Vector2.up * 0.6f, InkColor, 1, 0.5f, 0.3f, 1f);
            Player.SetVelocity(Player.MoveX * 2f, -PlungeSpeed);
        }

        private void TickLanding()
        {
            Phase phase = CurrentPhase;
            if (phase != Phase.Recovery) Player.Combat.ProcessHitbox(_step, Player.Facing);
            Player.SetVelocity(0f, Player.ComputeVerticalVelocity(false));
            if (_stepTick >= _startupTicks + _activeTicks + _recoveryTicks) Player.ChangeToGroundedOrAirborne();
        }

        /// <summary>Golpe del tick activo; con <paramref name="bounce"/> &gt; 0, acertar da un pequeño impulso hacia arriba.</summary>
        private void Strike(float bounce)
        {
            if (_stepTick == _startupTicks + 1)
            {
                Vector2 center = (Vector2)Player.transform.position +
                                 new Vector2(_step.hitboxOffset.x * Player.Facing, _step.hitboxOffset.y);
                SpriteFx.Burst(center, SlashColor, 5, 2.5f, 0.3f, 0f);
            }
            int hits = Player.Combat.ProcessHitbox(_step, Player.Facing);
            if (hits > 0 && bounce > 0f && Player.Body.linearVelocity.y < bounce)
                Player.SetVelocity(Player.Body.linearVelocity.x, bounce);
        }

        private bool TryCancelRecovery()
        {
            if (Player.CanAirDash)
            {
                Machine.ChangeState(Player.AirDashState);
                return true;
            }
            if (Player.TryGroundJump() || Player.TryAirJump())
            {
                Machine.ChangeState(Player.AirborneState);
                return true;
            }
            return false;
        }

        /// <summary>Gira la raíz visual alrededor del centro del cuerpo (no de los pies).</summary>
        private void SetVisualAngle(float degrees)
        {
            if (!_visualCaptured) return;
            Transform visual = Player.VisualRoot;
            if (visual == null) return;
            Quaternion rotation = Quaternion.Euler(0f, 0f, degrees);
            visual.localRotation = rotation;
            visual.localPosition = _visualBase + BodyCenter - rotation * BodyCenter;
        }
    }
}
