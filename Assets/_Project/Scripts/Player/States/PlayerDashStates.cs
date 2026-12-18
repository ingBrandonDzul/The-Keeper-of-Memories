using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Backdash clásico: retrocede sin girarse, rápido al principio y frenando (curva 1 - t²), con
    /// invulnerabilidad al inicio. Si sale de un borde termina el recorrido en el aire.
    /// </summary>
    public sealed class PlayerBackdashState : PlayerState
    {
        private int _durationTicks;
        private int _direction;

        public PlayerBackdashState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Backdash;

        protected override void Enter()
        {
            Player.ConsumeDashBuffer();
            _direction = -Player.Facing;
            _durationTicks = Player.SecondsToTicks(Player.Dash.backdashDuration);
            Player.JumpCutPending = false;
            Player.GrantBackdashInvulnerability();
        }

        public override void Exit()
        {
            Player.BackdashReadyTick = Player.Tick + Player.SecondsToTicks(Player.Dash.backdashCooldown, 0);
        }

        protected override void OnFixedTick()
        {
            float t = Mathf.Clamp01((float)TicksInState / _durationTicks);
            float speed = Player.Dash.backdashSpeed * Player.DashDistanceMultiplier * (1f - t * t);
            Player.SetVelocity(_direction * speed, Player.ComputeVerticalVelocity(false));

            if (TicksInState >= _durationTicks) Player.ChangeToGroundedOrAirborne();
        }
    }

    /// <summary>Air Dash: horizontal y sin gravedad, uno por salto (se recarga al tocar suelo).</summary>
    public sealed class PlayerAirDashState : PlayerState
    {
        private int _durationTicks;
        private int _direction;

        public PlayerAirDashState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.AirDash;

        protected override void Enter()
        {
            Player.ConsumeDashBuffer();
            Player.AirDashUsed = true;
            Player.JumpCutPending = false;
            _direction = Player.MoveX != 0f ? (Player.MoveX > 0f ? 1 : -1) : Player.Facing;
            Player.SetFacing(_direction);
            _durationTicks = Player.SecondsToTicks(Player.Dash.airDashDuration);
        }

        protected override void OnFixedTick()
        {
            Player.SetVelocity(_direction * Player.Dash.airDashSpeed * Player.DashDistanceMultiplier, 0f);

            if (TicksInState < _durationTicks) return;

            // Al terminar no se conserva el impulso: vuelve la velocidad de control normal.
            Player.SetVelocity(Player.MoveX * Player.Movement.airSpeed, 0f);
            Player.ChangeToGroundedOrAirborne();
        }
    }
}
