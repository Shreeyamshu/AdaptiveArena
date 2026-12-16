using System;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.AI
{
    /// <summary>
    /// Minimal finite state machine. It only knows how to swap states and tick
    /// the current one; all decision logic lives inside the individual states.
    /// </summary>
    public class EnemyStateMachine
    {
        public BasicEnemy Enemy { get; }
        public IEnemyState CurrentState { get; private set; }
        public string CurrentStateName => CurrentState != null ? CurrentState.Name : "None";

        /// <summary>Raised after a state change; used by animation adapters.</summary>
        public event Action<string> StateChanged;

        public EnemyStateMachine(BasicEnemy enemy)
        {
            Enemy = enemy;
        }

        public void ChangeState(IEnemyState next)
        {
            if (next == null) return;

            CurrentState?.Exit();
            CurrentState = next;
            CurrentState.Enter();
            StateChanged?.Invoke(CurrentState.Name);
        }

        public void Tick()
        {
            CurrentState?.Tick();
        }
    }
}
