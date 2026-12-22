using NUnit.Framework;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class ParkingGuideSessionTests
    {
        [Test]
        public void OneShotStop_ReHoldingBeckonAfterStop_DoesNotCancelBrakingOrCheeseDelay()
        {
            var session = new ParkingGuideSession(
                startPosMeters: 15f,
                obstacleLimitMeters: 10f,
                reverseSpeed: 2f,
                brakeDelaySeconds: 0.50f,
                spontaneousPauseEnabled: false,
                pauseIntervalSeconds: 2f);

            session.SetBeckonHeld(true);
            session.Tick(0.5f); // moves 1.0m -> 14.0m
            Assert.AreEqual(ParkingGuideState.Reversing, session.State);

            // Release LMB commits one-shot brake
            session.SetBeckonHeld(false);
            Assert.AreEqual(ParkingGuideState.BrakingCommitted, session.State);

            // Micro-tapping LMB again must NOT cancel BrakingCommitted
            session.SetBeckonHeld(true);
            Assert.AreEqual(ParkingGuideState.BrakingCommitted, session.State);

            // Advances during the 0.50s delay before stopping
            float posAtStopSignal = session.CurrentPositionMeters;
            session.Tick(0.25f);
            Assert.AreEqual(ParkingGuideState.BrakingCommitted, session.State);
            Assert.Less(session.CurrentPositionMeters, posAtStopSignal);

            session.Tick(0.50f); // finishes 0.50s reaction delay + 0.20s physical brake deceleration
            Assert.AreEqual(ParkingGuideState.Completed, session.State);
            Assert.IsFalse(session.Collided);
        }

        [Test]
        public void GrandmaDriver_SpontaneousPause_AllowsReBeckoningWithoutCommittingStop()
        {
            var session = new ParkingGuideSession(
                startPosMeters: 15f,
                obstacleLimitMeters: 10f,
                reverseSpeed: 1.2f,
                brakeDelaySeconds: 0.10f,
                spontaneousPauseEnabled: true,
                pauseIntervalSeconds: 2.0f);

            session.SetBeckonHeld(true);
            session.Tick(1.0f);
            session.Tick(1.1f); // crosses 2.0s pause interval
            Assert.AreEqual(ParkingGuideState.PausedByDriver, session.State);

            // Player releases & re-holds beckon to tell grandma to keep going
            session.SetBeckonHeld(false);
            Assert.AreEqual(ParkingGuideState.PausedByDriver, session.State);
            session.SetBeckonHeld(true);
            Assert.AreEqual(ParkingGuideState.Reversing, session.State);
        }

        [Test]
        public void CrossingObstacleLimit_TriggersCollisionAndCompletesSession()
        {
            var session = new ParkingGuideSession(
                startPosMeters: 10.4f,
                obstacleLimitMeters: 10.0f,
                reverseSpeed: 2.0f,
                brakeDelaySeconds: 0.50f,
                spontaneousPauseEnabled: false,
                pauseIntervalSeconds: 2f);

            session.SetBeckonHeld(true);
            session.Tick(0.1f); // 10.2m
            session.TriggerStopSignal();
            session.Tick(0.3f); // slides past 10.0m during brake delay

            Assert.IsTrue(session.Collided);
            Assert.AreEqual(ParkingGuideState.Completed, session.State);
        }

        [Test]
        public void NightWithoutFlashlight_AndWeatherMultiplier_IncreaseStoppingTravel()
        {
            var clearDay = new ParkingGuideSession(15f, 10f, 2f, 0.15f, false, 2f, weatherBrakeMult: 1f, isNightWithoutFlashlight: false);
            var snowyNight = new ParkingGuideSession(15f, 10f, 2f, 0.15f, false, 2f, weatherBrakeMult: 1.5f, isNightWithoutFlashlight: true);

            clearDay.SetBeckonHeld(true);
            snowyNight.SetBeckonHeld(true);
            clearDay.Tick(0.5f);
            snowyNight.Tick(0.5f);

            clearDay.TriggerStopSignal();
            snowyNight.TriggerStopSignal();
            for (int i = 0; i < 20; i++)
            {
                clearDay.Tick(0.1f);
                snowyNight.Tick(0.1f);
            }

            Assert.AreEqual(ParkingGuideState.Completed, clearDay.State);
            Assert.AreEqual(ParkingGuideState.Completed, snowyNight.State);
            Assert.Less(snowyNight.CurrentPositionMeters, clearDay.CurrentPositionMeters);
        }
    }
}
