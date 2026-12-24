namespace Cuidacoches.Core.Interfaces
{
    /// <summary>
    /// Contrato de Fase 2 para la simulacion remota de cuadras con empleados asignados.
    /// Corre unicamente en tiempo real jugado y se pausa ante saltos discretos de tiempo.
    /// </summary>
    public interface IStreetIncomeSimulator
    {
        void TickRemoteSimulation(float realTimeDeltaSeconds, bool isPausedForTimeSkip);
    }
}
