using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Manages the parked car's owner NPC: spawns and walks away to the sidewalk on park,
    /// returns when the stay ends (with an anti-stuck timeout), can be attacked (never mugged),
    /// and clears the parking spot autonomously if knocked out.
    /// </summary>
    public class CarDriverNpcController : MonoBehaviour
    {
        private enum OwnerPhase
        {
            None,
            WalkingAway,
            Away,
            Returning,
            Boarded,
            KnockedOutPendingClear,
            Cleared
        }

        [SerializeField] private float ownerMaxHealth = 50f;
        [SerializeField] private float walkAwayDistanceMin = 10f;
        [SerializeField] private float walkAwayDistanceMax = 16f;
        [SerializeField] private float walkAwayTimeoutSeconds = 9f;
        [SerializeField] private float returnAntiStuckTimeoutSeconds = 12f;
        [SerializeField] private float koClearDelaySeconds = 18f;
        [SerializeField] private float reachDistance = 0.85f;

        private CarAIController _car;
        private StreetZone _zone;
        private GameObject _ownerGo;
        private NpcBrain _ownerBrain;
        private Damageable _ownerDamageable;
        private Vector3 _doorWorldPos;
        private Vector3 _sidewalkTargetPos;
        private OwnerPhase _phase = OwnerPhase.None;
        private float _walkAwayElapsed;
        private float _returnElapsed;
        private float _koClearTimerRemaining;

        public GameObject OwnerNpcObject => _ownerGo;
        public bool IsAway => _phase == OwnerPhase.Away;
        public bool IsReturning => _phase == OwnerPhase.Returning;
        public bool IsOwnerKnockedOut { get; private set; }
        public float KoClearTimerRemaining => _koClearTimerRemaining;

        public void SpawnAndWalkAway(CarAIController car, StreetZone zone)
        {
            CleanupOwnerNpc();
            if (car == null || zone == null) return;

            _car = car;
            _zone = zone;
            IsOwnerKnockedOut = false;
            _walkAwayElapsed = 0f;
            _returnElapsed = 0f;
            _koClearTimerRemaining = 0f;

            float halfWidth = VehicleHitboxUtility.GetVehicleWidth(car) * 0.5f;
            Vector3 curbDir = zone.GetCurbForward();
            curbDir.y = 0f;
            if (curbDir.sqrMagnitude < 0.001f) curbDir = Vector3.forward;
            curbDir.Normalize();

            float sidewalkSign = zone.LaneOffsetX >= 0f ? -1f : 1f;
            float curbMeters = zone.WorldToCurbMeters(car.transform.position);
            _doorWorldPos = zone.CurbMetersToWorld(curbMeters, sidewalkSign * (halfWidth + 0.65f));

            float dist = Mathf.Lerp(walkAwayDistanceMin, walkAwayDistanceMax, Mathf.Repeat(Mathf.Abs(curbMeters * 0.37f), 1f));
            float targetMeters = Mathf.Clamp(curbMeters + dist, 1f, Mathf.Max(2f, zone.CurbLengthMeters - 1f));
            if (Mathf.Abs(targetMeters - curbMeters) < walkAwayDistanceMin * 0.5f)
            {
                targetMeters = Mathf.Clamp(curbMeters - dist, 1f, Mathf.Max(2f, zone.CurbLengthMeters - 1f));
            }
            _sidewalkTargetPos = zone.CurbMetersToWorld(targetMeters, sidewalkSign * 2.6f);

            _ownerGo = CreateOwnerNpcObject(car, _doorWorldPos);
            _ownerBrain = _ownerGo.GetComponent<NpcBrain>();
            _ownerDamageable = _ownerGo.GetComponent<Damageable>();
            if (_ownerDamageable != null)
            {
                _ownerDamageable.OnDamaged += HandleOwnerDamaged;
                _ownerDamageable.OnKnockedOut += HandleOwnerKnockedOut;
            }

            _phase = OwnerPhase.WalkingAway;
        }

        public void BeginReturnToCar()
        {
            if (_car == null) return;
            if (_phase == OwnerPhase.KnockedOutPendingClear || _phase == OwnerPhase.Cleared)
            {
                return;
            }

            if (_ownerGo == null)
            {
                _car.NotifyOwnerBoarded();
                return;
            }

            _ownerGo.transform.position = _sidewalkTargetPos;
            _ownerGo.SetActive(true);
            _returnElapsed = 0f;
            _phase = OwnerPhase.Returning;
        }

        public void HideBoardedOwner()
        {
            _phase = OwnerPhase.Boarded;
            if (_ownerGo != null)
            {
                _ownerGo.SetActive(false);
            }
        }

        public void TickOwner(float deltaTime)
        {
            if (deltaTime <= 0f || _car == null) return;

            switch (_phase)
            {
                case OwnerPhase.WalkingAway:
                {
                    if (_ownerGo == null || _ownerBrain == null)
                    {
                        _phase = OwnerPhase.Away;
                        return;
                    }
                    _walkAwayElapsed += deltaTime;
                    _ownerBrain.MoveTowards(_sidewalkTargetPos, 1f, deltaTime);
                    if (FlatDistance(_ownerGo.transform.position, _sidewalkTargetPos) <= reachDistance
                        || _walkAwayElapsed >= walkAwayTimeoutSeconds)
                    {
                        _ownerGo.SetActive(false);
                        _phase = OwnerPhase.Away;
                    }
                    break;
                }
                case OwnerPhase.Returning:
                {
                    if (_ownerGo == null || _ownerBrain == null)
                    {
                        HideBoardedOwner();
                        _car.NotifyOwnerBoarded();
                        return;
                    }
                    _returnElapsed += deltaTime;
                    _ownerBrain.MoveTowards(_doorWorldPos, 1f, deltaTime);
                    if (FlatDistance(_ownerGo.transform.position, _doorWorldPos) <= reachDistance
                        || _returnElapsed >= returnAntiStuckTimeoutSeconds)
                    {
                        HideBoardedOwner();
                        _car.NotifyOwnerBoarded();
                    }
                    break;
                }
                case OwnerPhase.KnockedOutPendingClear:
                {
                    if (_car.SuppressAutoDespawn || _car.State == CarState.GuidedExiting)
                    {
                        break;
                    }
                    _koClearTimerRemaining = Mathf.Max(0f, _koClearTimerRemaining - deltaTime);
                    if (_koClearTimerRemaining <= 0f)
                    {
                        _phase = OwnerPhase.Cleared;
                        _car.BeginAutonomousClearAfterOwnerKo();
                    }
                    break;
                }
            }
        }

        public void CleanupOwnerNpc()
        {
            if (_ownerDamageable != null)
            {
                _ownerDamageable.OnDamaged -= HandleOwnerDamaged;
                _ownerDamageable.OnKnockedOut -= HandleOwnerKnockedOut;
                _ownerDamageable = null;
            }
            _ownerBrain = null;
            if (_ownerGo != null)
            {
                if (Application.isPlaying) Destroy(_ownerGo);
                else DestroyImmediate(_ownerGo);
                _ownerGo = null;
            }
            _phase = OwnerPhase.None;
            IsOwnerKnockedOut = false;
            _koClearTimerRemaining = 0f;
        }

        private void OnDestroy()
        {
            CleanupOwnerNpc();
        }

        private GameObject CreateOwnerNpcObject(CarAIController car, Vector3 spawnPos)
        {
            var go = new GameObject($"CarOwner_{car.CarId}");
            go.transform.position = spawnPos;
            go.transform.rotation = car.transform.rotation;

            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.height = 1.75f;
            capsule.radius = 0.32f;
            capsule.center = new Vector3(0f, 0.875f, 0f);

            go.AddComponent<NpcBrain>();
            var dmg = go.AddComponent<Damageable>();
            dmg.Configure($"owner_{car.CarId}", NpcRole.Pedestrian, ownerMaxHealth);

            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "BodyVisual";
            visual.transform.SetParent(go.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            visual.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            var visualCol = visual.GetComponent<Collider>();
            if (visualCol != null)
            {
                if (Application.isPlaying) Destroy(visualCol);
                else DestroyImmediate(visualCol);
            }

            return go;
        }

        private void HandleOwnerDamaged(float amount, string attackerId)
        {
            _car?.MarkOwnerAttacked();
        }

        private void HandleOwnerKnockedOut(string attackerId)
        {
            _car?.MarkOwnerAttacked();
            IsOwnerKnockedOut = true;
            _koClearTimerRemaining = koClearDelaySeconds;
            _phase = OwnerPhase.KnockedOutPendingClear;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
