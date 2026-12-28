using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Data.World;

namespace Cuidacoches.Gameplay.Parking
{
    public class StreetZone : MonoBehaviour
    {
        [SerializeField] private StreetZoneConfigSO config;
        [SerializeField] private Transform curbOrigin;
        [SerializeField] private float curbLengthMeters = 36f;
        [SerializeField] private float laneOffsetX = 2.6f;
        [SerializeField] private List<CurbSegmentDef> specialZones = new List<CurbSegmentDef>();

        private CurbSpaceSolver _curbSolver;

        public StreetZoneConfigSO Config => config;
        public string ZoneId => config != null ? config.ZoneId : gameObject.name;
        public string OwnerId { get; private set; } = "Player";
        public float StreetReputation { get; private set; } = 0f;
        public List<string> AssignedWorkerIds { get; } = new List<string>();
        public float CurbLengthMeters => curbLengthMeters;
        public Transform CurbOrigin => curbOrigin != null ? curbOrigin : transform;
        public float LaneOffsetX => laneOffsetX;

        public CurbSpaceSolver CurbSolver
        {
            get
            {
                if (_curbSolver == null)
                {
                    _curbSolver = new CurbSpaceSolver(curbLengthMeters, specialZones);
                }
                return _curbSolver;
            }
        }

        private void Awake()
        {
            if (config != null && !string.IsNullOrEmpty(config.DefaultOwnerId))
            {
                OwnerId = config.DefaultOwnerId;
            }
            _curbSolver = new CurbSpaceSolver(curbLengthMeters, specialZones);
        }

        public void ConfigureForSetup(StreetZoneConfigSO zoneConfig, Transform origin, float lengthMeters, List<CurbSegmentDef> zones)
        {
            config = zoneConfig;
            curbOrigin = origin;
            curbLengthMeters = lengthMeters;
            specialZones = zones ?? new List<CurbSegmentDef>();
            OwnerId = config != null && !string.IsNullOrEmpty(config.DefaultOwnerId) ? config.DefaultOwnerId : "Player";
            _curbSolver = new CurbSpaceSolver(curbLengthMeters, specialZones);
        }

        public void SetOwner(string newOwnerId)
        {
            if (!string.IsNullOrEmpty(newOwnerId))
            {
                OwnerId = newOwnerId;
            }
        }

        public void AddReputation(float delta)
        {
            StreetReputation = Mathf.Clamp(StreetReputation + delta, -100f, 100f);
        }

        public void RestoreReputation(float value)
        {
            StreetReputation = Mathf.Clamp(value, -100f, 100f);
        }

        /// <summary>Devuelve la cuadra a su estado inicial para una partida nueva.</summary>
        public void ResetForNewGame()
        {
            OwnerId = config != null && !string.IsNullOrEmpty(config.DefaultOwnerId) ? config.DefaultOwnerId : "Player";
            StreetReputation = 0f;
            AssignedWorkerIds.Clear();
        }

        public float WorldToCurbMeters(Vector3 worldPos)
        {
            Vector3 local = CurbOrigin.InverseTransformPoint(worldPos);
            return Mathf.Clamp(local.z, 0f, curbLengthMeters);
        }

        public Vector3 CurbMetersToWorld(float curbMeters, float lateralOffset = 0f)
        {
            return CurbOrigin.TransformPoint(new Vector3(lateralOffset, 0f, curbMeters));
        }

        public Vector3 GetCurbForward() => CurbOrigin.forward;
    }
}
