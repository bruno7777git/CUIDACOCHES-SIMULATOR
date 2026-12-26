namespace Cuidacoches.Gameplay.Jobs
{
    public enum ContactTrustTier
    {
        Unknown,     // 0..29
        Known,       // 30..59
        Trusted,     // 60..89
        InnerCircle  // 90..100
    }

    public enum StreetJobObjectiveType
    {
        ParkCars,
        CleanWindshields,
        ScratchCars,
        LootCars,
        SellItems,
        ResolveBribe,
        RemoveClamp
    }

    public enum StreetJobStatus
    {
        Active,
        Completed,
        Expired
    }
}
