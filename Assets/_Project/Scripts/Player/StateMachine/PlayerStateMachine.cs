using System;

namespace KeeperOfMemories.Player
{
    public enum PlayerStateId
    {
        Idle = 0,
        Run = 1,
        Airborne = 2,
        Backdash = 3,
        AirDash = 4,
        Attack = 5,
        Hurt = 6,
        Dead = 7,
        /// <summary>Disparo con el arco (Flecha de Luz).</summary>
        Shoot = 8,
        /// <summary>Bebiendo una Poción de Éter.</summary>
        Drink = 9,
    }

    /// <summary>
    /// Máquina de estados del jugador. Es una clase C# normal, no un MonoBehaviour: la posee el
    /// PlayerController y la avanza en cada FixedUpdate, así los tiempos son ticks fijos y el hitstop
    /// (timeScale 0, sin FixedUpdate) congela toda la lógica del jugador.
    /// </summary>
    public sealed class PlayerStateMachine
    {
        public PlayerState Current { get; private set; }
        public PlayerState Previous { get; private set; }

        /// <summary>(anterior, nuevo)</summary>
        public event Action<PlayerState, PlayerState> StateChanged;

        public void Initialize(PlayerState initial)
        {
            Current = initial ?? throw new ArgumentNullException(nameof(initial));
            Previous = null;
            Current.EnterInternal();
            StateChanged?.Invoke(null, Current);
        }

        /// <param name="allowReentry">Si es true, volver al mismo estado lo reinicia (p. ej., Hurt sobre Hurt).</param>
        public void ChangeState(PlayerState next, bool allowReentry = false)
        {
            if (next == null || (next == Current && !allowReentry)) return;

            Current?.Exit();
            Previous = Current;
            Current = next;
            Current.EnterInternal();
            StateChanged?.Invoke(Previous, Current);
        }

        public void FixedTick() => Current?.FixedTickInternal();
    }

    /// <summary>Base de los estados. Cada estado decide sus transiciones en OnFixedTick.</summary>
    public abstract class PlayerState
    {
        protected readonly PlayerController Player;

        protected PlayerState(PlayerController player) => Player = player;

        public abstract PlayerStateId Id { get; }

        /// <summary>Ticks fijos desde que se entró en el estado. Vale 1 en el primer OnFixedTick.</summary>
        protected int TicksInState { get; private set; }

        protected PlayerStateMachine Machine => Player.StateMachine;

        internal void EnterInternal()
        {
            TicksInState = 0;
            Enter();
        }

        internal void FixedTickInternal()
        {
            TicksInState++;
            OnFixedTick();
        }

        protected virtual void Enter() { }
        public virtual void Exit() { }
        protected abstract void OnFixedTick();

        public override string ToString() => Id.ToString();
    }
}
