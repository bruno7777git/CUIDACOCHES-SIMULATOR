using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Progression
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class ProgressionRuntime : MonoBehaviour
    {
        [SerializeField] private ProgressionConfigSO config;
        [SerializeField] private SkillNodeSO[] skillNodes;
        [SerializeField] private MilestoneSO[] milestoneDefinitions;
        [SerializeField] private ParkingDispatchController parkingDispatch;
        [SerializeField] private SurvivalRuntime survivalRuntime;

        private bool _subscribed;
        private bool _wasPoliceAlerted;
        private bool _arrestedDuringAlert;
        private int _matchDayEarnings;
        private readonly HashSet<string> _activeCityEvents = new HashSet<string>();
        private readonly HashSet<string> _participatedCityEvents = new HashSet<string>();

        public static ProgressionRuntime Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
        public static float GlobalTipMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.TipMultiplier : 1f;
        public static float GlobalMeleeDamageMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.MeleeDamageMultiplier : 1f;
        public static float GlobalMoveSpeedMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.MoveSpeedMultiplier : 1f;
        public static float GlobalStealthDetectionMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.StealthDetectionMultiplier : 1f;
        public static float GlobalLossReduction => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.LossReduction : 0f;
        public static float GlobalWindshieldScrubMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.WindshieldScrubMultiplier : 1f;
        public static float GlobalWindshieldInsultMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.WindshieldInsultMultiplier : 1f;
        public static float GlobalFoodPoisonMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.FoodPoisonMultiplier : 1f;

        public ProgressionState State { get; private set; }
        public SkillTreeState SkillTree { get; private set; }
        public MilestoneTracker Milestones { get; private set; }

        public static int ApplyTipModifiers(int baseTip)
        {
            if (baseTip <= 0) return 0;
            float mult = GlobalTipMultiplier * Cuidacoches.Gameplay.World.CityEventSystem.GlobalTipMultiplier;
            return Mathf.Max(1, Mathf.RoundToInt(baseTip * mult));
        }

        private void Awake()
        {
            Instance = this;
            EnsureState();
            EnsureSkillTree();
            EnsureMilestones();
        }

        private void OnEnable()
        {
            Instance = this;
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Configure(
            ProgressionConfigSO cfg,
            SkillNodeSO[] nodes = null,
            ParkingDispatchController dispatch = null,
            MilestoneSO[] milestoneDefs = null)
        {
            config = cfg;
            if (nodes != null) skillNodes = nodes;
            if (dispatch != null) parkingDispatch = dispatch;
            if (milestoneDefs != null) milestoneDefinitions = milestoneDefs;
            Instance = this;
            State = new ProgressionState(config);
            SkillTree = new SkillTreeState(State, skillNodes ?? new SkillNodeSO[0]);
            Milestones = new MilestoneTracker(milestoneDefinitions ?? new MilestoneSO[0]);
            SubscribeEvents();
            ApplySkillEffects();
        }

        private void EnsureState()
        {
            if (State == null) State = new ProgressionState(config);
        }

        private void EnsureSkillTree()
        {
            if (SkillTree == null) SkillTree = new SkillTreeState(State, skillNodes ?? new SkillNodeSO[0]);
        }

        private void EnsureMilestones()
        {
            if (Milestones == null) Milestones = new MilestoneTracker(milestoneDefinitions ?? new MilestoneSO[0]);
        }

        public bool TryUnlockSkill(string skillId)
        {
            EnsureState();
            EnsureSkillTree();
            bool unlocked = SkillTree.TryUnlock(skillId);
            if (unlocked) ApplySkillEffects();
            return unlocked;
        }

        public void ReportMilestoneProgress(string milestoneId, int value)
        {
            EnsureMilestones();
            Milestones.SetProgress(milestoneId, value);
        }

        public void RestoreProgress(
            int level,
            int xp,
            int skillPoints,
            IEnumerable<string> unlockedSkillIds,
            IEnumerable<string> completedMilestoneIds = null,
            IEnumerable<KeyValuePair<string, int>> milestoneProgress = null)
        {
            RestoreProgressInternal(level, xp, skillPoints, unlockedSkillIds, completedMilestoneIds, milestoneProgress, grantMaxHealthIncrease: true);
        }

        /// <summary>
        /// Restaura progreso al cargar una partida: recalcula MaxHealth pero no otorga vida extra
        /// (el clamp evita que "Continuar" cure al jugador, E16).
        /// </summary>
        public void RestoreProgressForLoad(
            int level,
            int xp,
            int skillPoints,
            IEnumerable<string> unlockedSkillIds,
            IEnumerable<string> completedMilestoneIds = null,
            IEnumerable<KeyValuePair<string, int>> milestoneProgress = null)
        {
            RestoreProgressInternal(level, xp, skillPoints, unlockedSkillIds, completedMilestoneIds, milestoneProgress, grantMaxHealthIncrease: false);
        }

        private void RestoreProgressInternal(
            int level,
            int xp,
            int skillPoints,
            IEnumerable<string> unlockedSkillIds,
            IEnumerable<string> completedMilestoneIds,
            IEnumerable<KeyValuePair<string, int>> milestoneProgress,
            bool grantMaxHealthIncrease)
        {
            EnsureState();
            State.SetRaw(level, xp, skillPoints);
            EnsureSkillTree();
            SkillTree.RestoreUnlocked(unlockedSkillIds);
            if (completedMilestoneIds != null)
            {
                EnsureMilestones();
                Milestones.RestoreCompleted(completedMilestoneIds);
                if (milestoneProgress != null)
                {
                    Milestones.RestoreProgress(milestoneProgress);
                }
                _matchDayEarnings = Milestones.GetProgress("milestone_match_day_5000");
            }
            else if (milestoneProgress != null)
            {
                EnsureMilestones();
                Milestones.RestoreProgress(milestoneProgress);
                _matchDayEarnings = Milestones.GetProgress("milestone_match_day_5000");
            }
            ApplySkillEffects(grantMaxHealthIncrease);
        }

        private void ApplySkillEffects()
        {
            ApplySkillEffects(grantMaxHealthIncrease: true);
        }

        private void ApplySkillEffects(bool grantMaxHealthIncrease)
        {
            EnsureState();
            EnsureSkillTree();
            if (parkingDispatch != null)
            {
                parkingDispatch.SetAutoParkUnlocked(SkillTree.Modifiers.AutoParkUnlocked);
            }
            if (survivalRuntime == null) survivalRuntime = FindAnyObjectByType<SurvivalRuntime>();
            if (survivalRuntime != null && survivalRuntime.Survival != null)
            {
                float targetMax = 100f + StartingTraitApplier.AppliedMaxHealthBonus + SkillTree.Modifiers.MaxHealthBonus;
                if (grantMaxHealthIncrease && targetMax > survivalRuntime.Survival.MaxHealth)
                {
                    float delta = targetMax - survivalRuntime.Survival.MaxHealth;
                    survivalRuntime.Survival.Health = Mathf.Min(targetMax, survivalRuntime.Survival.Health + delta);
                }
                else if (survivalRuntime.Survival.Health > targetMax)
                {
                    survivalRuntime.Survival.Health = targetMax;
                }
                survivalRuntime.Survival.MaxHealth = targetMax;
            }
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Subscribe<ValetCompletedEvent>(HandleValetCompleted);
            EventBus.Subscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Subscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Subscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Subscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<PoliceAlertChangedEvent>(HandlePoliceAlertChanged);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Subscribe<SocialShareEvent>(HandleSocialShare);
            EventBus.Subscribe<PoorVehicleStateEvent>(HandlePoorVehicleState);
            EventBus.Subscribe<MoneyChangedEvent>(HandleMoneyChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Unsubscribe<ValetCompletedEvent>(HandleValetCompleted);
            EventBus.Unsubscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Unsubscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Unsubscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<PoliceAlertChangedEvent>(HandlePoliceAlertChanged);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Unsubscribe<SocialShareEvent>(HandleSocialShare);
            EventBus.Unsubscribe<PoorVehicleStateEvent>(HandlePoorVehicleState);
            EventBus.Unsubscribe<MoneyChangedEvent>(HandleMoneyChanged);
        }

        public int AwardXp(int amount)
        {
            EnsureState();
            if (amount <= 0) return 0;
            int beforeLevel = State.Level;
            int pointsBefore = State.SkillPoints;
            int levelsGained = State.GainXp(amount);
            EventBus.Publish(new XpGainedEvent(amount, State.Xp, State.Level));
            for (int level = beforeLevel + 1; level <= State.Level; level++)
            {
                int acquired = level - beforeLevel;
                EventBus.Publish(new LevelUpEvent(level, pointsBefore + acquired));
            }
            return levelsGained;
        }

        private void HandleParkingCompleted(ParkingCompletedEvent evt)
        {
            int xp;
            switch (evt.Grade)
            {
                case ParkingGrade.Millimetric:
                    xp = config != null ? config.XpMillimetric : 25;
                    break;
                case ParkingGrade.Good:
                    xp = config != null ? config.XpGood : 12;
                    break;
                case ParkingGrade.Poor:
                    xp = config != null ? config.XpPoor : 3;
                    break;
                default:
                    xp = 0;
                    break;
            }
            AwardXp(xp);
        }

        private void HandleValetCompleted(ValetCompletedEvent evt)
        {
            if (evt.CaughtStealing || evt.Grade == ParkingGrade.Crashed) return;
            int xp = evt.XpAwarded > 0 ? evt.XpAwarded : (config != null ? config.XpValet : 40);
            AwardXp(xp);
        }

        private void HandleWindshieldCleaned(WindshieldCleanedEvent evt)
        {
            AwardXp(config != null ? config.XpWindshield : 15);
        }

        private void HandleCarScratched(CarScratchedEvent evt)
        {
            AwardXp(config != null ? config.XpCarScratch : 10);
        }

        private void HandleNpcDamaged(NpcDamagedEvent evt)
        {
            if (!evt.KnockedOut || evt.Role != NpcRole.Cuidacoches || evt.AttackerId != "Player") return;
            AwardXp(config != null ? config.XpRivalKo : 35);
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            if (string.IsNullOrEmpty(evt.EventId)) return;
            _activeCityEvents.Add(evt.EventId);
            _participatedCityEvents.Remove(evt.EventId);
        }

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            // E27: si el evento se inicio en esta sesion y el jugador no gano plata durante la ventana,
            // no corresponde otorgar XP. Los Ended sin Started previo (tests/eventos directos) conservan el comportamiento anterior.
            bool sawStart = !string.IsNullOrEmpty(evt.EventId) && _activeCityEvents.Remove(evt.EventId);
            bool participated = !string.IsNullOrEmpty(evt.EventId) && _participatedCityEvents.Remove(evt.EventId);
            if (sawStart && !participated) return;
            AwardXp(config != null ? config.XpCityEvent : 60);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            _matchDayEarnings = 0;
            EnsureMilestones();
            Milestones.SetProgress("milestone_survive_week", evt.DayNumber);
        }

        private void HandlePoliceAlertChanged(PoliceAlertChangedEvent evt)
        {
            if (evt.IsAlerted)
            {
                _wasPoliceAlerted = true;
                _arrestedDuringAlert = false;
            }
            else if (_wasPoliceAlerted)
            {
                _wasPoliceAlerted = false;
                if (!_arrestedDuringAlert)
                {
                    AwardXp(config != null ? config.XpEscapePolice : 30);
                }
                _arrestedDuringAlert = false;
            }
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            _arrestedDuringAlert = true;
        }

        private void HandleSocialShare(SocialShareEvent evt)
        {
            EnsureMilestones();
            var npcs = FindObjectsByType<Cuidacoches.Gameplay.AI.CuidacochesAI>();
            int friendCount = 0;
            for (int i = 0; i < npcs.Length; i++)
            {
                if (npcs[i] != null && npcs[i].Logic != null && npcs[i].Logic.RelationTier == CuidacochesRelationTier.Friend)
                {
                    friendCount++;
                }
            }
            if (friendCount == 0 && evt.NewTier == CuidacochesRelationTier.Friend) friendCount = 1;
            Milestones.SetProgress("milestone_three_friends", friendCount);
        }

        private void HandlePoorVehicleState(PoorVehicleStateEvent evt)
        {
            if (evt.VehicleType == PoorVehicleType.Moped)
            {
                EnsureMilestones();
                Milestones.SetProgress("milestone_buy_moped", 1);
            }
        }

        private void HandleMoneyChanged(MoneyChangedEvent evt)
        {
            if (evt.Delta <= 0) return;
            if (_activeCityEvents.Count > 0)
            {
                foreach (var eventId in _activeCityEvents)
                {
                    _participatedCityEvents.Add(eventId);
                }
            }
            var events = Cuidacoches.Gameplay.World.CityEventSystem.Instance;
            if (events == null || events.Scheduler == null) return;
            bool matchActive = false;
            var active = events.Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Definition != null && active[i].Definition.EventId == "event_match_day")
                {
                    matchActive = true;
                    break;
                }
            }
            if (!matchActive) return;
            _matchDayEarnings += evt.Delta;
            EnsureMilestones();
            Milestones.SetProgress("milestone_match_day_5000", _matchDayEarnings);
        }
    }
}
