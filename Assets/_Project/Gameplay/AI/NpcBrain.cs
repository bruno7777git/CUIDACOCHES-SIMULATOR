using UnityEngine;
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

        public NpcArchetypeSO Archetype => archetype;
        public NpcBrainState CurrentState { get; private set; } = NpcBrainState.Idle;
        public string NpcId => archetype != null && !string.IsNullOrEmpty(archetype.Id) ? archetype.Id : gameObject.name;
        public NpcRole Role => archetype != null ? archetype.Role : NpcRole.Pedestrian;
        public float MoveSpeed => archetype != null ? archetype.MoveSpeed : 3.2f;

        public void SetArchetype(NpcArchetypeSO arch) => archetype = arch;
        public void SetPatrolPoints(Transform[] points) => patrolPoints = points;
        public void SetState(NpcBrainState state) => CurrentState = state;

        public void MoveTowards(Vector3 target, float speedMultiplier = 1f)
        {
            Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
            Vector3 delta = flatTarget - transform.position;
            if (delta.sqrMagnitude < 0.01f) return;

            Vector3 dir = delta.normalized;
            transform.position += dir * (MoveSpeed * speedMultiplier * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 8f);
        }

        public void TickPatrol()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            Transform target = patrolPoints[_patrolIndex % patrolPoints.Length];
            if (target == null) return;

            MoveTowards(target.position, 0.75f);
            Vector3 delta = target.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= waypointReachDistance)
            {
                _patrolIndex = (_patrolIndex + 1) % patrolPoints.Length;
            }
        }
    }
}
