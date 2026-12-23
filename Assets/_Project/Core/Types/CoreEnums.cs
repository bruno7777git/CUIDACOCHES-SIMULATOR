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

    public enum NeedType
    {
        Health,
        Stamina,
        Energy,
        Hunger,
        Thirst,
        Bladder,
        Bowel
    }

    public enum AddictionAxis
    {
        None,
        Nicotine,
        Alcohol,
        Substances
    }

    public enum ItemCategory
    {
        Food,
        Drink,
        Vice,
        Gear,
        Weapon,
        Vehicle,
        CampUpgrade
    }

    public enum GearSlot
    {
        None,
        Vest,
        Flashlight,
        Rag,
        Coat,
        FaceMask
    }

    public enum TentState
    {
        Pitched,
        Damaged,
        Confiscated,
        None
    }
}
