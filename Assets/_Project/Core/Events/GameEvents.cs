using UnityEngine;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Core.Events
{
    public readonly struct ParkingCompletedEvent
    {
        public readonly string ZoneId;
        public readonly ParkingGrade Grade;
        public readonly int TipAmount;
        public readonly int XpAwarded;
        public readonly bool IsIllegalZone;
        public readonly bool RefusedPayment;
        public readonly bool VestBonusApplied;
        public readonly float SkillTipMultiplier;
        public readonly float EventTipMultiplier;

        public ParkingCompletedEvent(
            string zoneId,
            ParkingGrade grade,
            int tipAmount,
            int xpAwarded,
            bool isIllegalZone,
            bool refusedPayment = false,
            bool vestBonusApplied = false,
            float skillTipMultiplier = 1f,
            float eventTipMultiplier = 1f)
        {
            ZoneId = zoneId;
            Grade = grade;
            TipAmount = tipAmount;
            XpAwarded = xpAwarded;
            IsIllegalZone = isIllegalZone;
            RefusedPayment = refusedPayment;
            VestBonusApplied = vestBonusApplied;
            SkillTipMultiplier = skillTipMultiplier;
            EventTipMultiplier = eventTipMultiplier;
        }
    }

    public readonly struct PhoneMessagesRestoredEvent
    {
        public readonly int UnreadCount;

        public PhoneMessagesRestoredEvent(int unreadCount)
        {
            UnreadCount = unreadCount;
        }
    }

    public readonly struct MoneyChangedEvent
    {
        public readonly int NewBalance;
        public readonly int Delta;
        public readonly TransactionSource Source;

        public MoneyChangedEvent(int newBalance, int delta, TransactionSource source)
        {
            NewBalance = newBalance;
            Delta = delta;
            Source = source;
        }
    }

    public readonly struct CrimeCommittedEvent
    {
        public readonly CrimeType CrimeType;
        public readonly Vector3 Position;
        public readonly string CulpritId;
        public readonly float VisibilityRadius;
        public readonly bool CulpritMasked;

        public CrimeCommittedEvent(CrimeType crimeType, Vector3 position, string culpritId, float visibilityRadius, bool culpritMasked = false)
        {
            CrimeType = crimeType;
            Position = position;
            CulpritId = culpritId;
            VisibilityRadius = visibilityRadius;
            CulpritMasked = culpritMasked;
        }
    }

    public readonly struct InteractionPromptEvent
    {
        public readonly bool Visible;
        public readonly string TableName;
        public readonly string EntryKey;
        public readonly string KeyHint;

        public InteractionPromptEvent(bool visible, string tableName, string entryKey, string keyHint)
        {
            Visible = visible;
            TableName = tableName;
            EntryKey = entryKey;
            KeyHint = keyHint;
        }
    }

    public readonly struct DriverBarkEvent
    {
        public readonly Vector3 WorldPosition;
        public readonly string TableName;
        public readonly string EntryKey;
        public readonly float DurationSeconds;

        public DriverBarkEvent(Vector3 worldPosition, string tableName, string entryKey, float durationSeconds = 2.5f)
        {
            WorldPosition = worldPosition;
            TableName = tableName;
            EntryKey = entryKey;
            DurationSeconds = durationSeconds;
        }
    }

    public readonly struct PauseToggledEvent
    {
        public readonly bool IsPaused;

        public PauseToggledEvent(bool isPaused)
        {
            IsPaused = isPaused;
        }
    }

    public readonly struct TrafficLightChangedEvent
    {
        public readonly string IntersectionId;
        public readonly TrafficLightPhase Phase;
        public readonly float DurationSeconds;

        public TrafficLightChangedEvent(string intersectionId, TrafficLightPhase phase, float durationSeconds)
        {
            IntersectionId = intersectionId;
            Phase = phase;
            DurationSeconds = durationSeconds;
        }
    }

    public readonly struct ValetStartedEvent
    {
        public readonly string CarId;
        public readonly int BaseTip;

        public ValetStartedEvent(string carId, int baseTip)
        {
            CarId = carId;
            BaseTip = baseTip;
        }
    }

    public readonly struct ValetCompletedEvent
    {
        public readonly string CarId;
        public readonly ParkingGrade Grade;
        public readonly int TipAmount;
        public readonly int XpAwarded;
        public readonly bool CaughtStealing;

        public ValetCompletedEvent(string carId, ParkingGrade grade, int tipAmount, int xpAwarded, bool caughtStealing)
        {
            CarId = carId;
            Grade = grade;
            TipAmount = tipAmount;
            XpAwarded = xpAwarded;
            CaughtStealing = caughtStealing;
        }
    }

    public readonly struct WindshieldCleanedEvent
    {
        public readonly string CarId;
        public readonly int TipAmount;
        public readonly bool WasInsulted;
        public readonly bool AtTrafficLight;

        public WindshieldCleanedEvent(string carId, int tipAmount, bool wasInsulted, bool atTrafficLight)
        {
            CarId = carId;
            TipAmount = tipAmount;
            WasInsulted = wasInsulted;
            AtTrafficLight = atTrafficLight;
        }
    }

    public readonly struct CarScratchedEvent
    {
        public readonly string CarId;
        public readonly Vector3 Position;

        public CarScratchedEvent(string carId, Vector3 position)
        {
            CarId = carId;
            Position = position;
        }
    }

    public readonly struct SurvivalUpdatedEvent
    {
        public readonly float Health;
        public readonly float Stamina;
        public readonly float Energy;
        public readonly float Hunger;
        public readonly float Thirst;
        public readonly float Bladder;
        public readonly float Bowel;
        public readonly float MaxCraving;

        public SurvivalUpdatedEvent(float health, float stamina, float energy, float hunger, float thirst, float bladder, float bowel, float maxCraving)
        {
            Health = health;
            Stamina = stamina;
            Energy = energy;
            Hunger = hunger;
            Thirst = thirst;
            Bladder = bladder;
            Bowel = bowel;
            MaxCraving = maxCraving;
        }
    }

    public readonly struct ExcretionPerformedEvent
    {
        public readonly bool IsPoop;
        public readonly Vector3 Position;
        public readonly bool InPublicView;

        public ExcretionPerformedEvent(bool isPoop, Vector3 position, bool inPublicView)
        {
            IsPoop = isPoop;
            Position = position;
            InPublicView = inPublicView;
        }
    }

    public readonly struct PlayerSleptEvent
    {
        public readonly int DayNumber;
        public readonly float EnergyRecovered;
        public readonly bool UsedCardboard;

        public PlayerSleptEvent(int dayNumber, float energyRecovered, bool usedCardboard)
        {
            DayNumber = dayNumber;
            EnergyRecovered = energyRecovered;
            UsedCardboard = usedCardboard;
        }
    }

    public readonly struct InventoryChangedEvent
    {
        public readonly int OccupiedSlots;
        public readonly int TotalSlots;

        public InventoryChangedEvent(int occupiedSlots, int totalSlots)
        {
            OccupiedSlots = occupiedSlots;
            TotalSlots = totalSlots;
        }
    }

    public readonly struct ShopToggledEvent
    {
        public readonly bool IsOpen;
        public readonly string ShopId;

        public ShopToggledEvent(bool isOpen, string shopId)
        {
            IsOpen = isOpen;
            ShopId = shopId;
        }
    }

    public readonly struct StatusEffectsChangedEvent
    {
        public readonly int ActiveCount;
        public readonly bool HasHangover;
        public readonly bool HasWithdrawal;
        public readonly bool HasSmell;

        public StatusEffectsChangedEvent(int activeCount, bool hasHangover, bool hasWithdrawal, bool hasSmell)
        {
            ActiveCount = activeCount;
            HasHangover = hasHangover;
            HasWithdrawal = hasWithdrawal;
            HasSmell = hasSmell;
        }
    }

    public readonly struct PlayerArrestedEvent
    {
        public readonly int FineAmount;
        public readonly int ConfiscatedCount;
        public readonly int HoursLost;
        public readonly ArrestReason Reason;

        public PlayerArrestedEvent(int fineAmount, int confiscatedCount, int hoursLost, ArrestReason reason = ArrestReason.WitnessedCrime)
        {
            FineAmount = fineAmount;
            ConfiscatedCount = confiscatedCount;
            HoursLost = hoursLost;
            Reason = reason;
        }
    }

    public readonly struct PlayerKnockedOutEvent
    {
        public readonly string AttackerId;
        public readonly int StolenCash;
        public readonly int StolenItemsCount;

        public PlayerKnockedOutEvent(string attackerId, int stolenCash, int stolenItemsCount)
        {
            AttackerId = attackerId;
            StolenCash = stolenCash;
            StolenItemsCount = stolenItemsCount;
        }
    }

    public readonly struct StreetZoneOwnerChangedEvent
    {
        public readonly string ZoneId;
        public readonly string PreviousOwnerId;
        public readonly string NewOwnerId;

        public StreetZoneOwnerChangedEvent(string zoneId, string previousOwnerId, string newOwnerId)
        {
            ZoneId = zoneId;
            PreviousOwnerId = previousOwnerId;
            NewOwnerId = newOwnerId;
        }
    }

    public readonly struct PoliceAlertChangedEvent
    {
        public readonly bool IsAlerted;
        public readonly int WantedLevel;
        public readonly bool IsSearching;

        public PoliceAlertChangedEvent(bool isAlerted, int wantedLevel, bool isSearching)
        {
            IsAlerted = isAlerted;
            WantedLevel = wantedLevel;
            IsSearching = isSearching;
        }
    }

    public readonly struct TentThreatenedEvent
    {
        public readonly Vector3 TentPosition;
        public readonly string AttackerId;
        public readonly int StolenCash;

        public TentThreatenedEvent(Vector3 tentPosition, string attackerId, int stolenCash = 0)
        {
            TentPosition = tentPosition;
            AttackerId = attackerId;
            StolenCash = stolenCash;
        }
    }

    public readonly struct NpcDamagedEvent
    {
        public readonly string NpcId;
        public readonly NpcRole Role;
        public readonly float Damage;
        public readonly bool KnockedOut;
        public readonly string AttackerId;

        public NpcDamagedEvent(string npcId, NpcRole role, float damage, bool knockedOut, string attackerId)
        {
            NpcId = npcId;
            Role = role;
            Damage = damage;
            KnockedOut = knockedOut;
            AttackerId = attackerId;
        }
    }

    public readonly struct SocialShareEvent
    {
        public readonly string NpcId;
        public readonly int NewRelationshipScore;
        public readonly CuidacochesRelationTier NewTier;

        public SocialShareEvent(string npcId, int newRelationshipScore, CuidacochesRelationTier newTier)
        {
            NpcId = npcId;
            NewRelationshipScore = newRelationshipScore;
            NewTier = newTier;
        }
    }

    public readonly struct TimeBlockChangedEvent
    {
        public readonly int DayNumber;
        public readonly TimeBlock TimeBlock;

        public TimeBlockChangedEvent(int dayNumber, TimeBlock timeBlock)
        {
            DayNumber = dayNumber;
            TimeBlock = timeBlock;
        }
    }

    public readonly struct WeatherChangedEvent
    {
        public readonly WeatherType WeatherType;

        public WeatherChangedEvent(WeatherType weatherType)
        {
            WeatherType = weatherType;
        }
    }

    public readonly struct CityEventStartedEvent
    {
        public readonly string EventId;
        public readonly string ZoneId;

        public CityEventStartedEvent(string eventId, string zoneId)
        {
            EventId = eventId;
            ZoneId = zoneId;
        }
    }

    public readonly struct CityEventEndedEvent
    {
        public readonly string EventId;
        public readonly string ZoneId;

        public CityEventEndedEvent(string eventId, string zoneId)
        {
            EventId = eventId;
            ZoneId = zoneId;
        }
    }

    public readonly struct StoreRobberyResolvedEvent
    {
        public readonly StoreRobberyAction Action;
        public readonly bool CommittedCrime;
        public readonly int CashGained;
        public readonly bool ShopDiscountGranted;

        public StoreRobberyResolvedEvent(StoreRobberyAction action, bool committedCrime, int cashGained, bool shopDiscountGranted)
        {
            Action = action;
            CommittedCrime = committedCrime;
            CashGained = cashGained;
            ShopDiscountGranted = shopDiscountGranted;
        }
    }

    public readonly struct PoorVehicleStateEvent
    {
        public readonly string VehicleId;
        public readonly PoorVehicleType VehicleType;
        public readonly float Fuel01;
        public readonly string ToastKey;

        public PoorVehicleStateEvent(string vehicleId, PoorVehicleType vehicleType, float fuel01, string toastKey = null)
        {
            VehicleId = vehicleId;
            VehicleType = vehicleType;
            Fuel01 = fuel01;
            ToastKey = toastKey;
        }
    }

    public readonly struct XpGainedEvent
    {
        public readonly int Amount;
        public readonly int CurrentXp;
        public readonly int Level;

        public XpGainedEvent(int amount, int currentXp, int level)
        {
            Amount = amount;
            CurrentXp = currentXp;
            Level = level;
        }
    }

    public readonly struct LevelUpEvent
    {
        public readonly int NewLevel;
        public readonly int SkillPoints;

        public LevelUpEvent(int newLevel, int skillPoints)
        {
            NewLevel = newLevel;
            SkillPoints = skillPoints;
        }
    }

    public readonly struct SkillUnlockedEvent
    {
        public readonly string SkillId;
        public readonly SkillBranch Branch;

        public SkillUnlockedEvent(string skillId, SkillBranch branch)
        {
            SkillId = skillId;
            Branch = branch;
        }
    }

    public readonly struct MilestoneCompletedEvent
    {
        public readonly string MilestoneId;
        public readonly string TitleKey;
        public readonly StartingTraitId UnlockedTrait;

        public MilestoneCompletedEvent(string milestoneId, string titleKey, StartingTraitId unlockedTrait)
        {
            MilestoneId = milestoneId;
            TitleKey = titleKey;
            UnlockedTrait = unlockedTrait;
        }
    }

    public readonly struct PhoneToggledEvent
    {
        public readonly bool IsOpen;
        public readonly PhoneAppTab ActiveTab;

        public PhoneToggledEvent(bool isOpen, PhoneAppTab activeTab)
        {
            IsOpen = isOpen;
            ActiveTab = activeTab;
        }
    }

    public readonly struct PhoneMessageReceivedEvent
    {
        public readonly string Sender;
        public readonly string MessageKey;

        public PhoneMessageReceivedEvent(string sender, string messageKey)
        {
            Sender = sender;
            MessageKey = messageKey;
        }
    }

    public readonly struct PlaySfxEvent
    {
        public readonly SfxCueId CueId;
        public readonly Vector3 Position;
        public readonly float Volume;

        public PlaySfxEvent(SfxCueId cueId, Vector3 position, float volume = 1f)
        {
            CueId = cueId;
            Position = position;
            Volume = volume;
        }
    }

    public readonly struct HotbarSelectionChangedEvent
    {
        public readonly int SelectedSlotIndex;
        public readonly string ItemId;

        public HotbarSelectionChangedEvent(int selectedSlotIndex, string itemId)
        {
            SelectedSlotIndex = selectedSlotIndex;
            ItemId = itemId;
        }
    }

    public readonly struct EquipmentChangedEvent
    {
        public readonly GearSlot Slot;
        public readonly string ItemId;
        public readonly bool Equipped;

        public EquipmentChangedEvent(GearSlot slot, string itemId, bool equipped)
        {
            Slot = slot;
            ItemId = itemId;
            Equipped = equipped;
        }
    }

    public readonly struct ItemSoldEvent
    {
        public readonly string ShopId;
        public readonly string ItemId;
        public readonly int Quantity;
        public readonly int TotalRevenue;

        public ItemSoldEvent(string shopId, string itemId, int quantity, int totalRevenue)
        {
            ShopId = shopId;
            ItemId = itemId;
            Quantity = quantity;
            TotalRevenue = totalRevenue;
        }
    }

    public readonly struct NeighborhoodEnteredEvent
    {
        public readonly string NeighborhoodId;

        public NeighborhoodEnteredEvent(string neighborhoodId)
        {
            NeighborhoodId = neighborhoodId;
        }
    }

    public readonly struct CarTheftAttemptStartedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly Vector3 Position;
        public readonly float DurationSeconds;

        public CarTheftAttemptStartedEvent(string carId, string zoneId, Vector3 position, float durationSeconds)
        {
            CarId = carId;
            ZoneId = zoneId;
            Position = position;
            DurationSeconds = durationSeconds;
        }
    }

    public readonly struct CarTheftAttemptResolvedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly bool PreventedByPlayer;
        public readonly bool PreventedByWorker;

        public CarTheftAttemptResolvedEvent(string carId, string zoneId, bool preventedByPlayer, bool preventedByWorker)
        {
            CarId = carId;
            ZoneId = zoneId;
            PreventedByPlayer = preventedByPlayer;
            PreventedByWorker = preventedByWorker;
        }
    }

    public readonly struct ZonePurchasedEvent
    {
        public readonly string ZoneId;
        public readonly int PricePaid;

        public ZonePurchasedEvent(string zoneId, int pricePaid)
        {
            ZoneId = zoneId;
            PricePaid = pricePaid;
        }
    }

    public readonly struct TerritoryInvasionStartedEvent
    {
        public readonly string ZoneId;
        public readonly string InvaderId;
        public readonly float DefenseWindowSeconds;

        public TerritoryInvasionStartedEvent(string zoneId, string invaderId, float defenseWindowSeconds)
        {
            ZoneId = zoneId;
            InvaderId = invaderId;
            DefenseWindowSeconds = defenseWindowSeconds;
        }
    }

    public readonly struct TerritoryInvasionResolvedEvent
    {
        public readonly string ZoneId;
        public readonly bool Defended;
        public readonly string NewOwnerId;

        public TerritoryInvasionResolvedEvent(string zoneId, bool defended, string newOwnerId)
        {
            ZoneId = zoneId;
            Defended = defended;
            NewOwnerId = newOwnerId;
        }
    }

    public readonly struct WorkerHiredEvent
    {
        public readonly string WorkerId;
        public readonly string AssignedZoneId;

        public WorkerHiredEvent(string workerId, string assignedZoneId)
        {
            WorkerId = workerId;
            AssignedZoneId = assignedZoneId;
        }
    }

    public readonly struct WorkerFiredEvent
    {
        public readonly string WorkerId;
        public readonly string ZoneId;

        public WorkerFiredEvent(string workerId, string zoneId)
        {
            WorkerId = workerId;
            ZoneId = zoneId;
        }
    }

    public readonly struct WorkerCollectedEvent
    {
        public readonly string WorkerId;
        public readonly int DeclaredPaid;
        public readonly int SkimmedRecovered;

        public WorkerCollectedEvent(string workerId, int declaredPaid, int skimmedRecovered)
        {
            WorkerId = workerId;
            DeclaredPaid = declaredPaid;
            SkimmedRecovered = skimmedRecovered;
        }
    }

    public readonly struct WorkerSlackDetectedEvent
    {
        public readonly string WorkerId;
        public readonly string ZoneId;

        public WorkerSlackDetectedEvent(string workerId, string zoneId)
        {
            WorkerId = workerId;
            ZoneId = zoneId;
        }
    }

    public readonly struct CarLootedEvent
    {
        public readonly string CarId;
        public readonly bool LootedGlovebox;
        public readonly bool LootedRadio;
        public readonly int CashFound;

        public CarLootedEvent(string carId, bool lootedGlovebox, bool lootedRadio, int cashFound)
        {
            CarId = carId;
            LootedGlovebox = lootedGlovebox;
            LootedRadio = lootedRadio;
            CashFound = cashFound;
        }
    }

    public readonly struct PedestrianMuggedEvent
    {
        public readonly string NpcId;
        public readonly MuggingOutcome Outcome;
        public readonly int CashTaken;

        public PedestrianMuggedEvent(string npcId, MuggingOutcome outcome, int cashTaken)
        {
            NpcId = npcId;
            Outcome = outcome;
            CashTaken = cashTaken;
        }
    }

    public readonly struct PlayerMarkedStateChangedEvent
    {
        public readonly int WantedStars;
        public readonly bool IsMasked;

        public PlayerMarkedStateChangedEvent(int wantedStars, bool isMasked)
        {
            WantedStars = wantedStars;
            IsMasked = isMasked;
        }
    }

    public readonly struct PrisonEnteredEvent
    {
        public readonly ArrestReason Reason;
        public readonly int BailCost;
        public readonly float SentenceSeconds;

        public PrisonEnteredEvent(ArrestReason reason, int bailCost, float sentenceSeconds)
        {
            Reason = reason;
            BailCost = bailCost;
            SentenceSeconds = sentenceSeconds;
        }
    }

    public readonly struct PrisonExitedEvent
    {
        public readonly PrisonExitMethod Method;
        public readonly int PaidAmount;
        public readonly int HoursLost;
        public readonly int WantedStarsOnExit;

        public PrisonExitedEvent(PrisonExitMethod method, int paidAmount, int hoursLost, int wantedStarsOnExit)
        {
            Method = method;
            PaidAmount = paidAmount;
            HoursLost = hoursLost;
            WantedStarsOnExit = wantedStarsOnExit;
        }
    }

    public readonly struct GamblingRoundResolvedEvent
    {
        public readonly string GameId;
        public readonly int BetAmount;
        public readonly int PayoutAmount;

        public GamblingRoundResolvedEvent(string gameId, int betAmount, int payoutAmount)
        {
            GameId = gameId;
            BetAmount = betAmount;
            PayoutAmount = payoutAmount;
        }
    }

    public readonly struct VehicleClampedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly Vector3 Position;
        public readonly float WarningWindowSeconds;
        public readonly bool IsActiveClamp;

        public VehicleClampedEvent(string carId, string zoneId, Vector3 position, float warningWindowSeconds, bool isActiveClamp)
        {
            CarId = carId;
            ZoneId = zoneId;
            Position = position;
            WarningWindowSeconds = warningWindowSeconds;
            IsActiveClamp = isActiveClamp;
        }
    }

    public readonly struct ClampRemovedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly string ResolutionMethod;
        public readonly string DroppedItemId;
        public readonly bool WasWitnessed;

        public ClampRemovedEvent(string carId, string zoneId, string resolutionMethod, string droppedItemId, bool wasWitnessed)
        {
            CarId = carId;
            ZoneId = zoneId;
            ResolutionMethod = resolutionMethod;
            DroppedItemId = droppedItemId;
            WasWitnessed = wasWitnessed;
        }
    }

    public readonly struct BribeResolvedEvent
    {
        public readonly string ZoneId;
        public readonly string Outcome;
        public readonly int CashPaid;
        public readonly int ItemValuePaid;
        public readonly int StarsAtNegotiation;
        public readonly bool ProtectionGranted;

        public BribeResolvedEvent(string zoneId, string outcome, int cashPaid, int itemValuePaid, int starsAtNegotiation, bool protectionGranted)
        {
            ZoneId = zoneId;
            Outcome = outcome;
            CashPaid = cashPaid;
            ItemValuePaid = itemValuePaid;
            StarsAtNegotiation = starsAtNegotiation;
            ProtectionGranted = protectionGranted;
        }
    }

    public readonly struct PoliceTipoffReceivedEvent
    {
        public readonly string ZoneId;
        public readonly string EventId;
        public readonly int TrustLevel;
        public readonly bool ViaProtectionLedger;

        public PoliceTipoffReceivedEvent(string zoneId, string eventId, int trustLevel, bool viaProtectionLedger)
        {
            ZoneId = zoneId;
            EventId = eventId;
            TrustLevel = trustLevel;
            ViaProtectionLedger = viaProtectionLedger;
        }
    }

    public readonly struct StreetJobUpdatedEvent
    {
        public readonly string JobId;
        public readonly string ContactId;
        public readonly int CurrentProgress;
        public readonly int TargetCount;
        public readonly string Status;

        public StreetJobUpdatedEvent(string jobId, string contactId, int currentProgress, int targetCount, string status)
        {
            JobId = jobId;
            ContactId = contactId;
            CurrentProgress = currentProgress;
            TargetCount = targetCount;
            Status = status;
        }
    }

    public readonly struct StreetJobCompletedEvent
    {
        public readonly string JobId;
        public readonly string ContactId;
        public readonly int CashReward;
        public readonly int XpReward;
        public readonly int NewContactTrust;

        public StreetJobCompletedEvent(string jobId, string contactId, int cashReward, int xpReward, int newContactTrust)
        {
            JobId = jobId;
            ContactId = contactId;
            CashReward = cashReward;
            XpReward = xpReward;
            NewContactTrust = newContactTrust;
        }
    }

    public readonly struct ParkingTipCollectedEvent
    {
        public readonly string ZoneId;
        public readonly string CarId;
        public readonly int TipAmount;
        public readonly bool WasDefended;
        public readonly bool IsIllegalZone;

        public ParkingTipCollectedEvent(string zoneId, string carId, int tipAmount, bool wasDefended, bool isIllegalZone = false)
        {
            ZoneId = zoneId;
            CarId = carId;
            TipAmount = tipAmount;
            WasDefended = wasDefended;
            IsIllegalZone = isIllegalZone;
        }
    }

    public readonly struct CarExitCompletedEvent
    {
        public readonly string ZoneId;
        public readonly string CarId;
        public readonly bool Crashed;
        public readonly bool OfferedPayment;

        public CarExitCompletedEvent(string zoneId, string carId, bool crashed, bool offeredPayment)
        {
            ZoneId = zoneId;
            CarId = carId;
            Crashed = crashed;
            OfferedPayment = offeredPayment;
        }
    }
}
