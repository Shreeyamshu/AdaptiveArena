namespace AdaptiveArena.AI
{
    /// <summary>
    /// Contract for a single enemy FSM state. Each state lives in its own class
    /// and receives the owning <see cref="AdaptiveArena.Enemies.BasicEnemy"/>.
    /// </summary>
    public interface IEnemyState
    {
        /// <summary>Human readable name (shown for debugging).</summary>
        string Name { get; }

        /// <summary>Called once when the state becomes active.</summary>
        void Enter();

        /// <summary>Called every frame while the state is active.</summary>
        void Tick();

        /// <summary>Called once when the state is left.</summary>
        void Exit();
    }
}
