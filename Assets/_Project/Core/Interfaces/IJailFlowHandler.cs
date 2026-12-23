using Cuidacoches.Core.Types;

namespace Cuidacoches.Core.Interfaces
{
    public readonly struct ArrestContext
    {
        public readonly string OfficerId;
        public readonly ArrestReason Reason;
        public readonly CrimeType CrimeType;
        public readonly int BaseFine;
        public readonly bool ConfiscateContraband;
        public readonly bool WasPoliceAssault;

        public ArrestContext(
            string officerId,
            ArrestReason reason,
            CrimeType crimeType,
            int baseFine,
            bool confiscateContraband = true,
            bool wasPoliceAssault = false)
        {
            OfficerId = officerId;
            Reason = reason;
            CrimeType = crimeType;
            BaseFine = baseFine;
            ConfiscateContraband = confiscateContraband;
            WasPoliceAssault = wasPoliceAssault;
        }
    }

    public readonly struct ArrestResult
    {
        public readonly int FinePaid;
        public readonly int ConfiscatedCount;
        public readonly int HoursLost;

        public ArrestResult(int finePaid, int confiscatedCount, int hoursLost)
        {
            FinePaid = finePaid;
            ConfiscatedCount = confiscatedCount;
            HoursLost = hoursLost;
        }
    }

    /// <summary>
    /// Hook de Fase 2: en V1 se inyecta QuickFineJailHandler; en Fase 2 se reemplaza por PrisonSceneJailHandler.
    /// </summary>
    public interface IJailFlowHandler
    {
        ArrestResult HandleArrest(ArrestContext context);
    }
}
