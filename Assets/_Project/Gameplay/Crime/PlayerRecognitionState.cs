using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>
    /// Estado "Marcado" unificado (0..3 estrellas): solo suma con testigos perceptores,
    /// una mascara oculta el reconocimiento salvo que te vean destapandote,
    /// y baja durmiendo, con el paso de bloque horario o al salir de la carcel.
    /// </summary>
    public sealed class PlayerRecognitionState
    {
        public const int MaxWantedStars = 3;

        public bool IsRecognized { get; private set; }
        public int UnmaskedCrimeCount { get; private set; }
        public int MaskedCrimeCount { get; private set; }
        public int WantedStars { get; private set; }
        public bool HasPendingMaskedExposure { get; private set; }

        public void RegisterCrime(CrimeCommittedEvent evt)
        {
            RegisterWitnessedCrime(evt, 1);
        }

        public void RegisterWitnessedCrime(CrimeCommittedEvent evt, int witnessCount)
        {
            if (witnessCount <= 0) return;

            if (evt.CulpritMasked)
            {
                MaskedCrimeCount++;
                HasPendingMaskedExposure = true;
                return;
            }

            UnmaskedCrimeCount++;
            IsRecognized = true;
            AddStars(SeverityStars(evt.CrimeType), false);
        }

        public void OnMaskToggled(bool nowMasked, bool seenByWitness)
        {
            if (!nowMasked)
            {
                if (seenByWitness && HasPendingMaskedExposure)
                {
                    IsRecognized = true;
                    AddStars(1, false);
                }
                HasPendingMaskedExposure = false;
                return;
            }

            if (seenByWitness && HasPendingMaskedExposure)
            {
                IsRecognized = true;
                AddStars(1, true);
                HasPendingMaskedExposure = false;
            }
        }

        public void DecayOnBlockOrSleep(int starsToRemove)
        {
            if (starsToRemove <= 0) return;
            int next = Mathf.Clamp(WantedStars - starsToRemove, 0, MaxWantedStars);
            if (next == WantedStars) return;
            WantedStars = next;
            IsRecognized = WantedStars > 0;
            if (WantedStars == 0) HasPendingMaskedExposure = false;
            EventBus.Publish(new PlayerMarkedStateChangedEvent(WantedStars, false));
        }

        public void ClearOnLegalRelease()
        {
            WantedStars = 0;
            IsRecognized = false;
            HasPendingMaskedExposure = false;
            UnmaskedCrimeCount = 0;
            EventBus.Publish(new PlayerMarkedStateChangedEvent(0, false));
        }

        public void RestoreWantedStars(int stars)
        {
            WantedStars = Mathf.Clamp(stars, 0, MaxWantedStars);
            IsRecognized = WantedStars > 0;
            HasPendingMaskedExposure = false;
        }

        public void Clear()
        {
            IsRecognized = false;
            WantedStars = 0;
            HasPendingMaskedExposure = false;
        }

        private void AddStars(int delta, bool isMasked)
        {
            if (delta <= 0) return;
            int next = Mathf.Clamp(WantedStars + delta, 0, MaxWantedStars);
            if (next == WantedStars) return;
            WantedStars = next;
            EventBus.Publish(new PlayerMarkedStateChangedEvent(WantedStars, isMasked));
        }

        private static int SeverityStars(CrimeType crimeType)
        {
            return crimeType == CrimeType.PoliceAssault ? 2 : 1;
        }
    }
}
