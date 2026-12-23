using UnityEngine;

namespace Cuidacoches.Gameplay.AI
{
    public static class PerceptionMath
    {
        public static bool IsInVisionCone(
            Vector3 origin,
            Vector3 forward,
            Vector3 target,
            float baseRange,
            float angleDeg,
            float visibilityMultiplier = 1f)
        {
            float effectiveRange = Mathf.Max(0f, baseRange * Mathf.Max(0f, visibilityMultiplier));
            if (effectiveRange <= 0f) return false;

            Vector3 toTarget = target - origin;
            toTarget.y = 0f;
            float distSq = toTarget.sqrMagnitude;
            if (distSq > effectiveRange * effectiveRange) return false;
            if (distSq <= 0.0001f) return true;

            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
            if (flatForward.sqrMagnitude <= 0.0001f) return false;

            float halfAngle = Mathf.Clamp(angleDeg, 0f, 360f) * 0.5f;
            float angle = Vector3.Angle(flatForward.normalized, toTarget.normalized);
            return angle <= halfAngle;
        }

        public static bool IsWithinHearingRadius(Vector3 origin, Vector3 target, float hearingRadius)
        {
            float r = Mathf.Max(0f, hearingRadius);
            if (r <= 0f) return false;
            Vector3 delta = target - origin;
            return delta.sqrMagnitude <= r * r;
        }
    }
}
