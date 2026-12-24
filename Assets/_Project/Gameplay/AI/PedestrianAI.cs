using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Walking routine for civil pedestrians. Uses serialized patrol waypoints, and generates a
    /// local sidewalk circuit automatically when a scene NPC has none (anti-statue fallback).
    /// </summary>
    [RequireComponent(typeof(NpcBrain))]
    [RequireComponent(typeof(Damageable))]
    public class PedestrianAI : MonoBehaviour
    {
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float fallbackRadius = 6f;
        [SerializeField] private float pauseMinSeconds = 1.5f;
        [SerializeField] private float pauseMaxSeconds = 4.0f;
        [SerializeField] private bool aggressiveWhenAttacked = false;
        [SerializeField] private float fleeDurationSeconds = 4f;

        private NpcBrain _brain;
        private Damageable _damageable;
        private Transform[] _fallbackPoints;
        private int _waypointIndex;
        private float _pauseTimer;
        private float _fleeTimer;
        private Vector3 _fleeFrom;
        private bool _initialized;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void Update()
        {
            TickRoutine(Time.deltaTime);
        }

        private void OnDestroy()
        {
            if (_damageable != null)
            {
                _damageable.OnDamaged -= HandleDamaged;
            }
            DestroyFallbackWaypoints();
        }

        private void DestroyFallbackWaypoints()
        {
            if (_fallbackPoints == null) return;
            for (int i = 0; i < _fallbackPoints.Length; i++)
            {
                if (_fallbackPoints[i] != null) Destroy(_fallbackPoints[i].gameObject);
            }
            _fallbackPoints = null;
        }

        private void EnsureInitialized()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_damageable == null) _damageable = GetComponent<Damageable>();
            if (_initialized) return;
            _initialized = true;
            if (_damageable != null)
            {
                _damageable.OnDamaged += HandleDamaged;
            }
        }

        /// <summary>Builds a small loop of local waypoints around origin and assigns them to the NPC.</summary>
        public void EnsureFallbackWaypoints(Vector3 origin, float radius = 6f)
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_fallbackPoints != null && _fallbackPoints.Length > 0)
            {
                if (_brain != null) _brain.SetPatrolPoints(_fallbackPoints);
                return;
            }

            float r = Mathf.Max(1f, radius > 0f ? radius : fallbackRadius);
            Vector3[] offsets =
            {
                new Vector3(r, 0f, 0f),
                new Vector3(0f, 0f, r),
                new Vector3(-r, 0f, 0f),
                new Vector3(0f, 0f, -r)
            };
            _fallbackPoints = new Transform[offsets.Length];
            for (int i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject($"PedestrianWaypoint_{i}");
                go.transform.position = origin + offsets[i];
                _fallbackPoints[i] = go.transform;
            }
            if (_brain != null)
            {
                _brain.SetPatrolPoints(_fallbackPoints);
            }
        }

        public void TickRoutine(float deltaTime)
        {
            EnsureInitialized();
            if (_brain == null || _damageable == null) return;
            if (deltaTime <= 0f) return;

            if (_damageable.State.IsKnockedOut)
            {
                _brain.SetState(NpcBrainState.KnockedOut);
                return;
            }
            if (_damageable.State.IsStunned) return;

            if (_brain.CurrentState == NpcBrainState.Flee || _brain.CurrentState == NpcBrainState.Combat)
            {
                if (_fleeTimer > 0f)
                {
                    _fleeTimer -= deltaTime;
                    if (_brain.CurrentState == NpcBrainState.Flee)
                    {
                        Vector3 dir = transform.position - _fleeFrom;
                        dir.y = 0f;
                        if (dir.sqrMagnitude < 0.01f) dir = -transform.forward;
                        _brain.MoveTowards(transform.position + dir.normalized * 3f, 1.25f, deltaTime);
                    }
                    return;
                }
            }

            if (!_brain.HasPatrolPoints && (_fallbackPoints == null || _fallbackPoints.Length == 0))
            {
                EnsureFallbackWaypoints(transform.position, fallbackRadius);
            }
            if (!_brain.HasPatrolPoints)
            {
                _brain.SetState(NpcBrainState.Patrol);
                return;
            }

            _brain.SetState(NpcBrainState.Patrol);
            if (_pauseTimer > 0f)
            {
                _pauseTimer -= deltaTime;
                return;
            }

            var points = _fallbackPoints != null && _fallbackPoints.Length > 0 ? _fallbackPoints : patrolPoints;
            if (points == null || points.Length == 0)
            {
                if (_brain != null) _brain.TickPatrol(deltaTime);
                return;
            }

            Transform target = points[_waypointIndex % points.Length];
            if (target == null)
            {
                _waypointIndex = (_waypointIndex + 1) % points.Length;
                return;
            }

            _brain.MoveTowards(target.position, 0.75f, deltaTime);
            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= 0.6f)
            {
                _waypointIndex = (_waypointIndex + 1) % points.Length;
                _pauseTimer = Random.Range(pauseMinSeconds, pauseMaxSeconds);
            }
        }

        private void HandleDamaged(float amount, string attackerId)
        {
            EnsureInitialized();
            if (_brain == null) return;
            if (_damageable != null && _damageable.State.IsKnockedOut)
            {
                _brain.SetState(NpcBrainState.KnockedOut);
                return;
            }
            _fleeTimer = Mathf.Max(0.5f, fleeDurationSeconds);
            _fleeFrom = transform.position - Vector3.forward;
            _brain.SetState(aggressiveWhenAttacked ? NpcBrainState.Combat : NpcBrainState.Flee);
        }
    }
}
