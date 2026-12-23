namespace Cuidacoches.Gameplay.Cheats
{
    public sealed class GodModeState
    {
        public const int GodMoney = 999999;

        public bool IsEnabled { get; private set; }

        public void SetEnabled(bool enabled)
        {
            IsEnabled = enabled;
        }
    }
}
