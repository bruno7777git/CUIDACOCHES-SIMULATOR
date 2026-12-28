using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Audio;

namespace Cuidacoches.Tests.EditMode.Audio
{
    public class AudioCueRouterTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Router_MapsGameEventsToExpectedCues()
        {
            Assert.AreEqual(SfxCueId.CarCrash, AudioCueRouter.Resolve(new ParkingCompletedEvent("z", ParkingGrade.Crashed, 0, 0, false)));
            Assert.AreEqual(SfxCueId.None, AudioCueRouter.Resolve(new ParkingCompletedEvent("z", ParkingGrade.Millimetric, 0, 25, false)));
            Assert.AreEqual(SfxCueId.Coin, AudioCueRouter.Resolve(new ParkingCompletedEvent("z", ParkingGrade.Millimetric, 30, 25, false)));
            Assert.AreEqual(SfxCueId.Coin, AudioCueRouter.Resolve(new ParkingTipCollectedEvent("z", "car", 30, false)));
            Assert.AreEqual(SfxCueId.CashRegister, AudioCueRouter.Resolve(new ParkingTipCollectedEvent("z", "car", 60, true)));
            Assert.AreEqual(SfxCueId.Coin, AudioCueRouter.Resolve(new ValetCompletedEvent("car", ParkingGrade.Good, 20, 40, false)));
            Assert.AreEqual(SfxCueId.Thump, AudioCueRouter.Resolve(new ValetCompletedEvent("car", ParkingGrade.Good, 0, 0, true)));
            Assert.AreEqual(SfxCueId.ClothWipe, AudioCueRouter.Resolve(new WindshieldCleanedEvent("car", 10, false, false)));
            Assert.AreEqual(SfxCueId.Scrape, AudioCueRouter.Resolve(new CarScratchedEvent("car", Vector3.zero)));
            Assert.AreEqual(SfxCueId.Poop, AudioCueRouter.Resolve(new ExcretionPerformedEvent(true, Vector3.zero, true)));
            Assert.AreEqual(SfxCueId.Pee, AudioCueRouter.Resolve(new ExcretionPerformedEvent(false, Vector3.zero, false)));
            Assert.AreEqual(SfxCueId.Punch, AudioCueRouter.Resolve(new NpcDamagedEvent("ped", NpcRole.Pedestrian, 10f, false, "Player")));
            Assert.AreEqual(SfxCueId.PhoneBuzz, AudioCueRouter.Resolve(new PhoneMessageReceivedEvent("friend", "phone_msg_a")));
            Assert.AreEqual(SfxCueId.LevelUp, AudioCueRouter.Resolve(new LevelUpEvent(2, 1)));
            Assert.AreEqual(SfxCueId.None, AudioCueRouter.Resolve("not an event"));
            Assert.AreEqual(SfxCueId.None, AudioCueRouter.Resolve(null));
        }

        [Test]
        public void Definitions_AreValidForEveryNonNoneCue()
        {
            foreach (SfxCueId cue in System.Enum.GetValues(typeof(SfxCueId)))
            {
                if (cue == SfxCueId.None) continue;
                var def = AudioCueRouter.GetDefinition(cue);
                Assert.Greater(def.FrequencyHz, 0f, cue.ToString());
                Assert.Greater(def.DurationSeconds, 0f, cue.ToString());
                Assert.Greater(def.Volume, 0f, cue.ToString());
            }
        }

        [Test]
        public void AudioManager_GeneratesProceduralClipsAndHandlesBusEvents()
        {
            var go = new GameObject("AudioManager");
            try
            {
                var manager = go.AddComponent<AudioManager>();
                manager.Configure();
                var clip = manager.GetOrCreateClip(SfxCueId.Coin);
                Assert.IsNotNull(clip);
                Assert.Greater(clip.samples, 0);
                Assert.AreSame(clip, manager.GetOrCreateClip(SfxCueId.Coin));

                EventBus.Publish(new ExcretionPerformedEvent(true, Vector3.zero, true));
                Assert.AreEqual(SfxCueId.Poop, manager.LastPlayedCue);

                EventBus.Publish(new PlaySfxEvent(SfxCueId.BottleOpen, Vector3.zero, 0.4f));
                Assert.AreEqual(SfxCueId.BottleOpen, manager.LastPlayedCue);
                Assert.AreEqual(0.4f, manager.LastVolume, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void DiegeticRadio_Configures3DSpatialSourceAndLoopingClip()
        {
            var go = new GameObject("Radio");
            try
            {
                var radio = go.AddComponent<DiegeticRadio>();
                radio.Configure(220f, 2f, 18f, 0.3f);
                Assert.IsNotNull(radio.Source);
                Assert.AreEqual(1f, radio.Source.spatialBlend, 0.001f);
                Assert.IsTrue(radio.Source.loop);
                Assert.AreEqual(2f, radio.Source.minDistance, 0.001f);
                Assert.AreEqual(18f, radio.Source.maxDistance, 0.001f);
                Assert.IsNotNull(radio.Source.clip);
                Assert.AreEqual(220f, radio.FrequencyHz, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
