using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Parking
{
    public readonly struct ParkingEvaluationResult
    {
        public readonly ParkingGrade Grade;
        public readonly float GapMeters;
        public readonly bool IsIllegalZone;
        public readonly int TipAmount;
        public readonly int XpAwarded;
        public readonly bool RefusedPayment;
        public readonly bool Insulted;

        public ParkingEvaluationResult(
            ParkingGrade grade,
            float gapMeters,
            bool isIllegalZone,
            int tipAmount,
            int xpAwarded,
            bool refusedPayment,
            bool insulted)
        {
            Grade = grade;
            GapMeters = gapMeters;
            IsIllegalZone = isIllegalZone;
            TipAmount = tipAmount;
            XpAwarded = xpAwarded;
            RefusedPayment = refusedPayment;
            Insulted = insulted;
        }
    }
}
