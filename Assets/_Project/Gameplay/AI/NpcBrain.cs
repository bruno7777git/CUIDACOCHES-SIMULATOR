using UnityEngine;
using UnityEngine.AI;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.AI;

namespace Cuidacoches.Gameplay.AI
{
    public class NpcBrain : MonoBehaviour
    {
        [SerializeField] private NpcArchetypeSO archetype;
        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float waypointReachDistance = 0.6f;

        private int _patrolIndex;
        private NavMeshAgent _navAgent;
        private bool _navAgentChecked;

        public NpcArchetypeSO Archetype => archetype;
        public NpcBrainState CurrentState { get; private set; } = NpcBrainState.Idle;
        public string NpcId => archetype != null && !string.IsNullOrEmpty(archetype.Id) ? archetype.Id : gameObject.name;
        public NpcRole Role => archetype != null ? archetype.Role : NpcRole.Pedestrian;
        public float MoveSpeed => archetype != null ? archetype.MoveSpeed : 3.2f;
        public bool HasPatrolPoints => patrolPoints != null && patrolPoints.Length > 0;
        public Transform[] PatrolPoints => patrolPoints;
        public bool IsUsingNavMesh
        {
            get
            {
                EnsureNavAgent();
                return _navAgent != null && _navAgent.enabled && _navAgent.isOnNavMesh;
            }
        }

        public void SetArchetype(NpcArchetypeSO arch) => archetype = arch;
        public void SetPatrolPoints(Transform[] points) => patrolPoints = points;
        public void SetState(NpcBrainState state)
        {
            CurrentState = state;
            if (state == NpcBrainState.KnockedOut)
            {
                StopMovement();
            }
        }

        public void StopMovement()
        {
            EnsureNavAgent();
            if (_navAgent != null && _navAgent.enabled && _navAgent.isOnNavMesh)
            {
                _navAgent.isStopped = true;
            }
        }

        private void EnsureNavAgent()
        {
            if (!_navAgentChecked)
            {
                _navAgentChecked = true;
                _navAgent = GetComponent<NavMeshAgent>();
            }
        }

        public void MoveTowards(Vector3 target, float speedMultiplier, float deltaTime)
        {
            Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
            Vector3 delta = flatTarget - transform.position;
            if (delta.sqrMagnitude < 0.0001f || deltaTime <= 0f) return;

            EnsureNavAgent();
            if (_navAgent != null && _navAgent.enabled && _navAgent.isOnNavMesh)
            {
                _navAgent.isStopped = false;
                _navAgent.speed = MoveSpeed * speedMultiplier;
                _navAgent.SetDestination(flatTarget);
                return;
            }

            Vector3 dir = delta.normalized;
            transform.position += dir * (MoveSpeed * speedMultiplier * deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(deltaTime * 8f));
        }

        public void MoveTowards(Vector3 target, float speedMultiplier = 1f)
        {
            MoveTowards(target, speedMultiplier, Time.deltaTime);
        }

        public void TickPatrol(float deltaTime)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            Transform target = patrolPoints[_patrolIndex % patrolPoints.Length];
            if (target == null) return;

            MoveTowards(target.position, 0.75f, deltaTime);
            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= waypointReachDistance)
            {
                _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
            }
        }

        public void TickPatrol() => TickPatrol(Time.deltaTime);
    }
}
