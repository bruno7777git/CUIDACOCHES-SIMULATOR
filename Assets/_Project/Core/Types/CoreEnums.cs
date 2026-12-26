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
        CarTheft,
        Mugging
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
        Gambling,
        FenceSale,
        ZonePurchase,
        WorkerIncome,
        PrisonBail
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
        CampUpgrade,
        StolenLoot,
        Tool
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

    public enum NpcRole
    {
        Pedestrian,
        Police,
        Cuidacoches,
        Shopkeeper,
        Homeless,
        CarThief,
        ZoneLeader,
        PrisonGuard,
        Inmate
    }

    public enum ZoneAcquisitionMode
    {
        Free,
        ViolentLeader,
        CashPurchase
    }

    public enum WorkerPersonality
    {
        Reliable,
        Slacker,
        Skimmer,
        Tough
    }

    public enum WorkerWorkState
    {
        Working,
        Slacking,
        Defending,
        Idle
    }

    public enum MuggingOutcome
    {
        Surrendered,
        FoughtBack,
        Fled
    }

    public enum PrisonExitMethod
    {
        Bail,
        ServeSentence,
        Escape,
        Snitch
    }

    public enum NpcBrainState
    {
        Idle,
        Patrol,
        WorkStreet,
        ReactToPlayer,
        InvestigateCrime,
        Chase,
        Combat,
        Flee,
        Hangout,
        KnockedOut
    }

    public enum CuidacochesRelationTier
    {
        Rival,
        Neutral,
        Friend
    }

    public enum CrimeSeverity
    {
        Low,
        Medium,
        High,
        Critical
    }

    public enum ArrestReason
    {
        WitnessedCrime,
        FriskContraband,
        FledFrisk,
        PoliceCombatKo
    }

    public enum WeatherType
    {
        Clear,
        Heatwave,
        Cold,
        Rain,
        Snow
    }

    public enum CityEventKind
    {
        Scheduled,
        Emergent
    }

    public enum PoorVehicleType
    {
        ShoppingCart,
        Skateboard,
        Bike,
        Moped
    }

    public enum StoreRobberyAction
    {
        Ignored,
        LootGrabbed,
        RobberStopped
    }

    public enum SkillBranch
    {
        LaburoYChamuyo,
        CalleYPinas,
        SupervivenciaYVicio
    }

    public enum StartingTraitId
    {
        None,
        FunctionalAlcoholic,
        ExBoxer,
        NoTentHardMode
    }

    public enum PhoneAppTab
    {
        Messages,
        Map,
        Skills,
        Stats,
        Crew
    }

    public enum SfxCueId
    {
        None,
        Punch,
        Thump,
        BrakeScreech,
        CarCrash,
        Scrape,
        Coin,
        LighterFlick,
        BottleOpen,
        Pee,
        Poop,
        PhoneBuzz,
        LevelUp,
        ClothWipe,
        CarHorn,
        PoliceSiren,
        CashRegister
    }
}
