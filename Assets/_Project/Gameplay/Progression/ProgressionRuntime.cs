using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Progression
{
    public class ProgressionRuntime : MonoBehaviour
    {
        [SerializeField] private ProgressionConfigSO config;
        [SerializeField] private SkillNodeSO[] skillNodes;
        [SerializeField] private MilestoneSO[] milestoneDefinitions;
        [SerializeField] private ParkingDispatchController parkingDispatch;
        [SerializeField] private SurvivalRuntime survivalRuntime;

        private bool _subscribed;

        public static ProgressionRuntime Instance { get; private set; }
        public static float GlobalTipMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.TipMultiplier : 1f;
        public static float GlobalMeleeDamageMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.MeleeDamageMultiplier : 1f;
        public static float GlobalMoveSpeedMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.MoveSpeedMultiplier : 1f;
        public static float GlobalStealthDetectionMultiplier => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.StealthDetectionMultiplier : 1f;
        public static float GlobalLossReduction => Instance != null && Instance.SkillTree != null ? Instance.SkillTree.Modifiers.LossReduction : 0f;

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
            IEnumerable<string> completedMilestoneIds = null)
        {
            EnsureState();
            State.SetRaw(level, xp, skillPoints);
            EnsureSkillTree();
            SkillTree.RestoreUnlocked(unlockedSkillIds);
            if (completedMilestoneIds != null)
            {
                EnsureMilestones();
                Milestones.RestoreCompleted(completedMilestoneIds);
            }
            ApplySkillEffects();
        }

        private void ApplySkillEffects()
        {
            EnsureState();
            EnsureSkillTree();
            if (parkingDispatch != null)
            {
                parkingDispatch.SetAutoParkUnlocked(SkillTree.Modifiers.AutoParkUnlocked);
            }
            if (survivalRuntime == null) survivalRuntime = FindFirstObjectByType<SurvivalRuntime>();
            if (survivalRuntime != null && survivalRuntime.Survival != null)
            {
                float targetMax = 100f + SkillTree.Modifiers.MaxHealthBonus;
                if (targetMax > survivalRuntime.Survival.MaxHealth)
                {
                    float delta = targetMax - survivalRuntime.Survival.MaxHealth;
                    survivalRuntime.Survival.Health = Mathf.Min(targetMax, survivalRuntime.Survival.Health + delta);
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
            EventBus.Subscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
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
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleCityEventEnded);
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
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
            AwardXp(config != null ? config.XpValet : 40);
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

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            AwardXp(config != null ? config.XpCityEvent : 60);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            EnsureMilestones();
            Milestones.SetProgress("milestone_survive_week", evt.DayNumber);
        }
    }
}
