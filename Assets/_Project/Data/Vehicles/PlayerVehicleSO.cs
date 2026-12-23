using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Vehicles
{
    [CreateAssetMenu(menuName = "Cuidacoches/Vehicles/Player Vehicle", fileName = "PoorVehicle_")]
    public class PlayerVehicleSO : ScriptableObject
    {
        public string Id;
        public LocalizedString DisplayName;
        public PoorVehicleType VehicleType = PoorVehicleType.ShoppingCart;
        [Min(0)] public int Price = 0;
        [Min(0.5f)] public float MaxSpeed = 3f;
        [Min(0)] public int StorageSlots = 0;
        [Min(0f)] public float NoiseRadius = 2f;
        [Range(0f, 1f)] public float FailStartChance = 0f;
        public bool UsesFuel = false;
        [Min(0f)] public float FuelBurnPerSecond = 0f;
    }
}
