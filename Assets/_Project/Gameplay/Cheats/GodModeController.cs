using System;
using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Cheats
{
    public class GodModeController : MonoBehaviour
    {
        [SerializeField] private GameBootstrap gameBootstrap;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private ProgressionRuntime progressionRuntime;
        [SerializeField] private TimeOfDaySystem timeOfDaySystem;
        [SerializeField] private WeatherSystem weatherSystem;
        [SerializeField] private CityEventSystem cityEventSystem;
        [SerializeField] private ItemSO[] itemCatalog;

        private readonly GodModeState _state = new GodModeState();
        private readonly List<PoliceAI> _disabledPolice = new List<PoliceAI>();
        private WalletSystem _wallet;
        private PlayerKoHandler _koHandler;
        private float _publishTimer;

        public bool IsEnabled => _state.IsEnabled;
        public event Action<bool> OnGodModeChanged;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Start()
        {
            ResolveReferences();
        }

        private void ResolveReferences()
        {
            if (gameBootstrap == null) gameBootstrap = FindFirstObjectByType<GameBootstrap>();
            if (_wallet == null && gameBootstrap != null) _wallet = gameBootstrap.Wallet;
            if (survivalRuntime == null) survivalRuntime = FindFirstObjectByType<SurvivalRuntime>();
            if (progressionRuntime == null) progressionRuntime = FindFirstObjectByType<ProgressionRuntime>();
            if (timeOfDaySystem == null) timeOfDaySystem = FindFirstObjectByType<TimeOfDaySystem>();
            if (weatherSystem == null) weatherSystem = FindFirstObjectByType<WeatherSystem>();
            if (cityEventSystem == null) cityEventSystem = FindFirstObjectByType<CityEventSystem>();
            if (_koHandler == null) _koHandler = FindFirstObjectByType<PlayerKoHandler>();
        }

        public void Configure(
            WalletSystem wallet,
            SurvivalRuntime survival,
            ProgressionRuntime progression,
            TimeOfDaySystem time,
            WeatherSystem weather,
            CityEventSystem events,
            ItemSO[] items)
        {
            _wallet = wallet;
            survivalRuntime = survival;
            progressionRuntime = progression;
            timeOfDaySystem = time;
            weatherSystem = weather;
            cityEventSystem = events;
            if (items != null) itemCatalog = items;
            if (survival != null) _koHandler = survival.GetComponent<PlayerKoHandler>();
        }

        private void Update()
        {
            if (!IsEnabled) return;
            ApplyPassiveTick();
        }

        public void ToggleGodMode()
        {
            SetGodMode(!IsEnabled);
        }

        public void SetGodMode(bool enabled)
        {
            if (_state.IsEnabled == enabled) return;
            _state.SetEnabled(enabled);
            if (enabled) ApplyGodModeOn();
            else ApplyGodModeOff();
            OnGodModeChanged?.Invoke(enabled);
        }

        private void ApplyGodModeOn()
        {
            ResolveReferences();
            GiveMaxMoney();
            FillInventory();
            UnlockAllSkillsAndMilestones();
            if (_koHandler != null) _koHandler.SetInvulnerable(true);
            DisableAllPolice();
            ApplyPassiveTick();
        }

        private void ApplyGodModeOff()
        {
            for (int i = 0; i < _disabledPolice.Count; i++)
            {
                if (_disabledPolice[i] != null) _disabledPolice[i].enabled = true;
            }
            _disabledPolice.Clear();
            if (_koHandler != null) _koHandler.SetInvulnerable(false);
        }

        /// <summary>Applies the continuous passive cheats while god mode is enabled.</summary>
        public void ApplyPassiveTick()
        {
            if (!IsEnabled) return;
            GiveMaxMoney();

            if (survivalRuntime != null)
            {
                if (survivalRuntime.Survival != null)
                {
                    var s = survivalRuntime.Survival;
                    s.Health = s.MaxHealth;
                    s.Stamina = 100f;
                    s.Energy = 100f;
                    s.Hunger = 100f;
                    s.Thirst = 100f;
                    s.Bladder = 0f;
                    s.Bowel = 0f;
                }
                if (survivalRuntime.Addiction != null)
                {
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Nicotine, survivalRuntime.Addiction.GetLevel(AddictionAxis.Nicotine), 0f);
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Alcohol, survivalRuntime.Addiction.GetLevel(AddictionAxis.Alcohol), 0f);
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Substances, survivalRuntime.Addiction.GetLevel(AddictionAxis.Substances), 0f);
                }
                if (survivalRuntime.Effects != null) survivalRuntime.Effects.ClearAll();

                _publishTimer += Time.deltaTime;
                if (_publishTimer >= 0.35f)
                {
                    _publishTimer = 0f;
                    survivalRuntime.PublishVitals();
                }
            }

            if (_koHandler != null && !_koHandler.IsInvulnerable) _koHandler.SetInvulnerable(true);
            DisableAllPolice();

            var vehicles = FindObjectsByType<PlayerPoorVehicleController>(FindObjectsSortMode.None);
            for (int i = 0; i < vehicles.Length; i++)
            {
                var vehicle = vehicles[i];
                if (vehicle == null || vehicle.State == null) continue;
                if (!vehicle.IsOwned) vehicle.SetOwned(true);
                vehicle.State.LoadFuel(1f);
            }
        }

        private void DisableAllPolice()
        {
            var police = FindObjectsByType<PoliceAI>(FindObjectsSortMode.None);
            for (int i = 0; i < police.Length; i++)
            {
                var officer = police[i];
                if (officer == null) continue;
                if (officer.enabled)
                {
                    officer.enabled = false;
                    if (!_disabledPolice.Contains(officer)) _disabledPolice.Add(officer);
                }
                if (officer.Logic != null) officer.Logic.ClearAlert();
            }
        }

        public void GiveMaxMoney()
        {
            if (_wallet == null) return;
            int diff = GodModeState.GodMoney - _wallet.Balance;
            if (diff > 0) _wallet.AddMoney(diff, TransactionSource.Scavenge);
            else if (diff < 0) _wallet.TrySpend(-diff, TransactionSource.ShopPurchase);
        }

        public void GiveLevelMax()
        {
            if (progressionRuntime == null) return;
            var ids = new List<string>();
            if (progressionRuntime.SkillTree != null)
            {
                foreach (var id in progressionRuntime.SkillTree.UnlockedSkillIds) ids.Add(id);
            }
            progressionRuntime.RestoreProgress(20, 0, 99, ids);
        }

        public void UnlockAllSkillsAndMilestones()
        {
            if (progressionRuntime == null) return;
            var skillIds = new List<string>();
            if (progressionRuntime.SkillTree != null)
            {
                foreach (var node in progressionRuntime.SkillTree.Nodes)
                {
                    if (node != null && !string.IsNullOrEmpty(node.SkillId)) skillIds.Add(node.SkillId);
                }
            }
            var milestoneIds = new List<string>();
            if (progressionRuntime.Milestones != null)
            {
                foreach (var id in progressionRuntime.Milestones.AllIds) milestoneIds.Add(id);
            }
            progressionRuntime.RestoreProgress(20, 0, 99, skillIds, milestoneIds);
        }

        public void FillInventory()
        {
            if (survivalRuntime == null || itemCatalog == null) return;
            survivalRuntime.EnsureInventorySlots(itemCatalog.Length);
            var inventory = survivalRuntime.Inventory;
            if (inventory == null) return;
            for (int i = 0; i < itemCatalog.Length; i++)
            {
                var item = itemCatalog[i];
                if (item == null || string.IsNullOrEmpty(item.Id)) continue;
                if (inventory.GetCount(item.Id) <= 0) inventory.TryAdd(item, 1);
            }
        }

        public void GiveEverything()
        {
            GiveMaxMoney();
            FillInventory();
            UnlockAllSkillsAndMilestones();
        }

        public void SetTimeBlock(TimeBlock block)
        {
            if (timeOfDaySystem != null) timeOfDaySystem.SetBlock(block);
        }

        public bool SetWeather(WeatherType weather)
        {
            return weatherSystem != null && weatherSystem.SetWeather(weather);
        }

        public bool TriggerEvent(string eventId)
        {
            return cityEventSystem != null && cityEventSystem.ForceStartEvent(eventId);
        }

        public void ConquerAllZones()
        {
            var zones = FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
            for (int i = 0; i < zones.Length; i++)
            {
                var zone = zones[i];
                if (zone == null || zone.OwnerId == "Player") continue;
                string previous = zone.OwnerId;
                zone.SetOwner("Player");
                EventBus.Publish(new StreetZoneOwnerChangedEvent(zone.ZoneId, previous, "Player"));
            }
        }
    }
}
