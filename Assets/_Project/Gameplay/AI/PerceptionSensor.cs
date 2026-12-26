using UnityEngine;
using Cuidacoches.Core.Events;

namespace Cuidacoches.Gameplay.AI
{
    public interface IPerceptionWitness
    {
        string WitnessId { get; }
        Vector3 Position { get; }
        bool CanPerceiveEvent(Vector3 eventPosition, float visibilityRadius);
        bool CanSeeEvent(Vector3 eventPosition, float visibilityRadius);
        void OnCrimeWitnessed(CrimeCommittedEvent crimeEvent);
    }

    public class PerceptionSensor : MonoBehaviour, IPerceptionWitness
    {
        [SerializeField] private float visionRange = 14f;
        [SerializeField] private float visionAngle = 110f;
        [SerializeField] private float hearingRadius = 7.5f;
        [SerializeField] private float eyeHeight = 1.55f;
        [SerializeField] private LayerMask occlusionMask = ~0;

        public float VisibilityMultiplier { get; set; } = 1f;
        public float VisionRange => visionRange;
        public float VisionAngle => visionAngle;
        public float HearingRadius => hearingRadius;

        public string WitnessId => gameObject.name;
        public Vector3 Position => transform.position;

        public System.Action<CrimeCommittedEvent> OnCrimeDetected;

        public void Configure(float range, float angle, float hearing)
        {
            visionRange = Mathf.Max(1f, range);
            visionAngle = Mathf.Clamp(angle, 10f, 360f);
            hearingRadius = Mathf.Max(0f, hearing);
        }

        public bool CanSeePoint(Vector3 targetPosition, float eventVisibilityRadius)
        {
            Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
            float baseRange = eventVisibilityRadius > 0f ? Mathf.Min(visionRange, eventVisibilityRadius) : visionRange;
            float maxRange = baseRange * Mathf.Max(0f, VisibilityMultiplier);
            if (!PerceptionMath.IsInVisionCone(eyePos, transform.forward, targetPosition, maxRange, visionAngle, 1f))
            {
                return false;
            }

            Vector3 targetEye = targetPosition + Vector3.up * 0.9f;
            if (Physics.Linecast(eyePos, targetEye, out RaycastHit hit, occlusionMask, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != transform && !hit.transform.IsChildOf(transform))
                {
                    float distToTarget = Vector3.Distance(eyePos, targetEye);
                    if (hit.distance + 0.4f < distToTarget)
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        public bool CanHearPoint(Vector3 targetPosition, float eventRadius)
        {
            float effectiveHearing = Mathf.Max(hearingRadius, eventRadius * 0.5f);
            return PerceptionMath.IsWithinHearingRadius(transform.position, targetPosition, effectiveHearing);
        }

        public bool CanPerceiveEvent(Vector3 eventPosition, float visibilityRadius)
        {
            return CanSeePoint(eventPosition, visibilityRadius) || CanHearPoint(eventPosition, visibilityRadius);
        }

        public bool CanSeeEvent(Vector3 eventPosition, float visibilityRadius)
        {
            return CanSeePoint(eventPosition, visibilityRadius);
        }

        public void OnCrimeWitnessed(CrimeCommittedEvent crimeEvent)
        {
            OnCrimeDetected?.Invoke(crimeEvent);
        }

        private void OnDestroy()
        {
            OnCrimeDetected = null;
        }
    }
}
