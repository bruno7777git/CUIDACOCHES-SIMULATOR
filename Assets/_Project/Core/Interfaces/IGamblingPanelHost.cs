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
    public static class GamblingPanelRegistry
    {
        public static IBlackjackPanelHost BlackjackHost { get; set; }
        public static ISlotsPanelHost SlotsHost { get; set; }
    }
}
