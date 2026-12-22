namespace Cuidacoches.Core.Types
{
    public enum ParkingGrade
    {
        Millimetric,
        Good,
        Poor,
        Crashed
    }

    public enum CurbZoneType
    {
        LegalCurb,
        Driveway,
        NoParking,
        DoubleParkLane
    }

    public enum CrimeType
    {
        Vandalism,
        PublicIndecency,
        IllegalPossession,
        Assault,
        CivilianAssault,
        VehicularAssault,
        PoliceAssault,
        CarTheft
    }

    public enum TransactionSource
    {
        ParkingTip,
        ValetTip,
        WindshieldTip,
        Scavenge,
        ShopPurchase,
        PoliceFine,
        CombatLoot,
        Gambling
    }

    public enum TimeBlock
    {
        Morning,
        Afternoon,
        Night
    }

    public enum TrafficLightPhase
    {
        Red,
        Yellow,
        Green
    }
}
