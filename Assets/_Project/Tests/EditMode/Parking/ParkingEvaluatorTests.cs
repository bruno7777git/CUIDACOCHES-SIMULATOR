using NUnit.Framework;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class ParkingEvaluatorTests
    {
        [Test]
        public void Evaluate_MillimetricGap_Awards150PercentTipAnd25Xp_AndVestBonus()
        {
            var noVest = ParkingEvaluator.Evaluate(
                gapMeters: 0.20f, collided: false, isIllegalZone: false,
                baseTip: 20, vehicleTipMult: 1f, driverTipMult: 1f,
                refusePayChance: 0f, insultChance: 0f, vestEquipped: false,
                rngRoll01Pay: 0.9f, rngRoll01Insult: 0.9f);

            Assert.AreEqual(ParkingGrade.Millimetric, noVest.Grade);
            Assert.AreEqual(30, noVest.TipAmount);
            Assert.AreEqual(25, noVest.XpAwarded);
            Assert.IsFalse(noVest.RefusedPayment);
            Assert.IsFalse(noVest.Insulted);

            var withVest = ParkingEvaluator.Evaluate(
                gapMeters: 0.20f, collided: false, isIllegalZone: false,
                baseTip: 20, vehicleTipMult: 1f, driverTipMult: 1f,
                refusePayChance: 0f, insultChance: 0f, vestEquipped: true,
                rngRoll01Pay: 0.9f, rngRoll01Insult: 0.9f);

            Assert.AreEqual(36, withVest.TipAmount); // 20 * 1.5 * 1.2 = 36
        }

        [Test]
        public void Evaluate_GoodAndPoorGaps_MatchSpecThresholdsAndRewards()
        {
            var good = ParkingEvaluator.Evaluate(0.60f, false, false, 20, 1f, 1f, 0f, 0f, false, 0.9f, 0.9f);
            Assert.AreEqual(ParkingGrade.Good, good.Grade);
            Assert.AreEqual(20, good.TipAmount);
            Assert.AreEqual(12, good.XpAwarded);

            var poor = ParkingEvaluator.Evaluate(1.20f, false, false, 20, 1f, 1f, 0f, 0f, false, 0.9f, 0.9f);
            Assert.AreEqual(ParkingGrade.Poor, poor.Grade);
            Assert.AreEqual(10, poor.TipAmount);
            Assert.AreEqual(3, poor.XpAwarded);
        }

        [Test]
        public void Evaluate_Collision_AlwaysCrashesWithZeroTipZeroXpAndInsult()
        {
            var crashed = ParkingEvaluator.Evaluate(0.0f, true, false, 40, 1.5f, 1.5f, 0f, 0f, true, 0.99f, 0.99f);
            Assert.AreEqual(ParkingGrade.Crashed, crashed.Grade);
            Assert.AreEqual(0, crashed.TipAmount);
            Assert.AreEqual(0, crashed.XpAwarded);
            Assert.IsTrue(crashed.Insulted);
        }

        [Test]
        public void Evaluate_StingyRefusePay_GivesZeroTipEvenOnMillimetricPark()
        {
            var stingy = ParkingEvaluator.Evaluate(0.15f, false, false, 30, 1f, 1f, 0.8f, 0.8f, false, 0.2f, 0.2f);
            Assert.AreEqual(ParkingGrade.Millimetric, stingy.Grade);
            Assert.IsTrue(stingy.RefusedPayment);
            Assert.AreEqual(0, stingy.TipAmount);
            Assert.IsTrue(stingy.Insulted);
            Assert.AreEqual(25, stingy.XpAwarded);
        }
    }
}
