using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Data.World
{
    [CreateAssetMenu(menuName = "Cuidacoches/World/Street Zone Config", fileName = "Zone_")]
    public class StreetZoneConfigSO : ScriptableObject
    {
        public string ZoneId = "cuadra_1";
        public LocalizedString DisplayName;
        public string DefaultOwnerId = "Player";
        public float[] BaseTrafficRateByBlock = new float[] { 12f, 10f, 14f };
        public DriverProfileSO[] DriverPool;
        public VehicleArchetypeSO[] VehiclePool;
    }
}
