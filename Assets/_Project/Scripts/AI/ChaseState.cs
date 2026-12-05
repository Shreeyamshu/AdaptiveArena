using UnityEngine;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.AI
{
    /// <summary>
    /// Chase: follow the player using the NavMeshAgent. Switches to Attack once
    /// within attack range with line of sight, or to ReturnToPatrol when the
    /// player escapes past the disengagement range.
    /// </summary>
    public class ChaseState : IEnemyState
    {
        public string Name => "Chase";

        private readonly BasicEnemy _enemy;

        public ChaseState(BasicEnemy enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            if (_enemy.Agent != null)
            {
                _enemy.Agent.isStopped = false;
                _enemy.Agent.speed = _enemy.ChaseSpeed;
            }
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

            if (distance <= _enemy.AttackRange && _enemy.CanSeePlayer(_enemy.AttackRange + 2f))
            {
                _enemy.ChangeState(new AttackState(_enemy));
                return;
            }

            _enemy.MoveTo(_enemy.PlayerTransform.position, _enemy.ChaseSpeed);
        }

        public void Exit()
        {
        }
    }
}
