using UnityEngine;
using UnityEngine.AI;
using AdaptiveArena.Data;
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
        private float nextRetreat;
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

            // Resume pursuit as soon as the target is outside usable attack range.
            if (distance > _enemy.AttackRange || !_enemy.CanSeePlayer(_enemy.AttackRange + 2f))
            {
                _enemy.ChangeState(new ChaseState(_enemy));
                return;
            }

            if (_enemy.Role == EnemyRole.Caster && Time.time >= nextRetreat)
            {
                nextRetreat = Time.time + .35f;
                var agent = _enemy.Agent;
                Vector3 away = _enemy.transform.position - _enemy.PlayerTransform.position;
                away.y = 0;
                Vector3 goal = _enemy.transform.position + away.normalized * 4;
                if (distance < 6 && agent.isOnNavMesh &&
                    NavMesh.SamplePosition(goal, out NavMeshHit point, 1, agent.areaMask) &&
                    !agent.Raycast(point.position, out _))
                    _enemy.MoveTo(point.position, 3.5f);
                else _enemy.StopMoving();
            }
            _enemy.FacePlayer();
            _enemy.TryAttackPlayer();
        }

        public void Exit()
        {
        }
    }
}
