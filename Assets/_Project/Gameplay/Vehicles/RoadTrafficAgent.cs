using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Agente de tránsito IA que navega continuamente por el grafo RoadWaypointNode
    /// siguiendo estrictamente los carriles (mano derecha), con giros suaves sin cortar
    /// esquinas, frenado ante semáforos en rojo, colas ordenadas detrás de otros autos
    /// y respeto al jugador.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RoadTrafficAgent : MonoBehaviour
    {
        [SerializeField] private float acceleration = 5.2f;
        [SerializeField] private float brakeDeceleration = 12.5f;
        [SerializeField] private float turnSpeedDegrees = 210f;
        [SerializeField] private float arriveDistance = 1.8f;
        [SerializeField] private float safeFollowDistance = 8.2f;
        [SerializeField] private float playerYieldDistance = 6.5f;

        private RoadWaypointNode _currentNode;
        private RoadWaypointNode _targetNode;
        private float _currentSpeed;
        private Transform _playerTransform;
        private IReadOnlyList<RoadTrafficAgent> _peerAgents;
        private WindshieldZone _windshieldZone;
        private bool _isStoppedAtTrafficLight;
        private Vector3 _lastTrafficLightStopPos;
        private bool _hasStoppedAtTrafficLightBefore;

        public RoadWaypointNode CurrentNode => _currentNode;
        public RoadWaypointNode TargetNode => _targetNode;
        public float CurrentSpeed => _currentSpeed;
        public bool IsStoppedAtTrafficLight => _isStoppedAtTrafficLight;

        public void Initialize(RoadWaypointNode startNode, float initialSpeed = 4.5f, IReadOnlyList<RoadTrafficAgent> peerAgents = null)
        {
            _currentNode = startNode;
            _targetNode = startNode != null ? startNode.PickNextNode() : null;
            _currentSpeed = Mathf.Max(0f, initialSpeed);
            _peerAgents = peerAgents;
            _isStoppedAtTrafficLight = false;
            _hasStoppedAtTrafficLightBefore = false;

            _windshieldZone = GetComponentInChildren<WindshieldZone>(true);
            if (_windshieldZone != null)
            {
                _windshieldZone.Configure(gameObject.name, isAtTrafficLight: false, tipAmount: 18, dirtRenderer: _windshieldZone.GetComponent<Renderer>());
            }

            if (_currentNode != null)
            {
                Vector3 p = _currentNode.transform.position;
                transform.position = new Vector3(p.x, 0.02f, p.z);
                if (_targetNode != null)
                {
                    Vector3 flatDir = _targetNode.transform.position - p;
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

            float desiredSpeed = _targetNode.SpeedLimit;

            // Reducir velocidad en curvas cerradas para mantenerse dentro del carril
            if (distToTarget > 0.25f)
            {
                Vector3 curFwd = transform.forward;
                curFwd.y = 0f;
                if (curFwd.sqrMagnitude > 0.001f)
                {
                    float angle = Vector3.Angle(curFwd.normalized, toTarget / distToTarget);
                    if (angle > 22f)
                    {
                        float cornerFactor = Mathf.Lerp(1f, 0.48f, Mathf.Clamp01((angle - 22f) / 65f));
                        desiredSpeed *= cornerFactor;
                    }
                }
            }

            // Frenado progresivo ante línea de detención en rojo/amarillo
            bool stoppingForRedLight = _targetNode.IsStopLine && !_targetNode.CanProceed() && distToTarget < 12f;
            if (stoppingForRedLight)
            {
                if (distToTarget < 3.2f) desiredSpeed = 0f;
                else desiredSpeed = Mathf.Min(desiredSpeed, (distToTarget - 2.8f) * 0.85f);
            }

            // Colas ordenadas detrás de otro vehículo en el mismo carril
            bool queuedBehindRedLight = false;
            if (HasBlockingVehicleAhead(out float blockerDist, out bool blockerStoppedAtLight))
            {
                if (blockerDist <= safeFollowDistance * 0.72f) desiredSpeed = 0f;
                else desiredSpeed = Mathf.Min(desiredSpeed, (blockerDist - safeFollowDistance * 0.65f) * 1.1f);
                queuedBehindRedLight = blockerStoppedAtLight && blockerDist <= safeFollowDistance * 0.90f;
            }

            // Ceder paso al jugador si cruza delante
            if (HasPlayerAhead())
            {
                desiredSpeed = 0f;
            }

            float rate = desiredSpeed < _currentSpeed ? brakeDeceleration : acceleration;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, Mathf.Max(0f, desiredSpeed), rate * deltaTime);

            UpdateWindshieldTrafficLightState((stoppingForRedLight || queuedBehindRedLight) && _currentSpeed < 0.35f);

            // Giro suave hacia el nodo objetivo
            if (distToTarget > 0.15f)
            {
                Quaternion desiredRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                float speedTurnFactor = Mathf.Clamp01(_currentSpeed / 3.0f);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    desiredRot,
                    turnSpeedDegrees * Mathf.Max(0.45f, speedTurnFactor) * deltaTime);
            }

            // Avanzar sobre el asfalto (Y fija en 0.02)
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                Vector3 nextPos = transform.position + forward.normalized * (_currentSpeed * deltaTime);
                nextPos.y = 0.02f;
                transform.position = nextPos;
            }

            // Al llegar al nodo objetivo, elegir el siguiente tramo
            if (distToTarget <= arriveDistance)
            {
                if (_targetNode.IsStopLine && !_targetNode.CanProceed())
                {
                    _currentSpeed = 0f;
                    UpdateWindshieldTrafficLightState(true);
                    return;
                }

                _currentNode = _targetNode;
                _targetNode = _currentNode.PickNextNode();
            }
        }

        private void UpdateWindshieldTrafficLightState(bool stoppedAtLight)
        {
            bool wasStopped = _isStoppedAtTrafficLight;
            _isStoppedAtTrafficLight = stoppedAtLight;

            if (_windshieldZone == null)
            {
                _windshieldZone = GetComponentInChildren<WindshieldZone>(true);
            }
            if (_windshieldZone == null) return;

            if (stoppedAtLight && !wasStopped)
            {
                // Si el auto ya fue limpiado en otro semáforo lejano (>= 25m), volver a ensuciarlo para el nuevo cruce
                if (_windshieldZone.IsCleaned && _hasStoppedAtTrafficLightBefore &&
                    (transform.position - _lastTrafficLightStopPos).sqrMagnitude >= 625f)
                {
                    _windshieldZone.Configure(gameObject.name, isAtTrafficLight: true, tipAmount: 18, dirtRenderer: _windshieldZone.GetComponent<Renderer>());
                }
                else
                {
                    _windshieldZone.SetAtTrafficLight(true);
                }
                _lastTrafficLightStopPos = transform.position;
                _hasStoppedAtTrafficLightBefore = true;
            }
            else if (!stoppedAtLight && wasStopped)
            {
                _windshieldZone.SetAtTrafficLight(false);
            }
        }

        private static CarAIController[] _cachedParkCars;
        private static float _lastParkCacheTime = -10f;
        private const float ParkCacheRefreshInterval = 0.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cachedParkCars = null;
            _lastParkCacheTime = -10f;
        }

        public static bool IsManeuveringState(CarState state)
        {
            return state == CarState.Approaching
                || state == CarState.WaitingForSpot
                || state == CarState.Aligning
                || state == CarState.AutoParking
                || state == CarState.GuidedReversing
                || state == CarState.ValetActive
                || state == CarState.OfferingPayment
                || state == CarState.Leaving;
        }

        private static CarAIController[] GetCachedParkingCars()
        {
            float now = Time.time;
            if (_cachedParkCars == null || now < _lastParkCacheTime || now - _lastParkCacheTime >= ParkCacheRefreshInterval)
            {
                _lastParkCacheTime = now;
                _cachedParkCars = FindObjectsByType<CarAIController>();
            }
            return _cachedParkCars;
        }

        private bool HasBlockingVehicleAhead(out float nearestDist, out bool nearestStoppedAtLight)
        {
            nearestDist = float.MaxValue;
            nearestStoppedAtLight = false;
            Vector3 myPos = transform.position;
            Vector3 myFwd = transform.forward;
            myFwd.y = 0f;
            if (myFwd.sqrMagnitude < 0.001f) return false;
            myFwd.Normalize();
            Vector3 myRight = Vector3.Cross(Vector3.up, myFwd);

            if (_peerAgents != null && _peerAgents.Count > 0)
            {
                for (int i = 0; i < _peerAgents.Count; i++)
                {
                    var other = _peerAgents[i];
                    if (other == null || other == this) continue;
                    float prevDist = nearestDist;
                    EvaluateBlockerCandidate(other.transform.position, myPos, myFwd, myRight, ref nearestDist);
                    if (nearestDist < prevDist)
                    {
                        nearestStoppedAtLight = other.IsStoppedAtTrafficLight;
                    }
                }
            }

            var parkCars = GetCachedParkingCars();
            if (parkCars != null)
            {
                for (int i = 0; i < parkCars.Length; i++)
                {
                    var car = parkCars[i];
                    if (car == null || !IsManeuveringState(car.State)) continue;
                    float prevDist = nearestDist;
                    EvaluateBlockerCandidate(car.transform.position, myPos, myFwd, myRight, ref nearestDist);
                    if (nearestDist < prevDist)
                    {
                        nearestStoppedAtLight = false;
                    }
                }
            }

            return nearestDist < float.MaxValue;
        }

        private void EvaluateBlockerCandidate(Vector3 otherPos, Vector3 myPos, Vector3 myFwd, Vector3 myRight, ref float nearestDist)
        {
            Vector3 delta = otherPos - myPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist > safeFollowDistance || dist < 0.01f) return;

            float forwardDot = Vector3.Dot(myFwd, delta / dist);
            if (forwardDot < 0.72f) return;

            float lateral = Mathf.Abs(Vector3.Dot(myRight, delta));
            if (lateral > 2.1f) return;

            if (dist < nearestDist) nearestDist = dist;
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
