using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class MaskAndWantedStarsTests
    {
        private sealed class FakeWitness : IPerceptionWitness
        {
            public string WitnessId { get; }
            public Vector3 Position { get; }
            public bool Sees { get; set; }
            public bool Hears { get; set; }
            public int NotifiedCount { get; private set; }
            public bool CanPerceiveEvent(Vector3 eventPosition, float visibilityRadius) => Sees || Hears;
            public bool CanSeeEvent(Vector3 eventPosition, float visibilityRadius) => Sees;
            public void OnCrimeWitnessed(CrimeCommittedEvent crimeEvent) => NotifiedCount++;

            public FakeWitness(string id, Vector3 pos, bool sees)
            {
                WitnessId = id;
                Position = pos;
                Sees = sees;
            }
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void WitnessRouter_ZeroWitnesses_UnmaskedBreakIn_LeavesWantedStarsZero()
        {
            var router = new CrimeWitnessRouter();

            int notified = router.EvaluateCrime(new CrimeCommittedEvent(
                CrimeType.CarTheft, Vector3.zero, "Player", 14f, culpritMasked: false));

            Assert.AreEqual(0, notified);
            Assert.AreEqual(0, router.RecognitionState.WantedStars);
            Assert.IsFalse(router.RecognitionState.IsRecognized);
        }

        [Test]
        public void WitnessRouter_HearingOnlyWitness_AlertsButDoesNotMarkPlayer()
        {
            var router = new CrimeWitnessRouter();
            var earWitness = new FakeWitness("ear_witness", new Vector3(0f, 0f, 2f), sees: false) { Hears = true };
            router.RegisterWitness(earWitness);

            int notified = router.EvaluateCrime(new CrimeCommittedEvent(
                CrimeType.CarTheft, Vector3.zero, "Player", 14f, culpritMasked: false));

            Assert.AreEqual(1, notified, "El ruido sigue alertando al testigo");
            Assert.AreEqual(1, earWitness.NotifiedCount);
            Assert.AreEqual(0, router.RecognitionState.WantedStars, "Solo la percepcion visual marca al jugador");
            Assert.IsFalse(router.RecognitionState.IsRecognized);
            Assert.IsFalse(router.AnyWitnessCanSee(Vector3.zero, 6f));

            var eyeWitness = new FakeWitness("eye_witness", new Vector3(0f, 0f, 2f), sees: true);
            router.RegisterWitness(eyeWitness);
            Assert.IsTrue(router.AnyWitnessCanSee(Vector3.zero, 6f));
        }

        [Test]
        public void Recognition_MaskedCrimeAndUnmaskOutOfSight_KeepsWantedStarsZero()
        {
            var router = new CrimeWitnessRouter();
            var witness = new FakeWitness("witness_1", new Vector3(0f, 0f, 2f), sees: true);
            router.RegisterWitness(witness);

            int notified = router.EvaluateCrime(new CrimeCommittedEvent(
                CrimeType.CarTheft, Vector3.zero, "Player", 14f, culpritMasked: true));

            Assert.AreEqual(1, notified);
            Assert.AreEqual(1, witness.NotifiedCount);
            Assert.AreEqual(1, router.RecognitionState.MaskedCrimeCount);
            Assert.AreEqual(0, router.RecognitionState.WantedStars);

            router.RecognitionState.OnMaskToggled(false, seenByWitness: false);

            Assert.AreEqual(0, router.RecognitionState.WantedStars);
            Assert.IsFalse(router.RecognitionState.IsRecognized);
        }

        [Test]
        public void Recognition_UnmaskInPoliceSight_TriggersWantedStar()
        {
            var state = new PlayerRecognitionState();
            var events = new List<PlayerMarkedStateChangedEvent>();
            EventBus.Subscribe<PlayerMarkedStateChangedEvent>(events.Add);

            state.RegisterWitnessedCrime(new CrimeCommittedEvent(
                CrimeType.CarTheft, Vector3.zero, "Player", 14f, culpritMasked: true), 1);
            Assert.AreEqual(0, state.WantedStars);

            state.OnMaskToggled(false, seenByWitness: true);

            Assert.GreaterOrEqual(state.WantedStars, 1);
            Assert.Greater(events.Count, 0);
            Assert.AreEqual(state.WantedStars, events[events.Count - 1].WantedStars);
            Assert.IsFalse(events[events.Count - 1].IsMasked);

            int beforeDecay = state.WantedStars;
            state.DecayOnBlockOrSleep(1);
            Assert.AreEqual(Mathf.Max(0, beforeDecay - 1), state.WantedStars);

            state.ClearOnLegalRelease();
            Assert.AreEqual(0, state.WantedStars);
            Assert.IsFalse(state.IsRecognized);
            Assert.AreEqual(0, events[events.Count - 1].WantedStars);

            var direct = new PlayerRecognitionState();
            direct.RegisterWitnessedCrime(new CrimeCommittedEvent(
                CrimeType.Mugging, Vector3.zero, "Player", 14f, culpritMasked: false), 1);
            Assert.GreaterOrEqual(direct.WantedStars, 1);
            Assert.IsTrue(direct.IsRecognized);

            EventBus.Unsubscribe<PlayerMarkedStateChangedEvent>(events.Add);
        }

        [Test]
        public void PoliceAI_RecognizesMarkedPlayerOnSight_EvenWithoutActiveCrime()
        {
            var policeGo = new GameObject("PoliceMarkedTest");
            var playerGo = new GameObject("PlayerMarkedTest");
            var calmPoliceGo = new GameObject("PoliceCalmTest");
            try
            {
                policeGo.transform.position = Vector3.zero;
                policeGo.transform.rotation = Quaternion.identity;
                playerGo.transform.position = new Vector3(0f, 0f, 5f);
                policeGo.AddComponent<NpcBrain>();
                policeGo.AddComponent<PerceptionSensor>();
                policeGo.AddComponent<Damageable>();
                var police = policeGo.AddComponent<PoliceAI>();

                var state = new PlayerRecognitionState();
                state.RegisterWitnessedCrime(new CrimeCommittedEvent(
                    CrimeType.CarTheft, Vector3.zero, "Player", 14f, culpritMasked: false), 1);
                Assert.GreaterOrEqual(state.WantedStars, 1);
                police.ConfigureForSetup(playerGo.transform, state);

                Physics.SyncTransforms();
                police.TickPerception(0.1f);

                Assert.AreEqual(NpcBrainState.Chase, police.Logic.State);
                Assert.AreEqual(NpcBrainState.Chase, policeGo.GetComponent<NpcBrain>().CurrentState);

                calmPoliceGo.transform.position = Vector3.zero;
                calmPoliceGo.transform.rotation = Quaternion.identity;
                calmPoliceGo.AddComponent<NpcBrain>();
                calmPoliceGo.AddComponent<PerceptionSensor>();
                calmPoliceGo.AddComponent<Damageable>();
                var calmPolice = calmPoliceGo.AddComponent<PoliceAI>();
                calmPolice.ConfigureForSetup(playerGo.transform, new PlayerRecognitionState());
                Physics.SyncTransforms();
                calmPolice.TickPerception(0.1f);
                Assert.AreEqual(NpcBrainState.Patrol, calmPolice.Logic.State);
            }
            finally
            {
                Object.DestroyImmediate(policeGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(calmPoliceGo);
            }
        }

        [Test]
        public void PedestrianAI_RequiresVisualWitnessSensor()
        {
            var go = new GameObject("PedestrianSensorTest");
            try
            {
                go.AddComponent<NpcBrain>();
                go.AddComponent<Damageable>();
                go.AddComponent<PedestrianAI>();
                Assert.IsNotNull(go.GetComponent<PerceptionSensor>());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
