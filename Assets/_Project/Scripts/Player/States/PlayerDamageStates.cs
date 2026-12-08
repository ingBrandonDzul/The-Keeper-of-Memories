using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>Retroceso diagonal y aturdimiento corto. La invulnerabilidad la concede PlayerController.</summary>
    public sealed class PlayerHurtState : PlayerState
    {
        private int _stunTicks;

        public PlayerHurtState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Hurt;

        protected override void Enter()
        {
            Player.IsGliding = false;
            Player.JumpCutPending = false;
            _stunTicks = Player.SecondsToTicks(Player.Hurt.stunDuration);
            Vector2 knockback = Player.Hurt.knockback;
            Player.SetVelocity(Player.KnockbackDirection * knockback.x, knockback.y);
        }

        protected override void OnFixedTick()
        {
            float vx = Player.Body.linearVelocity.x;
            if (Player.IsGrounded && TicksInState > 2)
                vx = Mathf.MoveTowards(vx, 0f, 40f * Time.fixedDeltaTime);

            Player.SetVelocity(vx, Player.ComputeVerticalVelocity(false));

            if (TicksInState >= _stunTicks) Player.ChangeToGroundedOrAirborne();
        }
    }

    public sealed class PlayerDeadState : PlayerState
    {
        public PlayerDeadState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Dead;

        protected override void Enter()
        {
            Player.IsGliding = false;
            Player.SetVelocity(0f, Mathf.Min(0f, Player.Body.linearVelocity.y));
        }

        protected override void OnFixedTick()
        {
            Player.SetVelocity(0f, Player.ComputeVerticalVelocity(false));
        }
    }
}
