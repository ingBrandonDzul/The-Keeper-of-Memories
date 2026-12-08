using UnityEngine;
using KeeperOfMemories.Combat;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Combo de 3 golpes. Cada golpe: arranque → activo (hitbox) → recuperación.
    /// - Pulsar Ataque durante el golpe lo pone en cola; encadena tras <c>comboLinkDelay</c> de recuperación.
    /// - En el suelo el jugador queda fijo (solo el avance del golpe); en el aire mantiene el control horizontal.
    /// - La recuperación se cancela con backdash o salto (estilo SotN).
    /// La dirección se fija al empezar cada golpe: se puede girar entre golpes, no a mitad.
    /// </summary>
    public sealed class PlayerAttackState : PlayerState
    {
        private enum Phase { Startup, Active, Recovery }

        private int _stepIndex;
        private AttackStep _step;
        private int _stepTick;
        private int _startupTicks;
        private int _activeTicks;
        private int _recoveryTicks;
        private int _linkTicks;
        private bool _queued;

        public PlayerAttackState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Attack;

        public int StepIndex => _stepIndex;

        protected override void Enter()
        {
            Player.IsGliding = false;
            BeginStep(0);
        }

        private void BeginStep(int index)
        {
            _stepIndex = index;
            _step = Player.Combat.GetStep(index);
            _stepTick = 0;
            _queued = false;

            float speed = Mathf.Max(0.1f, Player.Combat.AttackSpeedMultiplier);
            _startupTicks = Player.SecondsToTicks(_step.startup / speed, 0);
            _activeTicks = Player.SecondsToTicks(_step.active);
            _recoveryTicks = Player.SecondsToTicks(_step.recovery / speed, 0);
            _linkTicks = Player.SecondsToTicks(_step.comboLinkDelay / speed, 0);

            Player.FaceInput();
            Player.Combat.BeginSwing();
            Player.NotifyAttackStarted(index);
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

        protected override void OnFixedTick()
        {
            _stepTick++;
            Phase phase = CurrentPhase;
            bool hasNext = _stepIndex + 1 < Player.Combat.ComboLength;

            if (hasNext && Player.TryConsumeAttack()) _queued = true;

            if (phase == Phase.Recovery)
            {
                if (Player.CanBackdash)
                {
                    Machine.ChangeState(Player.BackdashState);
                    return;
                }

                if (Player.IsGrounded && Player.TryGroundJump())
                {
                    Machine.ChangeState(Player.AirborneState);
                    return;
                }

                int recoveryElapsed = _stepTick - _startupTicks - _activeTicks;
                if (_queued && hasNext && recoveryElapsed >= _linkTicks)
                {
                    BeginStep(_stepIndex + 1);
                    phase = Phase.Startup;
                }
            }

            if (phase == Phase.Active) Player.Combat.ProcessHitbox(_step, Player.Facing);

            float vy = Player.ComputeVerticalVelocity(false);
            float vx;
            if (Player.IsGrounded)
                vx = phase == Phase.Recovery ? 0f : Player.Facing * _step.lungeSpeed;
            else
                vx = Player.MoveX * Player.Movement.airSpeed;
            Player.SetVelocity(vx, vy);

            if (_stepTick >= _startupTicks + _activeTicks + _recoveryTicks)
                Player.ChangeToGroundedOrAirborne();
        }
    }
}
