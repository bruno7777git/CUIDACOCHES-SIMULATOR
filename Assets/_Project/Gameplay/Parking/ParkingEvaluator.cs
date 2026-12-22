using System;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Gameplay.Parking
{
    public static class ParkingEvaluator
    {
        public const float MillimetricMaxGapMeters = 0.35f;
        public const float GoodMaxGapMeters = 0.90f;
        public const float VestTipBonusMultiplier = 1.20f;

        public static ParkingEvaluationResult Evaluate(
            float gapMeters,
            bool collided,
            bool isIllegalZone,
            int baseTip,
            float vehicleTipMult,
            float driverTipMult,
            float refusePayChance,
            float insultChance,
            bool vestEquipped,
            float rngRoll01Pay,
            float rngRoll01Insult)
        {
            if (collided || gapMeters < 0f)
            {
                return new ParkingEvaluationResult(
                    grade: ParkingGrade.Crashed,
                    gapMeters: Math.Max(0f, gapMeters),
                    isIllegalZone: isIllegalZone,
                    tipAmount: 0,
                    xpAwarded: 0,
                    refusedPayment: true,
                    insulted: true);
            }

            ParkingGrade grade;
            float gradeTipMult;
            int xp;

            if (gapMeters <= MillimetricMaxGapMeters)
            {
                grade = ParkingGrade.Millimetric;
                gradeTipMult = 1.5f;
                xp = 25;
            }
            else if (gapMeters <= GoodMaxGapMeters)
            {
                grade = ParkingGrade.Good;
                gradeTipMult = 1.0f;
                xp = 12;
            }
            else
            {
                grade = ParkingGrade.Poor;
                gradeTipMult = 0.5f;
                xp = 3;
            }

            bool refused = rngRoll01Pay < refusePayChance;
            bool insulted = rngRoll01Insult < insultChance;

            int finalTip = 0;
            if (!refused)
            {
                float raw = baseTip * vehicleTipMult * driverTipMult * gradeTipMult * (vestEquipped ? VestTipBonusMultiplier : 1f);
                finalTip = Math.Max(1, (int)Math.Round(raw));
            }

            return new ParkingEvaluationResult(
                grade: grade,
                gapMeters: gapMeters,
                isIllegalZone: isIllegalZone,
                tipAmount: finalTip,
                xpAwarded: xp,
                refusedPayment: refused,
                insulted: insulted);
        }
    }
}
