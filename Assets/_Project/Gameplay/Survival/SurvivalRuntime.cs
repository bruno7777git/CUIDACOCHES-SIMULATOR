using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Survival
{
    public class SurvivalRuntime : MonoBehaviour
    {
        [SerializeField] private SurvivalConfigSO config;
        [SerializeField] private StatusEffectSO smellDebuff;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private int hotbarSlots = 6;

        private FirstPersonController _fps;
        private Cuidacoches.Gameplay.Combat.PlayerKoHandler _koHandler;
        private InputAction[] _hotbarActions = new InputAction[6];
        private InputAction _toggleMaskAction;
        private float _publishTimer;
        private bool _hotbarSuppressed;
        private bool _wasInWithdrawal;
        private float _weatherThirstMultiplier = 1f;
        private float _weatherEnergyMultiplier = 1f;

        public SurvivalState Survival { get; private set; }
        public AddictionState Addiction { get; private set; }
        public StatusEffectRunner Effects { get; private set; }
        public InventoryBag Inventory { get; private set; }
        public PlayerEquipmentState Equipment { get; private set; }
        public int CurrentDay { get; set; } = 1;
        public bool IsHotbarSuppressed => _hotbarSuppressed;
        public float WeatherThirstMultiplier => _weatherThirstMultiplier;
        public float WeatherEnergyMultiplier => _weatherEnergyMultiplier;

        public void SetHotbarSuppressed(bool suppressed) => _hotbarSuppressed = suppressed;

        public void EnsureRuntimeInitialized() => EnsureInitialized();

        public void EnsureInventorySlots(int minSlots)
        {
            EnsureInitialized();
            int target = Mathf.Max(1, minSlots);
            if (Inventory.TotalSlots >= target) return;
            Inventory.ExpandTo(target);
            if (Equipment != null) Equipment.ReconcileWithInventory(Inventory);
            EventBus.Publish(new InventoryChangedEvent(Inventory.OccupiedSlots, Inventory.TotalSlots));
        }

        public void SetWeatherModifiers(float thirstDrainMult, float energyDrainMult)
        {
            _weatherThirstMultiplier = Mathf.Max(0.1f, thirstDrainMult);
            _weatherEnergyMultiplier = Mathf.Max(0.05f, energyDrainMult);
        }

        public void ConfigureRuntime(SurvivalConfigSO cfg, StatusEffectSO smell, InputActionAsset actions)
        {
            config = cfg;
            smellDebuff = smell;
            inputActions = actions;
            if (cfg != null)
            {
                Survival = new SurvivalState(cfg);
                Addiction = new AddictionState(cfg.InitialNicotineAddiction, cfg.InitialAlcoholAddiction, cfg.InitialSubstancesAddiction);
            }
            EnsureInitialized();
            BindHotbar();
        }

        private void Awake()
        {
            _fps = GetComponent<FirstPersonController>();
            _koHandler = GetComponent<Cuidacoches.Gameplay.Combat.PlayerKoHandler>();
            EnsureInitialized();
            BindHotbar();
        }

        private void EnsureInitialized()
        {
            if (Survival == null) Survival = new SurvivalState(config);
            if (Addiction == null)
            {
                Addiction = config != null
                    ? new AddictionState(config.InitialNicotineAddiction, config.InitialAlcoholAddiction, config.InitialSubstancesAddiction)
                    : new AddictionState();
            }
            if (Effects == null) Effects = new StatusEffectRunner();
            if (Inventory == null) Inventory = new InventoryBag(hotbarSlots);
            if (Equipment == null)
            {
                Equipment = new PlayerEquipmentState(Inventory);
                var melee = GetComponent<Cuidacoches.Gameplay.Combat.MeleeCombatController>();
                if (melee != null) melee.BindEquipment(Equipment);
            }
        }

        private void BindHotbar()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            if (map == null) return;
            for (int i = 0; i < 6; i++)
            {
                _hotbarActions[i] = map.FindAction($"Hotbar{i + 1}", false);
            }
            _toggleMaskAction = map.FindAction("ToggleMask", false);
        }

        private void Start()
        {
            PublishVitals();
        }

        private void Update()
        {
            if (_fps != null && _fps.IsMovementLocked) return;
            EnsureInitialized();

            bool effectsChanged = Effects.Tick(Time.deltaTime);
            float energySpeedMult = Survival.Energy < 20f ? 0.78f : 1f;
            if (_fps != null) _fps.SetSpeedMultiplier(Effects.MoveSpeedMultiplier * ProgressionRuntime.GlobalMoveSpeedMultiplier * energySpeedMult);
            Survival.Tick(Time.deltaTime, Effects.ThirstDrainMultiplier * _weatherThirstMultiplier, out bool bladderAcc, out bool bowelAcc, _weatherEnergyMultiplier);
            float wThreshold = config != null ? config.WithdrawalThreshold : 70f;
            if (bladderAcc || bowelAcc)
            {
                if (smellDebuff != null) Effects.Apply(smellDebuff);
                effectsChanged = true;
            }
            if (effectsChanged)
            {
                EventBus.Publish(new StatusEffectsChangedEvent(Effects.ActiveCount, Effects.HasHangover, Addiction.IsInWithdrawal(wThreshold), Effects.HasSmellDebuff));
            }

            if (Survival.Health <= 0f || Survival.Energy <= 0f)
            {
                bool starved = Survival.Health <= 0f;
                if (_koHandler == null) _koHandler = GetComponent<Cuidacoches.Gameplay.Combat.PlayerKoHandler>();
                if (_koHandler != null && !_koHandler.IsInvulnerable)
                {
                    _koHandler.TriggerEnvironmentalKo(starved ? "Starvation" : "Exhaustion");
                    if (starved)
                    {
                        Survival.Hunger = Mathf.Max(Survival.Hunger, 15f);
                        Survival.Thirst = Mathf.Max(Survival.Thirst, 15f);
                    }
                    else
                    {
                        Survival.Energy = Mathf.Max(Survival.Energy, 30f);
                    }
                    PublishVitals();
                }
            }

            if (config != null)
            {
                Addiction.Tick(Time.deltaTime, config.BaseCravingFillPerSec, wThreshold);
                bool nowInWithdrawal = Addiction.IsInWithdrawal(wThreshold);
                if (nowInWithdrawal != _wasInWithdrawal)
                {
                    _wasInWithdrawal = nowInWithdrawal;
                    EventBus.Publish(new StatusEffectsChangedEvent(Effects.ActiveCount, Effects.HasHangover, nowInWithdrawal, Effects.HasSmellDebuff));
                }
            }

            if (!_hotbarSuppressed)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (_hotbarActions[i] != null && _hotbarActions[i].WasPressedThisFrame())
                    {
                        UseHotbarSlot(i);
                    }
                }
                if (_toggleMaskAction != null && _toggleMaskAction.WasPressedThisFrame())
                {
                    Equipment?.ToggleMask();
                }
            }

            _publishTimer += Time.deltaTime;
            if (_publishTimer >= 0.35f)
            {
                _publishTimer = 0f;
                PublishVitals();
            }
        }

        public bool UseHotbarSlot(int slotIndex)
        {
            if (Inventory == null) return false;
            var slot = slotIndex >= 0 && slotIndex < Inventory.Slots.Count ? Inventory.Slots[slotIndex] : null;
            if (slot == null) return false;
            if (!(slot.Item is ConsumableItemSO))
            {
                Equipment?.SelectHotbarSlot(slotIndex);
                return slot.Item != null;
            }

            var consumed = Inventory.ConsumeAtSlot(slotIndex) as ConsumableItemSO;
            if (consumed == null) return false;

            Survival.ApplyDeltas(consumed.HungerDelta, consumed.ThirstDelta, consumed.HealthDelta, consumed.EnergyDelta, consumed.BladderDelta, consumed.BowelDelta);
            if (consumed.FoodPoisonChance > 0f && Random.value < consumed.FoodPoisonChance * ProgressionRuntime.GlobalFoodPoisonMultiplier)
            {
                Survival.ApplyDeltas(-5f, -8f, -6f, -5f, 0f, 35f);
                if (smellDebuff != null) Effects.Apply(smellDebuff);
            }
            if (consumed.AddictionAxis != AddictionAxis.None)
            {
                Addiction.Consume(consumed.AddictionAxis, consumed.AddictionSeverityGain, consumed.CravingRelief);
            }
            if (consumed.StatusEffectsToApply != null)
            {
                for (int i = 0; i < consumed.StatusEffectsToApply.Length; i++)
                {
                    Effects.Apply(consumed.StatusEffectsToApply[i]);
                }
            }

            float wThreshold = config != null ? config.WithdrawalThreshold : 70f;
            PublishVitals();
            EventBus.Publish(new StatusEffectsChangedEvent(Effects.ActiveCount, Effects.HasHangover, Addiction.IsInWithdrawal(wThreshold), Effects.HasSmellDebuff));

            SfxCueId consumeCue = ResolveConsumeCue(consumed);
            if (consumeCue != SfxCueId.None)
            {
                EventBus.Publish(new PlaySfxEvent(consumeCue, transform.position, 0.7f));
            }
            return true;
        }

        private static SfxCueId ResolveConsumeCue(ItemSO item)
        {
            if (item == null) return SfxCueId.None;
            if (item is ConsumableItemSO consumable)
            {
                if (consumable.AddictionAxis == AddictionAxis.Nicotine) return SfxCueId.LighterFlick;
                if (consumable.AddictionAxis == AddictionAxis.Alcohol) return SfxCueId.BottleOpen;
            }
            if (item.Category == ItemCategory.Drink) return SfxCueId.BottleOpen;
            if (item.Category == ItemCategory.Vice && !string.IsNullOrEmpty(item.Id)
                && (item.Id.Contains("cig") || item.Id.Contains("joint")))
            {
                return SfxCueId.LighterFlick;
            }
            return SfxCueId.None;
        }

        public void PublishVitals()
        {
            EnsureInitialized();
            EventBus.Publish(new SurvivalUpdatedEvent(
                Survival.Health, Survival.Stamina, Survival.Energy,
                Survival.Hunger, Survival.Thirst, Survival.Bladder,
                Survival.Bowel, Addiction.MaxCraving));
        }
    }
}
