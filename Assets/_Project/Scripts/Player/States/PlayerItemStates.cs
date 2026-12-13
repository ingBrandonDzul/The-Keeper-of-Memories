using KeeperOfMemories.Core;
using UnityEngine;

namespace KeeperOfMemories.Player
{
    /// <summary>
    /// Disparo con el arco. Sigue la hoja chr_keeper_shoot (0,06 + 0,08 + 0,08 + 0,10 s): tensa, suelta
    /// la Flecha de Luz al empezar el 3.er frame (ReleaseSeconds) y baja el arco. En el suelo se planta
    /// (sin deslizarse mientras apunta); en el aire mantiene la gravedad y el control horizontal. Después
    /// de soltar, saltar, atacar o un dash cancelan la recuperación.
    /// </summary>
    public sealed class PlayerShootState : PlayerState
    {
        public const float ReleaseSeconds = 0.14f;
        public const float TotalSeconds = 0.32f;

        private int _releaseTick;
        private int _endTick;
        private bool _released;

        public PlayerShootState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Shoot;

        protected override void Enter()
        {
            _released = false;
            _releaseTick = Player.SecondsToTicks(ReleaseSeconds);
            _endTick = Player.SecondsToTicks(TotalSeconds);
            Player.IsGliding = false;
            Player.FaceInput();
            PlayerEvents.RaiseAction(PlayerAction.BowDraw, Player.transform.position);
        }

        protected override void OnFixedTick()
        {
            float vy = Player.ComputeVerticalVelocity(false);
            float vx = Player.IsGrounded ? 0f : Player.MoveX * Player.Movement.airSpeed;
            Player.SetVelocity(vx, vy);

            if (!_released && TicksInState >= _releaseTick)
            {
                _released = true;
                Player.RangedAttack.Release();
            }

            if (_released && CancelIntoAction()) return;
            if (TicksInState >= _endTick) Player.ChangeToGroundedOrAirborne();
        }

        private bool CancelIntoAction()
        {
            if (Player.IsGrounded)
            {
                if (Player.TryGroundJump())
                {
                    Machine.ChangeState(Player.AirborneState);
                    return true;
                }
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
                return false;
            }
            if (Player.CanAirDash)
            {
                Machine.ChangeState(Player.AirDashState);
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Beber una Poción de Éter (hoja chr_keeper_drink, 0,76 s). Solo de pie en el suelo: el Guardián se
    /// detiene, saca el frasco, bebe y cura en HealSeconds. La poción se gasta al tragar: si un golpe o un
    /// salto interrumpen antes, la poción se conserva.
    /// </summary>
    public sealed class PlayerDrinkState : PlayerState
    {
        public const float HealSeconds = 0.30f;
        public const float TotalSeconds = 0.76f;

        private int _healTick;
        private int _endTick;
        private bool _healed;

        public PlayerDrinkState(PlayerController player) : base(player) { }

        public override PlayerStateId Id => PlayerStateId.Drink;

        protected override void Enter()
        {
            _healed = false;
            _healTick = Player.SecondsToTicks(HealSeconds);
            _endTick = Player.SecondsToTicks(TotalSeconds);
            Player.IsGliding = false;
            PlayerEvents.RaiseAction(PlayerAction.DrinkStart, Player.transform.position);
        }

        protected override void OnFixedTick()
        {
            Player.SetVelocity(0f, Player.ComputeVerticalVelocity(false));
            if (!Player.IsGrounded)
            {
                Machine.ChangeState(Player.AirborneState);
                return;
            }

            if (!_healed && TicksInState >= _healTick)
            {
                _healed = true;
                Player.Potions.ApplyPotion();
            }

            // Antes de tragar, saltar cancela (y la poción se conserva); después, se puede salir antes.
            if (Player.TryGroundJump())
            {
                Machine.ChangeState(Player.AirborneState);
                return;
            }
            if (_healed && Player.TryConsumeAttack())
            {
                Machine.ChangeState(Player.AttackState);
                return;
            }
            if (TicksInState >= _endTick) Player.ChangeToGroundedOrAirborne();
        }
    }
}
