using UnityEngine;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.AI
{
    /// <summary>
    /// ReturnToPatrol: walk back to the nearest patrol waypoint after the player
    /// has disengaged. Re-acquires the player if seen again, otherwise resumes
    /// normal patrol once the waypoint is reached.
    /// </summary>
    public class ReturnToPatrolState : IEnemyState
    {
        public string Name => "ReturnToPatrol";

        private readonly BasicEnemy _enemy;
        private bool _hasTarget;

        public ReturnToPatrolState(BasicEnemy enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            if (_enemy.Agent != null)
            {
                _enemy.Agent.speed = _enemy.PatrolSpeed;
            }

            Transform nearest = GetNearestWaypoint();
            _hasTarget = nearest != null;

            if (_hasTarget)
            {
                _enemy.MoveTo(nearest.position, _enemy.PatrolSpeed);
            }
            else
            {
                _enemy.ChangeState(new PatrolState(_enemy));
            }
        }

        public void Tick()
        {
            if (_enemy.DistanceToPlayer() <= _enemy.DetectionRange && _enemy.CanSeePlayer(_enemy.DetectionRange))
            {
                _enemy.ChangeState(new ChaseState(_enemy));
                return;
            }

            if (!_hasTarget)
            {
                _enemy.ChangeState(new PatrolState(_enemy));
                return;
            }

            if (_enemy.Agent != null && !_enemy.Agent.pathPending &&
                _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance + 0.3f)
            {
                _enemy.ChangeState(new PatrolState(_enemy));
            }
        }

        public void Exit()
        {
        }

        private Transform GetNearestWaypoint()
        {
            Transform[] waypoints = _enemy.PatrolWaypoints;
            if (waypoints == null || waypoints.Length == 0) return null;

            Transform nearest = null;
            float nearestDistance = float.PositiveInfinity;

            foreach (Transform waypoint in waypoints)
            {
                if (waypoint == null) continue;

                float distance = Vector3.Distance(_enemy.transform.position, waypoint.position);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearest = waypoint;
                }
            }

            return nearest;
        }
    }
}
