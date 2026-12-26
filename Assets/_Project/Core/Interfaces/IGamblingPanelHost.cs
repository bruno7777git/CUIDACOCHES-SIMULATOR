namespace Cuidacoches.Core.Interfaces
{
    public interface IBlackjackPanelHost
    {
        bool OpenBlackjack();
    }

    public interface ISlotsPanelHost
    {
        bool OpenSlots();
    }

    /// <summary>Puente sin referencia circular entre interactuables de Gameplay y paneles de UI.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GamblingPanelRegistry
    {
        public static IBlackjackPanelHost BlackjackHost { get; set; }
        public static ISlotsPanelHost SlotsHost { get; set; }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            BlackjackHost = null;
            SlotsHost = null;
        }
    }
}
