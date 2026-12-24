using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Data.World
{
    [CreateAssetMenu(menuName = "Cuidacoches/World/Street Zone Config", fileName = "Zone_")]
    public class StreetZoneConfigSO : ScriptableObject
    {
        public string ZoneId = "cuadra_1";
        public LocalizedString DisplayName;
        public string NeighborhoodId = "urbano";
        public string DefaultOwnerId = "Player";
        public ZoneAcquisitionMode AcquisitionMode = ZoneAcquisitionMode.ViolentLeader;
        [Min(0)] public int PurchasePrice = 600;
        [Min(1f)] public float LeaderHealth = 90f;
        [Min(0f)] public float LeaderDamage = 12f;
        public float[] BaseTrafficRateByBlock = new float[] { 12f, 10f, 14f };
        public DriverProfileSO[] DriverPool;
        public VehicleArchetypeSO[] VehiclePool;
    }
}
