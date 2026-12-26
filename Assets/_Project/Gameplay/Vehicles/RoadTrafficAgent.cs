using System.Collections.Generic;
using UnityEngine;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Agente de tránsito IA que navega continuamente por el grafo RoadWaypointNode
    /// con giros suaves, frenado ante semáforos en rojo, colas ordenadas detrás de
    /// otros autos y respeto al jugador.
    /// </summary>
    public class RoadTrafficAgent : MonoBehaviour
    {
        [SerializeField] private float acceleration = 4.8f;
        [SerializeField] private float brakeDeceleration = 11.0f;
        [SerializeField] private float turnSpeedDegrees = 125f;
        [SerializeField] private float arriveDistance = 2.2f;
        [SerializeField] private float safeFollowDistance = 7.8f;
        [SerializeField] private float playerYieldDistance = 6.5f;

        private RoadWaypointNode _currentNode;
        private RoadWaypointNode _targetNode;
        private float _currentSpeed;
        private Transform _playerTransform;
        private IReadOnlyList<RoadTrafficAgent> _peerAgents;

        public RoadWaypointNode CurrentNode => _currentNode;
        public RoadWaypointNode TargetNode => _targetNode;
        public float CurrentSpeed => _currentSpeed;

        public void Initialize(RoadWaypointNode startNode, float initialSpeed = 4.5f, IReadOnlyList<RoadTrafficAgent> peerAgents = null)
        {
            _currentNode = startNode;
            _targetNode = startNode != null ? startNode.PickNextNode() : null;
            _currentSpeed = Mathf.Max(0f, initialSpeed);
            _peerAgents = peerAgents;

            if (_currentNode != null)
            {
                transform.position = _currentNode.transform.position;
                if (_targetNode != null)
                {
                    Vector3 flatDir = _targetNode.transform.position - _currentNode.transform.position;
                    flatDir.y = 0f;
                    if (flatDir.sqrMagnitude > 0.01f)
                    {
                        transform.rotation = Quaternion.LookRotation(flatDir.normalized, Vector3.up);
                    }
                }
            }
        }

        private void Update()
        {
            TickMovement(Time.deltaTime);
        }

        public void TickMovement(float deltaTime)
        {
            if (_targetNode == null || deltaTime <= 0f) return;

            Vector3 toTarget = _targetNode.transform.position - transform.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;

            // Determinar velocidad deseada según semáforo, auto adelante y jugador
            float desiredSpeed = _targetNode.SpeedLimit;

            if (_targetNode.IsStopLine && !_targetNode.CanProceed() && distToTarget < 11f)
            {
                if (distToTarget < 3.5f) desiredSpeed = 0f;
                else desiredSpeed = Mathf.Min(desiredSpeed, (distToTarget - 3.0f) * 0.9f);
            }

            if (HasBlockingVehicleAhead(out float blockerDist))
            {
                if (blockerDist <= safeFollowDistance * 0.72f) desiredSpeed = 0f;
                else desiredSpeed = Mathf.Min(desiredSpeed, (blockerDist - safeFollowDistance * 0.65f) * 1.1f);
            }

            if (HasPlayerAhead())
            {
                desiredSpeed = 0f;
            }

            // Acelerar o frenar suavemente
            float rate = desiredSpeed < _currentSpeed ? brakeDeceleration : acceleration;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, Mathf.Max(0f, desiredSpeed), rate * deltaTime);

            // Giro suave hacia el nodo objetivo
            if (distToTarget > 0.15f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                float speedTurnFactor = Mathf.Clamp01(_currentSpeed / 3.5f);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    desiredRot,
                    turnSpeedDegrees * Mathf.Max(0.35f, speedTurnFactor) * deltaTime);
            }

            // Avanzar en la dirección actual (curvas reales, nunca teletransporte)
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                transform.position += forward.normalized * (_currentSpeed * deltaTime);
            }

            // Al llegar al nodo objetivo, pasar al siguiente
            if (distToTarget <= arriveDistance)
            {
                if (_targetNode.IsStopLine && !_targetNode.CanProceed())
                {
                    _currentSpeed = 0f;
                    return;
                }

                _currentNode = _targetNode;
                _targetNode = _currentNode.PickNextNode();
            }
        }

        private bool HasBlockingVehicleAhead(out float nearestDist)
        {
            nearestDist = float.MaxValue;
            if (_peerAgents == null || _peerAgents.Count == 0) return false;
            Vector3 myPos = transform.position;
            Vector3 myFwd = transform.forward;
            myFwd.y = 0f;
            if (myFwd.sqrMagnitude < 0.001f) return false;
            myFwd.Normalize();

            for (int i = 0; i < _peerAgents.Count; i++)
            {
                var other = _peerAgents[i];
                if (other == null || other == this) continue;

                Vector3 delta = other.transform.position - myPos;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > safeFollowDistance || dist < 0.01f) continue;

                Vector3 dirToOther = delta / dist;
                float forwardDot = Vector3.Dot(myFwd, dirToOther);
                if (forwardDot < 0.72f) continue; // Solo autos en nuestro cono frontal

                float lateral = Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up, myFwd), delta));
                if (lateral > 2.3f) continue; // Ignorar autos del carril contrario

                if (dist < nearestDist) nearestDist = dist;
            }

            return nearestDist < float.MaxValue;
        }

        private bool HasPlayerAhead()
        {
            if (_playerTransform == null)
            {
                var playerGo = GameObject.FindWithTag("Player");
                if (playerGo != null) _playerTransform = playerGo.transform;
            }
            if (_playerTransform == null) return false;

            Vector3 delta = _playerTransform.position - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > playerYieldDistance || dist < 0.01f) return false;

            Vector3 myFwd = transform.forward;
            myFwd.y = 0f;
            if (myFwd.sqrMagnitude < 0.001f) return false;
            myFwd.Normalize();

            float dot = Vector3.Dot(myFwd, delta / dist);
            float lateral = Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up, myFwd), delta));
            return dot > 0.75f && lateral < 2.2f;
        }
    }
}
