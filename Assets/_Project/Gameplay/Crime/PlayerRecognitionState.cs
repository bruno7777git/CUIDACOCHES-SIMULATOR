using Cuidacoches.Core.Events;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>
    /// Hook pasivo de Fase 2 para reconocimiento policial y máscaras (GearSlot.FaceMask).
    /// En V1 CrimeCommittedEvent.CulpritMasked es siempre false.
    /// </summary>
    public sealed class PlayerRecognitionState
    {
        public bool IsRecognized { get; private set; }
        public int UnmaskedCrimeCount { get; private set; }
        public int MaskedCrimeCount { get; private set; }

        public void RegisterCrime(CrimeCommittedEvent evt)
        {
            if (evt.CulpritMasked)
            {
                MaskedCrimeCount++;
                return;
            }

            UnmaskedCrimeCount++;
            IsRecognized = true;
        }

        public void Clear()
        {
            IsRecognized = false;
        }
    }
}
