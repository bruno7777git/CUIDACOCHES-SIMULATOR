using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.Tests.EditMode.AI
{
    public class PerceptionAndWitnessTests
    {
        private sealed class FakeWitness : IPerceptionWitness
        {
            public string WitnessId { get; }
            public Vector3 Position { get; }
            public bool CanSee;
            public bool CanHear;
            public int NotifiedCount;
            public CrimeCommittedEvent LastCrime;

            public FakeWitness(string id, Vector3 pos, bool canSee, bool canHear)
            {
                WitnessId = id;
                Position = pos;
                CanSee = canSee;
                CanHear = canHear;
            }

            public bool CanPerceiveEvent(Vector3 eventPosition, float visibilityRadius)
            {
                return CanSee || CanHear;
            }

            public bool CanSeeEvent(Vector3 eventPosition, float visibilityRadius)
            {
                return CanSee;
            }

            public void OnCrimeWitnessed(CrimeCommittedEvent crimeEvent)
            {
                NotifiedCount++;
                LastCrime = crimeEvent;
            }
        }

        [Test]
        public void VisionCone_DetectsTargetInsideAngleAndRange()
        {
            bool seen = PerceptionMath.IsInVisionCone(Vector3.zero, Vector3.forward, new Vector3(1f, 0f, 8f), 14f, 110f, 1f);
            Assert.IsTrue(seen);
        }

        [Test]
        public void VisionCone_RejectsTargetBehindObserverOrOutsideRange()
        {
            Assert.IsFalse(PerceptionMath.IsInVisionCone(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, -5f), 14f, 110f, 1f));
            Assert.IsFalse(PerceptionMath.IsInVisionCone(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 20f), 14f, 110f, 1f));
        }

        [Test]
        public void VisionCone_ReducedByNightAndWeatherMultiplier()
        {
            Assert.IsTrue(PerceptionMath.IsInVisionCone(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 10f), 14f, 110f, 1f));
            Assert.IsFalse(PerceptionMath.IsInVisionCone(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, 10f), 14f, 110f, 0.5f));
        }

        [Test]
        public void WitnessSystem_DoesNotAlertNpcBlockedByWallAndOutsideHearing()
        {
            var router = new CrimeWitnessRouter();
            var blocked = new FakeWitness("cop_behind_wall", new Vector3(0f, 0f, 5f), canSee: false, canHear: false);
            router.RegisterWitness(blocked);

            int count = router.EvaluateCrime(new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 12f, false));
            Assert.AreEqual(0, count);
            Assert.AreEqual(0, blocked.NotifiedCount);
        }

        [Test]
        public void WitnessSystem_AlertsNpcWithinHearingRadiusEvenIfFacingAway()
        {
            var router = new CrimeWitnessRouter();
            var nearby = new FakeWitness("ped_back_turned", new Vector3(0f, 0f, 3f), canSee: false, canHear: true);
            router.RegisterWitness(nearby);

            int count = router.EvaluateCrime(new CrimeCommittedEvent(CrimeType.Assault, Vector3.zero, "Player", 8f, false));
            Assert.AreEqual(1, count);
            Assert.AreEqual(1, nearby.NotifiedCount);
        }

        [Test]
        public void WitnessSystem_PreservesCulpritMaskedFlagInRecognitionHook()
        {
            var router = new CrimeWitnessRouter();
            router.RegisterWitness(new FakeWitness("witness_1", new Vector3(0f, 0f, 2f), canSee: true, canHear: false));
            router.EvaluateCrime(new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 10f, culpritMasked: true));
            Assert.IsFalse(router.RecognitionState.IsRecognized);
            Assert.AreEqual(1, router.RecognitionState.MaskedCrimeCount);

            router.EvaluateCrime(new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 10f, culpritMasked: false));
            Assert.IsTrue(router.RecognitionState.IsRecognized);
            Assert.AreEqual(1, router.RecognitionState.UnmaskedCrimeCount);
        }
    }
}
