using System;

namespace Cuidacoches.Core.Interfaces
{
    /// <summary>
    /// Hook de Fase 2 para el minijuego de apertura de puertas al robar autos estacionados.
    /// </summary>
    public interface IVehicleLockpickMinigame
    {
        void StartLockpick(string carId, Action onSuccess, Action onFail);
        void CancelLockpick();
    }
}
