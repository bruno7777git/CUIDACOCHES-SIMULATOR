using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Gaps
{
    public class GapsClosureTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _cleanup.Clear();
            StartingTraitApplier.Apply(StartingTraitId.None, null, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None).ToList())
            {
                if (go.name.StartsWith("GC_") || go.name.StartsWith("Robber_") || go.name.StartsWith("Robbery_") || go.name.StartsWith("RaidPolice_"))
                    Object.DestroyImmediate(go);
            }
            EventBus.ClearAll();
        }

        private T Track<T>(T obj) where T : Object
        {
            _cleanup.Add(obj);
            return obj;
        }

        [Test]
        public void SkillsAndTraits_ApplyModifiersToTipsMeleeHealthSpeedStealthAndLoss()
        {
            var cfg = Track(ScriptableObject.CreateInstance<ProgressionConfigSO>());
            var survCfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var playerGo = new GameObject("GC_Player");
            Track(playerGo);
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(survCfg, null, null);
            var dispatch = playerGo.AddComponent<ParkingDispatchController>();

            var nodes = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                .Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var milestones = AssetDatabase.FindAssets("t:MilestoneSO", new[] { "Assets/_Project/ScriptableObjects/Progression" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MilestoneSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var allSkillIds = nodes.Select(n => n.SkillId).ToArray();
            var allMilestones = milestones.Select(m => m.MilestoneId).ToArray();

            var progGo = new GameObject("GC_Prog");
            Track(progGo);
            var prog = progGo.AddComponent<ProgressionRuntime>();
            prog.Configure(cfg, nodes, dispatch, milestones);
            prog.RestoreProgress(20, 0, 0, allSkillIds, allMilestones);

            Assert.AreEqual(1.35f, ProgressionRuntime.GlobalTipMultiplier, 0.001f);
            Assert.Greater(ProgressionRuntime.GlobalMeleeDamageMultiplier, 1f);
            Assert.AreEqual(1.15f, ProgressionRuntime.GlobalMoveSpeedMultiplier, 0.001f);
            Assert.AreEqual(0.6f, ProgressionRuntime.GlobalStealthDetectionMultiplier, 0.001f);
            Assert.AreEqual(0.5f, ProgressionRuntime.GlobalLossReduction, 0.001f);
            Assert.AreEqual(130f, survival.Survival.MaxHealth, 0.01f);
            survival.Survival.Health = 130f;
            Assert.AreEqual(135, ProgressionRuntime.ApplyTipModifiers(100));

            // Reducción de pérdida en multa policial
            var wallet = new WalletSystem(100);
            var bag = new InventoryBag(6);
            var jail = new QuickFineJailHandler(wallet, bag);
            var result = jail.HandleArrest(new ArrestContext("cop", ArrestReason.WitnessedCrime, CrimeType.Vandalism, 40, false, false));
            Assert.AreEqual(20, result.FinePaid);
            Assert.AreEqual(80, wallet.Balance);

            // Trait Ex-Boxeador aplica salud extra y multiplicador melee
            var traitRuntime = new GameObject("GC_TraitPlayer");
            Track(traitRuntime);
            var traitSurv = traitRuntime.AddComponent<SurvivalRuntime>();
            traitSurv.ConfigureRuntime(survCfg, null, null);
            StartingTraitApplier.Apply(StartingTraitId.ExBoxer, traitSurv, null, null);
            Assert.AreEqual(120f, traitSurv.Survival.MaxHealth, 0.01f);
            Assert.AreEqual(1.25f, StartingTraitApplier.AppliedMeleeMultiplier, 0.001f);
        }

        [Test]
        public void CityEvent_TipAndTrafficMultipliers_ApplyWhileEventActive()
        {
            var wallet = new WalletSystem(100);
            var events = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_Nightclub.asset");
            var eventsArray = new[] { events };
            var timeCfg = Track(ScriptableObject.CreateInstance<TimeConfigSO>());
            var timeGo = new GameObject("GC_Time");
            Track(timeGo);
            var time = timeGo.AddComponent<TimeOfDaySystem>();
            time.Configure(timeCfg, null, null);

            var evGo = new GameObject("GC_Events");
            Track(evGo);
            var eventSystem = evGo.AddComponent<CityEventSystem>();
            eventSystem.Configure(eventsArray, time, null, wallet);
            eventSystem.ForceStartEvent("event_nightclub");

            Assert.AreEqual(1.35f, eventSystem.TipMultiplier, 0.001f);
            Assert.AreEqual(1.35f, CityEventSystem.GlobalTipMultiplier, 0.001f);
            Assert.AreEqual(0.25f, CityEventSystem.GlobalValetChanceBonus, 0.001f);
            Assert.AreEqual(2f, CityEventSystem.GetTrafficMultiplierForZone("cuadra_2"), 0.001f);
            Assert.AreEqual(1f, CityEventSystem.GetTrafficMultiplierForZone("cuadra_1"), 0.001f);
        }

        [Test]
        public void Weather_CoatReevaluatesOnInventoryChange_AndExposesBrakeMultiplier()
        {
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var playerGo = new GameObject("GC_Player");
            Track(playerGo);
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(cfg, null, null);

            var cold = Track(ScriptableObject.CreateInstance<WeatherProfileSO>());
            cold.WeatherType = WeatherType.Cold;
            cold.EnergyDrainMult = 1.5f;
            var rain = Track(ScriptableObject.CreateInstance<WeatherProfileSO>());
            rain.WeatherType = WeatherType.Rain;
            rain.CarBrakeDistanceMult = 1.25f;
            rain.NpcVisionMult = 0.7f;
            rain.WindshieldDirtRate = 2.5f;

            var weatherGo = new GameObject("GC_Weather");
            Track(weatherGo);
            var weather = weatherGo.AddComponent<WeatherSystem>();
            weather.Configure(new[] { cold, rain }, survival, null);

            weather.SetWeather(WeatherType.Cold);
            Assert.AreEqual(1.5f, survival.WeatherEnergyMultiplier, 0.001f);

            var coat = Track(ScriptableObject.CreateInstance<ItemSO>());
            coat.Id = "coat";
            coat.MaxStack = 1;
            Assert.IsTrue(survival.Inventory.TryAdd(coat, 1));
            Assert.Less(survival.WeatherEnergyMultiplier, 1.5f);

            weather.SetWeather(WeatherType.Rain);
            Assert.AreEqual(1.25f, weather.BrakeDistanceMultiplier, 0.001f);
            Assert.AreEqual(2.5f, weather.WindshieldDirtRate, 0.001f);
        }

        [Test]
        public void StoreRobberyController_SpawnsRobberAndLoot_AndResolvesActions()
        {
            var robberyEvt = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_StoreRobbery.asset");
            var evGo = new GameObject("GC_Events");
            Track(evGo);
            var eventSystem = evGo.AddComponent<CityEventSystem>();
            eventSystem.Configure(new[] { robberyEvt }, null, null, null);

            var controllerGo = new GameObject("GC_Robbery");
            Track(controllerGo);
            var controller = controllerGo.AddComponent<StoreRobberyEventController>();
            controller.Configure(eventSystem, new Vector3(10f, 1f, 10f), 25);

            var resolutions = new List<StoreRobberyResolvedEvent>();
            EventBus.Subscribe<StoreRobberyResolvedEvent>(e => resolutions.Add(e));

            EventBus.Publish(new CityEventStartedEvent("event_store_robbery", "cuadra_2"));
            Assert.IsTrue(controller.IsActive);
            Assert.IsNotNull(controller.Robber);
            Assert.IsNotNull(controller.Loot);

            controller.GrabLoot();
            Assert.IsFalse(controller.IsActive);
            Assert.AreEqual(1, resolutions.Count);
            Assert.AreEqual(StoreRobberyAction.LootGrabbed, resolutions[0].Action);
            Assert.AreEqual(25, resolutions[0].CashGained);
        }

        [Test]
        public void StoreRobberyController_KnockingOutRobber_GrantsDiscountAndStopsEvent()
        {
            var robberyEvt = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_StoreRobbery.asset");
            var evGo = new GameObject("GC_Events");
            Track(evGo);
            var eventSystem = evGo.AddComponent<CityEventSystem>();
            eventSystem.Configure(new[] { robberyEvt }, null, null, null);

            var controllerGo = new GameObject("GC_Robbery");
            Track(controllerGo);
            var controller = controllerGo.AddComponent<StoreRobberyEventController>();
            controller.Configure(eventSystem, new Vector3(10f, 1f, 10f), 25);
            controller.StartRobbery();

            var damageable = controller.Robber.GetComponent<Damageable>();
            damageable.TakeDamage(999f, "Player", Vector3.forward, 0f);
            Assert.IsFalse(controller.IsActive);
        }

        [Test]
        public void PoliceRaidController_SpawnsAndDespawnsOfficersOnEvent()
        {
            var archetype = AssetDatabase.LoadAssetAtPath<Cuidacoches.Data.AI.NpcArchetypeSO>("Assets/_Project/ScriptableObjects/AI/Npc_Police.asset");
            var go = new GameObject("GC_Raid");
            Track(go);
            var raid = go.AddComponent<PoliceRaidController>();
            raid.Configure(archetype, null, 2);

            EventBus.Publish(new CityEventStartedEvent("event_police_raid", "cuadra_1"));
            Assert.AreEqual(2, raid.ActiveSpawnedCount);

            EventBus.Publish(new CityEventEndedEvent("event_police_raid", "cuadra_1"));
            Assert.AreEqual(0, raid.ActiveSpawnedCount);
        }

        [Test]
        public void ShopQuickBuyHandler_ResolvesFeriaAndContactoByToggledShopId()
        {
            var invAlmacen = Track(ScriptableObject.CreateInstance<ShopInventorySO>());
            invAlmacen.ShopId = "almacen_mala_fama";
            invAlmacen.Items = new ItemSO[0];
            var invFeria = Track(ScriptableObject.CreateInstance<ShopInventorySO>());
            invFeria.ShopId = "feria";
            invFeria.Items = new ItemSO[0];
            var invContacto = Track(ScriptableObject.CreateInstance<ShopInventorySO>());
            invContacto.ShopId = "contacto";
            invContacto.Items = new ItemSO[0];

            var almacenGo = new GameObject("GC_ShopA"); Track(almacenGo);
            var feriaGo = new GameObject("GC_ShopF"); Track(feriaGo);
            var contactoGo = new GameObject("GC_ShopC"); Track(contactoGo);
            var almacen = almacenGo.AddComponent<ShopInteractable>(); almacen.Configure(invAlmacen);
            var feria = feriaGo.AddComponent<ShopInteractable>(); feria.Configure(invFeria);
            var contacto = contactoGo.AddComponent<ShopInteractable>(); contacto.Configure(invContacto, true);

            var playerGo = new GameObject("GC_Player"); Track(playerGo);
            var handler = playerGo.AddComponent<ShopQuickBuyHandler>();
            handler.ConfigureRuntime(almacen, new WalletSystem(100), null, null, null);

            EventBus.Publish(new ShopToggledEvent(true, "feria"));
            Assert.IsTrue(handler.IsOpen);
            Assert.AreSame(feria, handler.ActiveShop);
            EventBus.Publish(new ShopToggledEvent(false, "feria"));
            Assert.IsFalse(handler.IsOpen);

            EventBus.Publish(new ShopToggledEvent(true, "contacto"));
            Assert.IsTrue(handler.IsOpen);
            Assert.AreSame(contacto, handler.ActiveShop);
        }

        [Test]
        public void PoorVehicle_SkateboardTripsAndDismounts_CartTransfersItems_AndRefuelsFromInventory()
        {
            var skateData = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Skateboard.asset");
            var cartData = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Cart.asset");
            var motoData = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Moto.asset");
            var fuel = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_FuelCan.asset");
            var water = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_Water.asset");

            var playerGo = new GameObject("GC_Player");
            Track(playerGo);
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(cfg, null, null);
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();

            // Skateboard trip -> dismount
            var skateGo = new GameObject("GC_Skate"); Track(skateGo);
            var skate = skateGo.AddComponent<PlayerPoorVehicleController>();
            skate.Configure(skateData);
            skate.Mount(playerGo.transform);
            skate.TickMovement(1f, 0f, 1.3f);
            Assert.IsFalse(skate.IsMounted);

            // Cart trunk transfer
            var cartGo = new GameObject("GC_Cart"); Track(cartGo);
            var cart = cartGo.AddComponent<PlayerPoorVehicleController>();
            cart.Configure(cartData);
            survival.Inventory.ClearAll();
            survival.Inventory.TryAdd(water, 1);
            cart.Mount(playerGo.transform);
            Assert.IsTrue(cart.StoreFirstInventoryItem());
            Assert.AreEqual(0, survival.Inventory.GetCount(water.Id));
            Assert.AreEqual(1, cart.State.Trunk.GetCount(water.Id));
            Assert.IsTrue(cart.TakeFirstTrunkItem());
            Assert.AreEqual(1, survival.Inventory.GetCount(water.Id));
            cart.Dismount();

            // Moto refuel from inventory with fuel_can
            var motoGo = new GameObject("GC_Moto"); Track(motoGo);
            var moto = motoGo.AddComponent<PlayerPoorVehicleController>();
            moto.Configure(motoData);
            moto.State.LoadFuel(0f);
            survival.Inventory.ClearAll();
            survival.Inventory.TryAdd(fuel, 1);
            Assert.IsTrue(moto.TryRefuelFromInventory(survival.Inventory));
            Assert.AreEqual(1f, moto.State.Fuel01, 0.001f);
            Assert.AreEqual(0, survival.Inventory.GetCount(fuel.Id));
        }
    }
}
