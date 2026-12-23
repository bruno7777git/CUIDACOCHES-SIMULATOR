using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Cheats;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Cheats
{
    public class GodModeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();
        private SurvivalConfigSO _survivalCfg;
        private ProgressionConfigSO _progressionCfg;
        private TimeConfigSO _timeCfg;
        private WeatherProfileSO[] _weatherProfiles;
        private CityEventSO[] _events;
        private SkillNodeSO[] _nodes;
        private MilestoneSO[] _milestones;
        private ItemSO[] _items;
        private PlayerVehicleSO _vehicleData;
        private StreetZoneConfigSO _zoneCfg;
        private ReturnCleanup _setup;

        private sealed class ReturnCleanup
        {
            public SurvivalRuntime Survival;
            public ProgressionRuntime Progression;
            public TimeOfDaySystem Time;
            public WeatherSystem Weather;
            public CityEventSystem Events;
            public ParkingDispatchController Dispatch;
            public PlayerKoHandler Ko;
            public PoliceAI Police;
            public StreetZone Zone;
            public PlayerPoorVehicleController Vehicle;
            public WalletSystem Wallet;
            public GodModeController God;
        }

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _cleanup.Clear();

            _survivalCfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            _progressionCfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            _timeCfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            _timeCfg.RealSecondsPerGameDay = 1000f;
            _timeCfg.MorningStartHour = 7f;
            _timeCfg.AfternoonStartHour = 13f;
            _timeCfg.NightStartHour = 20f;
            _timeCfg.DayEndHour = 28f;
            _cleanup.Add(_survivalCfg);
            _cleanup.Add(_progressionCfg);
            _cleanup.Add(_timeCfg);

            _weatherProfiles = new[]
            {
                AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Clear.asset"),
                AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Heatwave.asset"),
                AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Cold.asset"),
                AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Rain.asset"),
                AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Snow.asset")
            };
            _events = new[]
            {
                AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_Nightclub.asset"),
                AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_MatchDay.asset"),
                AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_Concert.asset"),
                AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_StoreRobbery.asset"),
                AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_PoliceRaid.asset")
            };
            _nodes = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            _milestones = AssetDatabase.FindAssets("t:MilestoneSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MilestoneSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            _items = new[]
            {
                AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_Water.asset"),
                AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_Coat.asset"),
                AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_FuelCan.asset"),
                AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_LooseCig.asset")
            };
            _vehicleData = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Moto.asset");
            _zoneCfg = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_02.asset");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).ToList())
            {
                if (go.name.StartsWith("GM_")) Object.DestroyImmediate(go);
            }
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
        }

        private ReturnCleanup BuildWorld()
        {
            var s = new ReturnCleanup();
            var playerGo = new GameObject("GM_Player");
            s.Survival = playerGo.AddComponent<SurvivalRuntime>();
            s.Survival.ConfigureRuntime(_survivalCfg, null, null);
            s.Dispatch = playerGo.AddComponent<ParkingDispatchController>();
            s.Ko = playerGo.AddComponent<PlayerKoHandler>();

            var progGo = new GameObject("GM_Progression");
            s.Progression = progGo.AddComponent<ProgressionRuntime>();
            s.Progression.Configure(_progressionCfg, _nodes, s.Dispatch, _milestones);

            var timeGo = new GameObject("GM_Time");
            s.Time = timeGo.AddComponent<TimeOfDaySystem>();
            s.Time.Configure(_timeCfg, null, s.Survival);

            var weatherGo = new GameObject("GM_Weather");
            s.Weather = weatherGo.AddComponent<WeatherSystem>();
            s.Weather.Configure(_weatherProfiles, s.Survival, null);

            var eventsGo = new GameObject("GM_Events");
            s.Events = eventsGo.AddComponent<CityEventSystem>();
            s.Events.Configure(_events, s.Time, null, null);

            s.Wallet = new WalletSystem(50);
            s.Ko.Configure(s.Survival, s.Wallet);

            var policeGo = new GameObject("GM_Police");
            policeGo.AddComponent<NpcBrain>();
            policeGo.AddComponent<PerceptionSensor>();
            policeGo.AddComponent<Damageable>();
            s.Police = policeGo.AddComponent<PoliceAI>();

            var zoneGo = new GameObject("GM_Zone");
            s.Zone = zoneGo.AddComponent<StreetZone>();
            s.Zone.ConfigureForSetup(_zoneCfg, zoneGo.transform, 36f, new List<CurbSegmentDef>());

            var vehicleGo = new GameObject("GM_Vehicle");
            s.Vehicle = vehicleGo.AddComponent<PlayerPoorVehicleController>();
            s.Vehicle.Configure(_vehicleData);
            s.Vehicle.State.LoadFuel(0.2f);

            var godGo = new GameObject("GM_God");
            s.God = godGo.AddComponent<GodModeController>();
            s.God.Configure(s.Wallet, s.Survival, s.Progression, s.Time, s.Weather, s.Events, _items);
            return s;
        }

        [Test]
        public void State_TogglesEnabledFlag()
        {
            var state = new GodModeState();
            Assert.IsFalse(state.IsEnabled);
            state.SetEnabled(true);
            Assert.IsTrue(state.IsEnabled);
            state.SetEnabled(false);
            Assert.IsFalse(state.IsEnabled);
        }

        [Test]
        public void Hooks_StatusEffectClearAll_AndKoInvulnerability_MinimumApisWork()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var effect = ScriptableObject.CreateInstance<StatusEffectSO>();
            var playerGo = new GameObject("GM_Player");
            try
            {
                effect.Id = "test_debuff";
                effect.DurationSeconds = 30f;
                var survival = playerGo.AddComponent<SurvivalRuntime>();
                survival.ConfigureRuntime(cfg, null, null);
                survival.Effects.Apply(effect);
                Assert.AreEqual(1, survival.Effects.ActiveCount);
                survival.Effects.ClearAll();
                Assert.AreEqual(0, survival.Effects.ActiveCount);

                var ko = playerGo.AddComponent<PlayerKoHandler>();
                var wallet = new WalletSystem(100);
                ko.Configure(survival, wallet);
                ko.SetInvulnerable(true);
                Assert.IsTrue(ko.IsInvulnerable);
                ko.ApplyIncomingDamage(999f, fromPolice: false, "rival");
                Assert.AreEqual(100f, survival.Survival.Health, 0.01f);
                ko.SetInvulnerable(false);
                ko.ApplyIncomingDamage(999f, fromPolice: false, "rival");
                Assert.Less(survival.Survival.Health, 100f);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(effect);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void EnableGodMode_AppliesAllPassiveCheats()
        {
            var s = BuildWorld();
            s.Survival.Survival.Health = 12f;
            s.Survival.Survival.Hunger = 5f;
            s.Survival.Survival.Thirst = 5f;
            s.Survival.Survival.Bladder = 95f;
            s.Survival.Survival.Bowel = 95f;
            s.Survival.Survival.Energy = 10f;
            s.Survival.Addiction.SetRaw(AddictionAxis.Nicotine, 1f, 90f);

            s.God.SetGodMode(true);

            Assert.IsTrue(s.God.IsEnabled);
            Assert.AreEqual(GodModeState.GodMoney, s.Wallet.Balance);
            Assert.AreEqual(130f, s.Survival.Survival.MaxHealth, 0.01f);
            Assert.AreEqual(130f, s.Survival.Survival.Health, 0.01f);
            Assert.AreEqual(100f, s.Survival.Survival.Hunger, 0.01f);
            Assert.AreEqual(100f, s.Survival.Survival.Thirst, 0.01f);
            Assert.AreEqual(100f, s.Survival.Survival.Energy, 0.01f);
            Assert.AreEqual(0f, s.Survival.Survival.Bladder, 0.01f);
            Assert.AreEqual(0f, s.Survival.Survival.Bowel, 0.01f);
            Assert.AreEqual(0f, s.Survival.Addiction.GetCraving(AddictionAxis.Nicotine), 0.01f);

            Assert.AreEqual(20, s.Progression.State.Level);
            Assert.AreEqual(19, s.Progression.SkillTree.UnlockedCount);
            Assert.IsTrue(s.Progression.SkillTree.Modifiers.AutoParkUnlocked);
            Assert.IsTrue(s.Dispatch.AutoParkUnlocked);
            Assert.AreEqual(4, s.Progression.Milestones.Count);

            Assert.GreaterOrEqual(s.Survival.Inventory.TotalSlots, _items.Length);
            foreach (var item in _items)
            {
                Assert.GreaterOrEqual(s.Survival.Inventory.GetCount(item.Id), 1, item.Id);
            }

            Assert.IsTrue(s.Vehicle.IsOwned);
            Assert.AreEqual(1f, s.Vehicle.State.Fuel01, 0.001f);
            Assert.IsFalse(s.Police.enabled);
            Assert.IsTrue(s.Ko.IsInvulnerable);
            s.Ko.ApplyIncomingDamage(999f, false, "rival");
            Assert.AreEqual(130f, s.Survival.Survival.Health, 0.01f);
        }

        [Test]
        public void Actions_TimeWeatherEventsAndZones_WorkWithOrWithoutGodMode()
        {
            var s = BuildWorld();
            int zoneEvents = 0;
            EventBus.Subscribe<StreetZoneOwnerChangedEvent>(e => { if (e.NewOwnerId == "Player") zoneEvents++; });

            s.God.SetTimeBlock(TimeBlock.Night);
            Assert.AreEqual(TimeBlock.Night, s.Time.Clock.CurrentBlock);

            s.God.SetWeather(WeatherType.Rain);
            Assert.AreEqual(WeatherType.Rain, s.Weather.CurrentWeather);

            Assert.IsTrue(s.God.TriggerEvent("event_nightclub"));
            Assert.IsNotNull(s.Events.Scheduler.FindActive("event_nightclub"));
            Assert.IsTrue(s.God.TriggerEvent("event_store_robbery"));
            Assert.IsNotNull(s.Events.Scheduler.FindActive("event_store_robbery"));
            Assert.IsFalse(s.God.TriggerEvent("event_inexistente"));

            s.God.ConquerAllZones();
            Assert.AreEqual("Player", s.Zone.OwnerId);
            Assert.AreEqual(1, zoneEvents);

            s.God.GiveLevelMax();
            Assert.AreEqual(20, s.Progression.State.Level);
        }

        [Test]
        public void DisableGodMode_StopsPassiveCheatsAndRestoresPoliceAndVulnerability()
        {
            var s = BuildWorld();
            s.God.SetGodMode(true);
            s.God.SetGodMode(false);

            Assert.IsFalse(s.God.IsEnabled);
            Assert.IsFalse(s.Ko.IsInvulnerable);
            Assert.IsTrue(s.Police.enabled);

            s.Survival.Survival.Health = 40f;
            s.Wallet = new WalletSystem(10);
            // el controller conserva la referencia original; solo verificamos que el tick no pise la salud
            s.God.ApplyPassiveTick();
            Assert.AreEqual(40f, s.Survival.Survival.Health, 0.01f);
            // Lo ya desbloqueado permanece
            Assert.AreEqual(19, s.Progression.SkillTree.UnlockedCount);
            Assert.AreEqual(20, s.Progression.State.Level);
        }
    }
}
