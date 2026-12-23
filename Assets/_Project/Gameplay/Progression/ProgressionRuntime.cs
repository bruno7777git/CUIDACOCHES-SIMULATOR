using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Progression
{
    public class ProgressionRuntime : MonoBehaviour
    {
        [SerializeField] private ProgressionConfigSO config;
        [SerializeField] private SkillNodeSO[] skillNodes;
        [SerializeField] private ParkingDispatchController parkingDispatch;

        private bool _subscribed;

        public ProgressionState State { get; private set; }
        public SkillTreeState SkillTree { get; private set; }

        private void Awake()
        {
            EnsureState();
            EnsureSkillTree();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void Configure(ProgressionConfigSO cfg, SkillNodeSO[] nodes = null, ParkingDispatchController dispatch = null)
        {
            config = cfg;
            if (nodes != null) skillNodes = nodes;
            if (dispatch != null) parkingDispatch = dispatch;
            State = new ProgressionState(config);
            SkillTree = new SkillTreeState(State, skillNodes ?? new SkillNodeSO[0]);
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

        public bool TryUnlockSkill(string skillId)
        {
            EnsureState();
            EnsureSkillTree();
            bool unlocked = SkillTree.TryUnlock(skillId);
            if (unlocked) ApplySkillEffects();
            return unlocked;
        }

        public void RestoreProgress(int level, int xp, int skillPoints, IEnumerable<string> unlockedSkillIds)
        {
            EnsureState();
            State.SetRaw(level, xp, skillPoints);
            EnsureSkillTree();
            SkillTree.RestoreUnlocked(unlockedSkillIds);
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
        }

        public int AwardXp(int amount)
        {
            EnsureState();
            if (amount <= 0) return 0;
            int beforeLevel = State.Level;
            int levelsGained = State.GainXp(amount);
            EventBus.Publish(new XpGainedEvent(amount, State.Xp, State.Level));
            for (int level = beforeLevel + 1; level <= State.Level; level++)
            {
                EventBus.Publish(new LevelUpEvent(level, State.SkillPoints));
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
    }
}
