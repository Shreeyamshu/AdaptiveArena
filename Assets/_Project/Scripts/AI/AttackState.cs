using UnityEngine;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.AI
{
    /// <summary>
    /// Attack: stand still, face the player and apply damage on a cooldown.
    /// Damage is only applied when the player is within range and line of sight
    /// is clear, so enemies cannot hit through walls. If the player moves out
    /// of range the enemy returns to Chase; if the player escapes it returns to
    /// patrol.
    /// </summary>
    public class AttackState : IEnemyState
    {
        public string Name => "Attack";

        private readonly BasicEnemy _enemy;

        public AttackState(BasicEnemy enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _enemy.StopMoving();
        }

        public void Tick()
        {
            if (_enemy.PlayerTransform == null)
            {
                _enemy.ChangeState(new PatrolState(_enemy));
                return;
            }

            float distance = _enemy.DistanceToPlayer();

            if (distance > _enemy.DisengageRange)
            {
                _enemy.ChangeState(new ReturnToPatrolState(_enemy));
                return;
            }

            // Slight hysteresis on the upper bound avoids state flicker at the
            // edge of attack range.
            if (distance > _enemy.AttackRange * 1.15f || !_enemy.CanSeePlayer(_enemy.AttackRange + 2f))
            {
                _enemy.ChangeState(new ChaseState(_enemy));
                return;
            }

            _enemy.FacePlayer();
            _enemy.TryAttackPlayer();
        }

        public void Exit()
        {
        }
    }
}
