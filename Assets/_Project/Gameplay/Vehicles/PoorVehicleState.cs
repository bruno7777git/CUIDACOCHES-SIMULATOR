using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Save;

namespace Cuidacoches.Gameplay.Vehicles
{
    public sealed class PoorVehicleState
    {
        public const float SkateboardTripSeconds = 1.2f;

        private float _roughTerrainExposure;

        public PlayerVehicleSO Data { get; }
        public float Fuel01 { get; private set; }
        public bool UsesFuel => Data != null && Data.UsesFuel;
        public bool IsEngineRunning { get; private set; }
        public float CurrentSpeed { get; private set; }
        public float LateralDrift { get; private set; }
        public bool TrippedThisStep { get; private set; }
        public InventoryBag Trunk { get; }

        public PoorVehicleState(PlayerVehicleSO data, float fuel01 = 1f)
        {
            Data = data;
            Fuel01 = UsesFuel ? Mathf.Clamp01(fuel01) : 1f;
            if (data != null && data.StorageSlots > 0)
            {
                Trunk = new InventoryBag(data.StorageSlots);
            }
        }

        public bool TryStartKick(System.Random rng = null)
        {
            if (Data == null) return false;
            if (Data.UsesFuel)
            {
                if (Fuel01 <= 0f)
                {
                    IsEngineRunning = false;
                    return false;
                }
                if (rng != null && rng.NextDouble() < Data.FailStartChance)
                {
                    IsEngineRunning = false;
                    return false;
                }
            }
            IsEngineRunning = true;
            return true;
        }

        public float Step(float deltaTime, float throttle, bool onRoughTerrain = false, System.Random rng = null)
        {
            TrippedThisStep = false;
            LateralDrift = 0f;
            if (Data == null || deltaTime <= 0f || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime))
            {
                CurrentSpeed = 0f;
                return 0f;
            }

            throttle = Mathf.Clamp(throttle, -1f, 1f);
            if (Data.UsesFuel && (!IsEngineRunning || Fuel01 <= 0f))
            {
                CurrentSpeed = 0f;
                return 0f;
            }

            if (Data.VehicleType == PoorVehicleType.Skateboard && onRoughTerrain)
            {
                _roughTerrainExposure += deltaTime * Mathf.Abs(throttle);
                if (_roughTerrainExposure >= SkateboardTripSeconds)
                {
                    _roughTerrainExposure = 0f;
                    TrippedThisStep = true;
                    CurrentSpeed = 0f;
                    IsEngineRunning = false;
                    return 0f;
                }
            }
            else
            {
                _roughTerrainExposure = 0f;
            }

            float speed = Data.MaxSpeed * throttle;
            if (Data.VehicleType == PoorVehicleType.ShoppingCart)
            {
                if (Mathf.Abs(speed) <= 0.0001f || Mathf.Abs(throttle) <= 0.001f)
                {
                    LateralDrift = 0f;
                }
                else
                {
                    LateralDrift = Mathf.Sign(speed) * (Mathf.Abs(speed) * 0.2f + 0.1f);
                }
            }

            if (Data.UsesFuel && Mathf.Abs(throttle) > 0f)
            {
                Fuel01 = Mathf.Clamp01(Fuel01 - Data.FuelBurnPerSecond * deltaTime * Mathf.Abs(throttle));
                if (Fuel01 <= 0f)
                {
                    Fuel01 = 0f;
                    CurrentSpeed = 0f;
                    IsEngineRunning = false;
                    return 0f;
                }
            }

            CurrentSpeed = speed;
            return CurrentSpeed;
        }

        public void LoadFuel(float fuel01)
        {
            Fuel01 = UsesFuel ? Mathf.Clamp01(fuel01) : 1f;
        }

        public void RestoreTrunkItems(IList<SavedItemStack> saved, System.Func<string, ItemSO> resolve)
        {
            if (Trunk == null || saved == null || resolve == null) return;

            var items = new List<ItemSO>();
            var counts = new List<int>();
            var validationBag = new InventoryBag(Trunk.TotalSlots);
            for (int i = 0; i < saved.Count; i++)
            {
                var item = resolve(saved[i].itemId);
                if (item == null || saved[i].count <= 0) continue;
                if (!validationBag.TryAdd(item, saved[i].count)) return;
                items.Add(item);
                counts.Add(saved[i].count);
            }

            Trunk.ClearAll();
            for (int i = 0; i < items.Count; i++)
            {
                Trunk.TryAdd(items[i], counts[i]);
            }
        }

        public bool RefillWithFuelCan(InventoryBag bag, ItemSO fuelCanItem)
        {
            if (!UsesFuel || bag == null || fuelCanItem == null || Fuel01 >= 0.999f) return false;
            var slots = bag.Slots;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Item == fuelCanItem && slots[i].Count > 0)
                {
                    bag.ConsumeAtSlot(i);
                    Fuel01 = 1f;
                    return true;
                }
            }
            return false;
        }
    }
}
