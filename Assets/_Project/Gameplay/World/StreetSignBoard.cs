using UnityEngine;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>
    /// Keeps TextMesh street signs readable from the street. Unity's TextMesh renders facing -Z,
    /// so a sign is correctly oriented when its -forward vector points at the viewer/street.
    /// </summary>
    public class StreetSignBoard : MonoBehaviour
    {
        [SerializeField] private TextMesh label;

        public TextMesh Label => label;

        /// <summary>True when the readable face (-forward) points towards the viewer position.</summary>
        public static bool IsFacingTarget(Transform signTransform, Vector3 viewerWorldPos)
        {
            if (signTransform == null) return false;
            Vector3 dirToViewer = viewerWorldPos - signTransform.position;
            if (dirToViewer.sqrMagnitude < 0.0001f) return false;
            return Vector3.Dot(-signTransform.forward, dirToViewer.normalized) > 0f;
        }

        /// <summary>Rotates the sign around Y so its readable face (-forward) points at the street reference point.</summary>
        public void AlignFacingStreet(Vector3 streetReferencePoint)
        {
            Vector3 dir = streetReferencePoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
        }
    }
}
