using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Prison;

namespace Cuidacoches.Tests.EditMode.Hito11
{
    public class PrisonAdditiveTransitionTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeItem(string id, bool illegal)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.IsIllegal = illegal;
            item.MaxStack = 5;
            return item;
        }

        [Test]
        public void PrisonTransition_SuspendsCityAndPausesIncomeSimulator_ThenRestoresCleanly()
        {
            var legal = MakeItem("water", false);
            var illegal = MakeItem("item_loot_radio", true);
            var bag = new InventoryBag(6);
            Assert.IsTrue(bag.TryAdd(legal, 1));
            Assert.IsTrue(bag.TryAdd(illegal, 1));
            var wallet = new WalletSystem(100);
            var recognition = new PlayerRecognitionState();

            var cityGo = new GameObject("CityWorldRoot_PrisonTest");
            var playerGo = new GameObject("PlayerPrisonTest");
            var spawnGo = new GameObject("ComisariaExitSpawn_Test");
            spawnGo.transform.position = new Vector3(5f, 1f, 5f);
            var empireGo = new GameObject("EmpirePrisonTest");
            var empire = empireGo.AddComponent<EmpireRuntime>();
            int sleptEvents = 0;
            System.Action<PlayerSleptEvent> onSlept = _ => sleptEvents++;
            EventBus.Subscribe(onSlept);

            var handler = new PrisonSceneJailHandler(wallet, bag)
            {
                Player = playerGo.transform,
                ComisariaExitSpawn = spawnGo.transform,
                CityWorldRoot = cityGo,
                EmpireRuntime = empire,
                Recognition = recognition,
                PrisonSpawnPosition = new Vector3(0f, -199.7f, 0f)
            };
            int loadCalls = 0;
            int unloadCalls = 0;
            int advancedHours = 0;
            string loadedScene = string.Empty;
            handler.LoadPrisonScene = scene => { loadedScene = scene; loadCalls++; };
            handler.UnloadPrisonScene = scene => { unloadCalls++; };
            handler.AdvanceHours = hours => advancedHours += hours;

            try
            {
                var ctx = new ArrestContext("cop_1", ArrestReason.WitnessedCrime, CrimeType.Assault, 60);
                var arrest = handler.HandleArrest(ctx);

                Assert.AreEqual(1, arrest.ConfiscatedCount);
                Assert.AreEqual(0, bag.CountIllegalItems());
                Assert.AreEqual(1, bag.GetCount("water"));
                Assert.AreEqual("Prison_01", loadedScene);
                Assert.AreEqual(1, loadCalls);
                Assert.IsFalse(cityGo.activeSelf);
                Assert.IsTrue(handler.IsPlayerInPrison);
                Assert.IsTrue(empire.RemoteSimulationPaused);
                Assert.IsTrue(empire.IsRemoteSimulationPaused);
                Assert.AreEqual(new Vector3(0f, -199.7f, 0f), playerGo.transform.position);
                Assert.IsNotNull(handler.Session);
                Assert.AreEqual(0, sleptEvents, "El arresto no debe guardar la partida en disco");

                var outcome = PrisonExitResolver.ExitByServeSentence(handler.Session, recognition);
                handler.CompletePrisonExit(outcome);

                Assert.AreEqual(1, unloadCalls);
                Assert.IsTrue(cityGo.activeSelf);
                Assert.IsFalse(handler.IsPlayerInPrison);
                Assert.IsFalse(empire.RemoteSimulationPaused);
                Assert.IsFalse(empire.IsRemoteSimulationPaused);
                Assert.AreEqual(new Vector3(5f, 1f, 5f), playerGo.transform.position);
                Assert.AreEqual(4, advancedHours);
            }
            finally
            {
                EventBus.Unsubscribe(onSlept);
                Object.DestroyImmediate(empireGo);
                Object.DestroyImmediate(spawnGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cityGo);
                Object.DestroyImmediate(legal);
                Object.DestroyImmediate(illegal);
            }
        }
    }
}
