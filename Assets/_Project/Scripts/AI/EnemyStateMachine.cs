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
        }

        public void Tick()
        {
            CurrentState?.Tick();
        }
    }
}
