using UnityEngine;
using AdaptiveArena.Enemies;

namespace AdaptiveArena.AI
{
    /// <summary>
    /// Patrol: walk between assigned waypoints, waiting briefly at each one.
    /// Transitions to Chase when the player is detected within detection range
    /// and there is a clear line of sight.
    /// </summary>
    public class PatrolState : IEnemyState
    {
        public string Name => "Patrol";

        private readonly BasicEnemy _enemy;
        private int _waypointIndex;
        private bool _waiting;
        private float _waitTimer;

        public PatrolState(BasicEnemy enemy)
        {
            _enemy = enemy;
        }

        public void Enter()
        {
            _waypointIndex = 0;
            _waiting = false;
            _waitTimer = 0f;

            if (_enemy.PatrolWaypoints == null || _enemy.PatrolWaypoints.Length == 0)
            {
                _enemy.StopMoving();
                return;
            }

            MoveToCurrentWaypoint();
        }

        public void Tick()
        {
            // Detection check comes first so patrolling enemies react promptly.
            if (_enemy.DistanceToPlayer() <= _enemy.DetectionRange && _enemy.CanSeePlayer(_enemy.DetectionRange))
            {
                _enemy.ChangeState(new ChaseState(_enemy));
                return;
            }

            Transform[] waypoints = _enemy.PatrolWaypoints;
            if (waypoints == null || waypoints.Length == 0) return;

            if (_waiting)
            {
                _waitTimer -= Time.deltaTime;
                if (_waitTimer <= 0f)
                {
                    _waiting = false;
                    _waypointIndex = (_waypointIndex + 1) % waypoints.Length;
                    MoveToCurrentWaypoint();
                }
                return;
            }

            if (_enemy.Agent != null && !_enemy.Agent.pathPending &&
                _enemy.Agent.remainingDistance <= _enemy.Agent.stoppingDistance + 0.2f)
            {
                _waiting = true;
                _waitTimer = _enemy.WaypointWaitTime;
            }
        }

        public void Exit()
        {
            _enemy.StopMoving();
        }

        private void MoveToCurrentWaypoint()
        {
            Transform[] waypoints = _enemy.PatrolWaypoints;
            if (waypoints == null || waypoints.Length == 0) return;

            Transform waypoint = waypoints[_waypointIndex];
            if (waypoint != null)
            {
                _enemy.MoveTo(waypoint.position, _enemy.PatrolSpeed);
            }
        }
    }
}
