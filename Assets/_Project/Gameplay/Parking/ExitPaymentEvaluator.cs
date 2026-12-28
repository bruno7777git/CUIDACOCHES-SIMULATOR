using System;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Gameplay.Parking
{
    public struct PendingParkingData
    {
        public bool HasEvaluation;
        public ParkingEvaluationResult BaseEvaluation;
        public bool WasDefendedByPlayer;
        public int DefenseBonusAmount;
        public bool OwnerAttacked;
        public bool TheftSucceeded;
        public bool IsScratched;

        public PendingParkingData(ParkingEvaluationResult baseEvaluation)
        {
            HasEvaluation = true;
            BaseEvaluation = baseEvaluation;
            WasDefendedByPlayer = false;
            DefenseBonusAmount = 0;
            OwnerAttacked = false;
            TheftSucceeded = false;
            IsScratched = false;
        }
    }

    public readonly struct ExitPaymentDecision
    {
        public readonly bool WillPay;
        public readonly int FinalTipAmount;
        public readonly string BarkKey;

        public ExitPaymentDecision(bool willPay, int finalTipAmount, string barkKey)
        {
            WillPay = willPay;
            FinalTipAmount = finalTipAmount;
            BarkKey = barkKey;
        }
    }

    public static class ExitPaymentEvaluator
    {
        public static ExitPaymentDecision Evaluate(
            PendingParkingData data,
            float refusePayChance,
            bool crashedOnExit,
            float rngRoll01Pay)
        {
            if (crashedOnExit)
            {
                return new ExitPaymentDecision(false, 0, "bark_crash_insult");
            }

            if (data.OwnerAttacked || data.TheftSucceeded || data.IsScratched)
            {
                return new ExitPaymentDecision(false, 0, "bark_stingy_refuse");
            }

            int baseTip = data.HasEvaluation ? Math.Max(0, data.BaseEvaluation.TipAmount) : 0;
            int totalTip = baseTip + (data.WasDefendedByPlayer ? Math.Max(0, data.DefenseBonusAmount) : 0);

            if (totalTip <= 0)
            {
                return new ExitPaymentDecision(false, 0, "bark_stingy_refuse");
            }

            float effectiveRefuseChance = Math.Max(0f, Math.Min(1f, refusePayChance));
            if (data.WasDefendedByPlayer)
            {
                effectiveRefuseChance *= 0.5f;
            }

            if (rngRoll01Pay < effectiveRefuseChance)
            {
                return new ExitPaymentDecision(false, 0, "bark_stingy_refuse");
            }

            return new ExitPaymentDecision(true, totalTip, "bark_tip_window");
        }
    }
}
