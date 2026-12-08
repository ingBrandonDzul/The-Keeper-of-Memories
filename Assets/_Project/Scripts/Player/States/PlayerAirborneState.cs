using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Subida y caída. Resuelve una pulsación de Salto en este orden: salto desde el suelo/coyote →
    /// doble salto → planeo (Page Glide). Air control total e instantáneo.
    /// </summary>
    public sealed class PlayerAirborneState : PlayerState
    {
        public PlayerAirborneState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Airborne;

        public override void Exit() => Player.IsGliding = false;

        protected override void OnFixedTick()
        {
            if (Player.TryConsumeAttack())
            {
                // En el aire: combo aéreo, Corte Ascendente (arriba) o Picada (abajo).
                Machine.ChangeState(Player.AirAttackState);
                return;
            }

            if (Player.CanAirDash)
            {
                Machine.ChangeState(Player.AirDashState);
                return;
            }

            if (Player.TryGroundJump() || Player.TryAirJump())
            {
                Player.IsGliding = false;
            }
            else if (Player.HasBufferedJump && Player.Abilities.HasAbility(AbilityType.PageGlide))
            {
                // Sin saltos disponibles: la pulsación abre el planeo mientras se mantenga el botón.
                Player.ConsumeJumpBuffer();
                Player.IsGliding = true;
                PlayerEvents.RaiseAction(PlayerAction.Glide, Player.transform.position);
            }

            if (Player.IsGliding && !Player.JumpHeld) Player.IsGliding = false;

            float vy = Player.ComputeVerticalVelocity(!Player.IsGliding);
            if (Player.IsGliding && vy < -Player.Jump.glideFallSpeed) vy = -Player.Jump.glideFallSpeed;

            float speed = Player.Movement.airSpeed * (Player.IsGliding ? Player.Jump.glideHorizontalMultiplier : 1f);
            Player.FaceInput();
            Player.SetVelocity(Player.MoveX * speed, vy);

            if (Player.IsGrounded && vy <= 0f)
            {
                Machine.ChangeState(Player.MoveX != 0f ? (PlayerState)Player.RunState : Player.IdleState);
            }
        }
    }
}
