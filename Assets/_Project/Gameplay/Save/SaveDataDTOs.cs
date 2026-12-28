using System;
using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Save
{
    [Serializable]
    public struct SavedItemStack
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public struct SavedNpcRelationship
    {
        public string npcId;
        public int relationshipScore;
    }

    [Serializable]
    public struct SavedZoneOwner
    {
        public string zoneId;
        public string ownerId;
        public float streetReputation;
    }

    [Serializable]
    public struct SavedActiveStatusEffect
    {
        public string effectId;
        public float remainingSeconds;
    }

    [Serializable]
    public struct SavedActiveCityEvent
    {
        public string eventId;
        public float remainingGameHours;
    }

    [Serializable]
    public struct SavedActiveStreetJob
    {
        public string jobId;
        public int progress;
        public int blocksRemaining;
        public int assignedDay;
        public TimeBlock assignedBlock;
    }

    [Serializable]
    public struct SavedMilestoneProgress
    {
        public string milestoneId;
        public int progress;
    }

    [Serializable]
    public struct SavedPhoneMessage
    {
        public string sender;
        public string messageKey;
        public bool isRead;
    }

    [Serializable]
    public struct SavedContactTrust
    {
        public string contactId;
        public int trustValue;
    }

    [Serializable]
    public struct SavedZoneProtection
    {
        public string zoneId;
        public int blocksRemaining;
        public int lastPaidAmount;
    }

    [Serializable]
    public sealed class SavedPoorVehicle
    {
        public string vehicleId;
        public PoorVehicleType vehicleType;
        public float posX;
        public float posY;
        public float posZ;
        public float fuel01 = 1f;
        public List<SavedItemStack> trunkItems = new List<SavedItemStack>();
    }

    [Serializable]
    public sealed class SavedHiredWorker
    {
        public string workerId;
        public string assignedZoneId;
        public WorkerPersonality personality;
        public int declaredCash;
        public int skimmedCash;
        public int loyalty;
        public float slackingSuppressedUntilHour;
    }

    [Serializable]
    public sealed class GameSaveData
    {
        public int saveVersion = 2;
        public int dayNumber = 1;
        public int walletCash = 0;
        public int tentStoredCash = 0;
        public TentState tentState = TentState.Pitched;
        public float currentHour = 7f;
        public TimeBlock timeBlock = TimeBlock.Morning;
        public WeatherType weatherType = WeatherType.Clear;

        public float health = 100f;
        public float stamina = 100f;
        public float energy = 100f;
        public float hunger = 100f;
        public float thirst = 100f;
        public float bladder = 0f;
        public float bowel = 0f;

        public float nicotineAddiction = 1.0f;
        public float alcoholAddiction = 1.0f;
        public float substancesAddiction = 0.0f;
        public float nicotineCraving = 25f;
        public float alcoholCraving = 20f;
        public float substancesCraving = 0f;

        public int level = 1;
        public int xp = 0;
        public int skillPoints = 0;
        public List<string> unlockedSkillIds = new List<string>();
        public List<string> completedMilestoneIds = new List<string>();
        public StartingTraitId startingTrait = StartingTraitId.None;

        public List<SavedItemStack> inventoryItems = new List<SavedItemStack>();
        public List<SavedItemStack> tentStashItems = new List<SavedItemStack>();
        public List<SavedNpcRelationship> npcRelationships = new List<SavedNpcRelationship>();
        public List<SavedZoneOwner> zoneOwners = new List<SavedZoneOwner>();
        public List<SavedPoorVehicle> ownedVehicles = new List<SavedPoorVehicle>();

        // Save v2 — Phase 2 (Hito 7+)
        public int wantedStars = 0;
        public string equippedMaskItemId = "";
        public int activeWeaponHotbarIndex = -1;
        public List<string> equippedGearIds = new List<string>();
        public List<SavedHiredWorker> hiredWorkers = new List<SavedHiredWorker>();
        public int totalGamblingNetProfit = 0;
        public int timesArrested = 0;
        public int carsSavedCount = 0;
        public int carsLootedCount = 0;
        public List<string> purchasedZoneIds = new List<string>();
        public List<SavedContactTrust> contactTrusts = new List<SavedContactTrust>();
        public List<SavedZoneProtection> zoneProtections = new List<SavedZoneProtection>();

        // Save v2 — persistencia ampliada (compatible con saves previos: los campos faltantes toman estos defaults)
        public bool hasPlayerPosition = false;
        public float playerPosX = 0f;
        public float playerPosY = 0f;
        public float playerPosZ = 0f;
        public float playerRotY = 0f;
        public bool tentHasExtraStash = false;
        public bool tentHasPadlock = false;
        public bool tentHasMattress = false;
        public List<SavedActiveStatusEffect> activeStatusEffects = new List<SavedActiveStatusEffect>();
        public List<SavedActiveCityEvent> activeCityEvents = new List<SavedActiveCityEvent>();
        public List<SavedActiveStreetJob> activeStreetJobs = new List<SavedActiveStreetJob>();
        public List<SavedMilestoneProgress> milestoneProgress = new List<SavedMilestoneProgress>();
        public int streetJobsCompletedCount = 0;
        public int streetJobsExpiredCount = 0;
        public List<SavedPhoneMessage> phoneMessages = new List<SavedPhoneMessage>();
    }
}
