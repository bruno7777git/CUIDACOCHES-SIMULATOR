using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Nodo del mapa de navegación vial (Hito 22). Define un punto de carril,
    /// sus conexiones salientes (recto, giro, rotonda), velocidad recomendada
    /// y semáforo opcional en línea de detención.
    /// </summary>
    public class RoadWaypointNode : MonoBehaviour
    {
        [SerializeField] private string nodeId;
        [SerializeField] private List<RoadWaypointNode> nextNodes = new List<RoadWaypointNode>();
        [SerializeField] private float speedLimit = 9.0f;
        [SerializeField] private bool isStopLine;
        [SerializeField] private bool isRoundabout;
        [SerializeField] private TrafficLightIntersection trafficLight;

        public string NodeId => string.IsNullOrEmpty(nodeId) ? gameObject.name : nodeId;
        public IReadOnlyList<RoadWaypointNode> NextNodes => nextNodes;
        public float SpeedLimit => speedLimit;
        public bool IsStopLine => isStopLine;
        public bool IsRoundabout => isRoundabout;
        public TrafficLightIntersection TrafficLight => trafficLight;

        public void Configure(string id, float maxSpeed = 9.0f, bool stopLine = false, bool roundabout = false, TrafficLightIntersection light = null)
        {
            nodeId = id;
            speedLimit = Mathf.Max(2f, maxSpeed);
            isStopLine = stopLine;
            isRoundabout = roundabout;
            trafficLight = light;
        }

        public void ClearNextNodes()
        {
            nextNodes.Clear();
        }

        public void AddNextNode(RoadWaypointNode next)
        {
            if (next == null || next == this || nextNodes.Contains(next)) return;
            nextNodes.Add(next);
        }

        public bool CanProceed()
        {
            if (!isStopLine || trafficLight == null) return true;
            return trafficLight.CurrentPhase == TrafficLightPhase.Green;
        }

        public RoadWaypointNode PickNextNode()
        {
            int validCount = 0;
            for (int i = 0; i < nextNodes.Count; i++)
            {
                if (nextNodes[i] != null) validCount++;
            }
            if (validCount == 0) return null;

            int pick = Random.Range(0, validCount);
            int seen = 0;
            for (int i = 0; i < nextNodes.Count; i++)
            {
                if (nextNodes[i] == null) continue;
                if (seen == pick) return nextNodes[i];
                seen++;
            }
            return null;
        }

        private void OnDrawGizmos()
        {
            Color nodeColor = isStopLine
                ? (Application.isPlaying && !CanProceed() ? new Color(1f, 0.25f, 0.2f) : new Color(0.2f, 1f, 0.35f))
                : (isRoundabout ? new Color(1f, 0.82f, 0.2f) : new Color(0.2f, 0.85f, 1f));

            Gizmos.color = nodeColor;
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.4f, isStopLine ? 0.65f : 0.45f);

            for (int i = 0; i < nextNodes.Count; i++)
            {
                var next = nextNodes[i];
                if (next == null) continue;
                Vector3 a = transform.position + Vector3.up * 0.4f;
                Vector3 b = next.transform.position + Vector3.up * 0.4f;
                Gizmos.color = isRoundabout ? new Color(1f, 0.85f, 0.25f, 0.85f) : new Color(0.3f, 0.9f, 1f, 0.8f);
                Gizmos.DrawLine(a, b);

                // Pequeña flecha direccional en el punto medio
                Vector3 dir = (b - a).normalized;
                Vector3 mid = Vector3.Lerp(a, b, 0.6f);
                Vector3 right = Vector3.Cross(Vector3.up, dir) * 0.6f;
                Gizmos.DrawLine(mid, mid - dir * 1.1f + right);
                Gizmos.DrawLine(mid, mid - dir * 1.1f - right);
            }
        }
    }
}
