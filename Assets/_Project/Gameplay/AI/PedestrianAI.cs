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
    [RequireComponent(typeof(PerceptionSensor))]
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
        private PerceptionSensor _sensor;
        private Transform _player;
        private PlayerKoHandler _playerKo;
        private MeleeCombatController _playerCombat;
        private Transform[] _fallbackPoints;
        private int _waypointIndex;
        private float _pauseTimer;
        private float _fleeTimer;
        private float _attackTimer;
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
            if (_sensor != null)
            {
                _sensor.OnCrimeDetected -= HandleCrimeDetected;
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
            if (_sensor == null) _sensor = GetComponent<PerceptionSensor>();
            if (_initialized) return;
            _initialized = true;
            if (_damageable != null)
            {
                _damageable.OnDamaged += HandleDamaged;
            }
            if (_sensor != null)
            {
                _sensor.OnCrimeDetected += HandleCrimeDetected;
            }
        }

        private void HandleCrimeDetected(Cuidacoches.Core.Events.CrimeCommittedEvent evt)
        {
            if (_brain == null || _damageable == null || _damageable.State.IsKnockedOut) return;
            _fleeTimer = Mathf.Max(0.5f, fleeDurationSeconds);
            _fleeFrom = evt.Position;
            _brain.SetState(NpcBrainState.Flee);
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

        public void ApplyReaction(NpcBrainState state, Vector3 threatOrigin, float durationSeconds = 4f)
        {
            EnsureInitialized();
            if (_brain == null) return;
            if (_damageable != null && _damageable.State.IsKnockedOut)
            {
                _brain.SetState(NpcBrainState.KnockedOut);
                return;
            }
            _fleeTimer = Mathf.Max(0.5f, durationSeconds);
            _fleeFrom = threatOrigin;
            _brain.SetState(state);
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

            if (_attackTimer > 0f) _attackTimer -= deltaTime;

            if (_brain.CurrentState == NpcBrainState.Flee ||
                _brain.CurrentState == NpcBrainState.Combat ||
                _brain.CurrentState == NpcBrainState.ReactToPlayer)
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
                    else if (_brain.CurrentState == NpcBrainState.Combat)
                    {
                        if (_player == null)
                        {
                            var playerObj = GameObject.FindWithTag("Player");
                            if (playerObj != null)
                            {
                                _player = playerObj.transform;
                                _playerKo = playerObj.GetComponent<PlayerKoHandler>();
                                _playerCombat = playerObj.GetComponent<MeleeCombatController>();
                            }
                        }
                        if (_player != null)
                        {
                            float dist = Vector3.Distance(transform.position, _player.position);
                            if (dist > 1.7f)
                            {
                                _brain.MoveTowards(_player.position, 1.0f, deltaTime);
                            }
                            else if (_attackTimer <= 0f && _playerKo != null)
                            {
                                _attackTimer = 1.25f;
                                bool blocking = _playerCombat != null && _playerCombat.IsBlocking;
                                _playerKo.ApplyIncomingDamage(6f, fromPolice: false, _brain.NpcId, isBlocking: blocking);
                            }
                        }
                    }
                    return;
                }
            }

            bool hasLocal = patrolPoints != null && patrolPoints.Length > 0;
            bool hasFallback = _fallbackPoints != null && _fallbackPoints.Length > 0;
            if (!_brain.HasPatrolPoints && !hasLocal && !hasFallback)
            {
                EnsureFallbackWaypoints(transform.position, fallbackRadius);
            }

            _brain.SetState(NpcBrainState.Patrol);
            if (_pauseTimer > 0f)
            {
                _pauseTimer -= deltaTime;
                return;
            }

            var points = hasFallback
                ? _fallbackPoints
                : (hasLocal ? patrolPoints : _brain.PatrolPoints);
            if (points == null || points.Length == 0)
            {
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
            if (_player == null)
            {
                var playerObj = GameObject.FindWithTag("Player");
                if (playerObj != null) _player = playerObj.transform;
            }
            Vector3 threatOrigin = _player != null ? _player.position : (transform.position + transform.forward);
            ApplyReaction(aggressiveWhenAttacked ? NpcBrainState.Combat : NpcBrainState.Flee, threatOrigin, fleeDurationSeconds);
        }
    }
}
