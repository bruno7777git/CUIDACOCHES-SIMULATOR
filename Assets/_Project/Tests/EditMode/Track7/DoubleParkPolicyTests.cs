using NUnit.Framework;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class DoubleParkPolicyTests
    {
        [Test]
        public void DoubleParkPolicy_TipMultiplier_Returns150Base_185Peak_220MatchDayPeak()
        {
            Assert.AreEqual(1.5f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Morning, false), 0.001f);
            Assert.AreEqual(1.5f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Night, false), 0.001f);
            Assert.AreEqual(1.85f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Afternoon, false), 0.001f);
            Assert.AreEqual(1.85f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Morning, true), 0.001f);
            Assert.AreEqual(2.2f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Afternoon, true), 0.001f);
            Assert.AreEqual(2.2f, DoubleParkPolicy.GetTipMultiplier(TimeBlock.Night, true, isNightRush: true), 0.001f);
        }

        [Test]
        public void DoubleParkPolicy_CalculateBonusTip_ReturnsOnlyDeltaAboveBaseTip()
        {
            Assert.AreEqual(0, DoubleParkPolicy.CalculateBonusTip(0, TimeBlock.Afternoon, true));
            Assert.AreEqual(10, DoubleParkPolicy.CalculateBonusTip(20, TimeBlock.Morning, false));
            Assert.AreEqual(17, DoubleParkPolicy.CalculateBonusTip(20, TimeBlock.Afternoon, false));
            Assert.AreEqual(24, DoubleParkPolicy.CalculateBonusTip(20, TimeBlock.Afternoon, true));
        }

        [Test]
        public void DoubleParkPolicy_InspectorRisk_MitigatedByBribeLedger_AndRain()
        {
            float baseRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, false, false, false);
            float rainRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, false, false, true);
            float protectedRisk = DoubleParkPolicy.CalculateInspectorRisk(BribeLedger.ProtectedInspectorRiskMultiplier, false, false, false);

            Assert.AreEqual(0.30f, baseRisk, 0.001f);
            Assert.AreEqual(0.24f, rainRisk, 0.001f);
            Assert.AreEqual(0.105f, protectedRisk, 0.001f);
            Assert.Less(rainRisk, baseRisk);
            Assert.Less(protectedRisk, baseRisk);
        }

        [Test]
        public void DoubleParkPolicy_InspectorRisk_IncreasedByMatchDayAndPoliceRaid()
        {
            float baseRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, false, false, false);
            float matchRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, true, false, false);
            float raidRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, false, true, false);
            float bothRisk = DoubleParkPolicy.CalculateInspectorRisk(1f, true, true, false);

            Assert.AreEqual(0.45f, matchRisk, 0.001f);
            Assert.AreEqual(0.55f, raidRisk, 0.001f);
            Assert.AreEqual(0.70f, bothRisk, 0.001f);
            Assert.Greater(bothRisk, raidRisk);
            Assert.Greater(raidRisk, matchRisk);
            Assert.Greater(matchRisk, baseRisk);
        }
    }
}
