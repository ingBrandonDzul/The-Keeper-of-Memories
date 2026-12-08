using KeeperOfMemories.Core;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Transiciones comunes en el suelo, en orden de prioridad: ataque → backdash → salto → caída.
    /// </summary>
    public abstract class PlayerGroundedState : PlayerState
    {
        protected PlayerGroundedState(PlayerController player) : base(player) { }

        /// <summary>Devuelve true si cambió de estado (el llamador debe salir).</summary>
        protected bool HandleGroundedTransitions()
        {
            if (Player.TryConsumeAttack())
            {
                Machine.ChangeState(Player.AttackState);
                return true;
            }

            if (Player.CanBackdash)
            {
                Machine.ChangeState(Player.BackdashState);
                return true;
            }

            if (Player.TryGroundJump())
            {
                Machine.ChangeState(Player.AirborneState);
                return true;
            }

            if (!Player.IsGrounded)
            {
                // Al caer de un borde el coyote sigue abierto: AirborneState aún acepta el salto.
                Machine.ChangeState(Player.AirborneState);
                return true;
            }

            return false;
        }
    }

    public sealed class PlayerIdleState : PlayerGroundedState
    {
        public PlayerIdleState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Idle;

        protected override void OnFixedTick()
        {
            if (HandleGroundedTransitions()) return;

            if (Player.MoveX != 0f)
            {
                Machine.ChangeState(Player.RunState);
                return;
            }

            Player.SetVelocity(0f, Player.ComputeVerticalVelocity(false));
        }
    }

    public sealed class PlayerRunState : PlayerGroundedState
    {
        private const float FootstepSeconds = 0.28f;

        public PlayerRunState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Run;

        protected override void OnFixedTick()
        {
            if (HandleGroundedTransitions()) return;

            if (Player.MoveX == 0f)
            {
                // Parada en seco: sin inercia ni derrape.
                Player.SetVelocity(0f, Player.ComputeVerticalVelocity(false));
                Machine.ChangeState(Player.IdleState);
                return;
            }

            Player.FaceInput();
            Player.SetVelocity(Player.MoveX * Player.Movement.runSpeed, Player.ComputeVerticalVelocity(false));

            // Un paso cada FootstepSeconds (el primero no coincide con el sonido de aterrizar).
            int stepTicks = Player.SecondsToTicks(FootstepSeconds);
            if (stepTicks > 0 && TicksInState % stepTicks == 0)
                PlayerEvents.RaiseAction(PlayerAction.Footstep, Player.transform.position);
        }
    }
}
