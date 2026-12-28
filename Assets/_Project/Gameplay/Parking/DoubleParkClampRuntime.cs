using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Parking
{
    public class DoubleParkClampRuntime : MonoBehaviour
    {
        private WalletSystem _wallet;
        private InventoryBag _inventory;
        private BribeLedger _bribeLedger;
        private CrimeWitnessSystem _witnessSystem;
        private ItemSO _clampIronItem;
        private System.Random _rng = new System.Random(20261226);

        private TimeBlock _currentBlock = TimeBlock.Morning;
        private bool _isMatchDay;
        private bool _isPoliceRaidActive;
        private bool _isRaining;
        private bool _subscribed;
        private int _lastBonusTip;
        private int _warningSequence;

        public MunicipalClampState ClampState { get; private set; }
        public float InspectorRollOverride { get; set; } = -1f;

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Update()
        {
            TickSimulation(Time.deltaTime);
        }

        public void Configure(
            WalletSystem wallet,
            InventoryBag inventory = null,
            BribeLedger bribeLedger = null,
            CrimeWitnessSystem witnessSystem = null,
            ItemSO clampIronItem = null,
            int rngSeed = 20261226)
        {
            _wallet = wallet;
            _inventory = inventory;
            _bribeLedger = bribeLedger;
            _witnessSystem = witnessSystem;
            _clampIronItem = clampIronItem;
            _rng = new System.Random(rngSeed);
            ClampState = new MunicipalClampState(rngSeed);
            _lastBonusTip = 0;
            _warningSequence = 0;

            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        public void SetWorldContext(TimeBlock block, bool isMatchDay, bool isPoliceRaidActive, bool isRaining)
        {
            _currentBlock = block;
            _isMatchDay = isMatchDay;
            _isPoliceRaidActive = isPoliceRaidActive;
            _isRaining = isRaining;
        }

        public int GetLastBonusTip()
        {
            return _lastBonusTip;
        }

        public void TickSimulation(float deltaTime)
        {
            EnsureInitialized();
            if (deltaTime <= 0f) return;

            var newlyClamped = ClampState.Tick(deltaTime);
            for (int i = 0; i < newlyClamped.Count; i++)
            {
                var rec = newlyClamped[i];
                EventBus.Publish(new VehicleClampedEvent(rec.CarId, rec.ZoneId, rec.Position, 0f, true));
                EventBus.Publish(new PlaySfxEvent(SfxCueId.Scrape, rec.Position, 0.8f));
            }

            var records = ClampState.Records;
            for (int i = 0; i < records.Count; i++)
            {
                if (records[i].ActiveSawLogic != null)
                {
                    records[i].ActiveSawLogic.Tick(deltaTime);
                }
            }
        }

        public bool CancelClamp(string carId)
        {
            EnsureInitialized();
            return ClampState.CancelRecord(carId);
        }

        public ClampResolutionResult ResolveSweetTalk(string carId, int caboSosaTrust = 0, float rollOverride = -1f)
        {
            EnsureInitialized();
            var rec = ClampState.GetRecord(carId);
            bool zoneProtected = rec != null && _bribeLedger != null && _bribeLedger.IsZoneProtected(rec.ZoneId);
            var result = ClampState.TryResolveSweetTalk(carId, caboSosaTrust, zoneProtected, rollOverride, _wallet);
            if (result.Success)
            {
                EventBus.Publish(new ClampRemovedEvent(result.CarId, result.ZoneId, "SweetTalk", null, false));
                ClampState.ClearResolved();
            }
            return result;
        }

        public ClampResolutionResult ResolveValetReposition(string carId)
        {
            EnsureInitialized();
            var result = ClampState.TryResolveValetReposition(carId);
            if (result.Success)
            {
                EventBus.Publish(new ClampRemovedEvent(result.CarId, result.ZoneId, "ValetReposition", null, false));
                ClampState.ClearResolved();
            }
            return result;
        }

        public LockpickMinigameLogic BeginSawClamp(string carId)
        {
            EnsureInitialized();
            return ClampState.BeginSawClamp(carId);
        }

        public ClampResolutionResult StrikeSawClamp(string carId)
        {
            EnsureInitialized();
            var rec = ClampState.GetRecord(carId);
            bool hasWitness = rec != null &&
                _witnessSystem != null &&
                _witnessSystem.Router != null &&
                _witnessSystem.Router.AnyWitnessCanPerceive(rec.Position, 10f);

            var result = ClampState.ResolveSawClampStrike(carId, hasWitness, _inventory, _clampIronItem);
            if (result.Success)
            {
                if (result.EmittedCrime && rec != null)
                {
                    EventBus.Publish(new CrimeCommittedEvent(
                        CrimeType.Vandalism,
                        rec.Position,
                        "Player",
                        10f,
                        CrimeMaskUtility.IsPlayerMasked()));
                }
                EventBus.Publish(new ClampRemovedEvent(
                    result.CarId,
                    result.ZoneId,
                    "SawClamp",
                    result.DroppedItemId,
                    result.EmittedCrime));
                ClampState.ClearResolved();
            }
            else if (result.TriggeredAlarm && rec != null)
            {
                EventBus.Publish(new PlaySfxEvent(SfxCueId.Scrape, rec.Position, 1f));
            }
            return result;
        }

        public bool TriggerWarningForTesting(
            string carId,
            string zoneId,
            Vector3 position,
            float warningSeconds = DoubleParkPolicy.WarningWindowSeconds)
        {
            EnsureInitialized();
            int prevCount = ClampState.ActiveWarningCount + ClampState.ActiveClampedCount;
            var rec = ClampState.StartWarning(carId, zoneId, position, warningSeconds);
            if (rec == null) return false;

            int newCount = ClampState.ActiveWarningCount + ClampState.ActiveClampedCount;
            if (newCount > prevCount)
            {
                EventBus.Publish(new VehicleClampedEvent(rec.CarId, rec.ZoneId, rec.Position, rec.RemainingWarningSeconds, false));
                return true;
            }
            return false;
        }

        private void EnsureInitialized()
        {
            if (ClampState == null) ClampState = new MunicipalClampState();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Subscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<WeatherChangedEvent>(HandleWeatherChanged);
            EventBus.Subscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleCityEventEnded);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Unsubscribe<ParkingTipCollectedEvent>(HandleParkingTipCollected);
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<WeatherChangedEvent>(HandleWeatherChanged);
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleCityEventStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleCityEventEnded);
        }

        private void HandleParkingCompleted(ParkingCompletedEvent evt)
        {
            if (!evt.IsIllegalZone) return;
            EnsureInitialized();

            if (evt.Grade != ParkingGrade.Crashed && evt.TipAmount > 0)
            {
                int bonus = DoubleParkPolicy.CalculateBonusTip(evt.TipAmount, _currentBlock, _isMatchDay);
                _lastBonusTip = bonus;
                if (bonus > 0)
                {
                    _wallet?.AddMoney(bonus, TransactionSource.ParkingTip);
                }
            }
            else
            {
                _lastBonusTip = 0;
            }

            float ledgerMult = _bribeLedger != null ? _bribeLedger.GetInspectorRiskMultiplier(evt.ZoneId) : 1f;
            float risk = DoubleParkPolicy.CalculateInspectorRisk(ledgerMult, _isMatchDay, _isPoliceRaidActive, _isRaining);
            float roll = InspectorRollOverride >= 0f ? InspectorRollOverride : (float)_rng.NextDouble();

            if (DoubleParkPolicy.ShouldTriggerInspector(risk, roll))
            {
                _warningSequence++;
                string carId = $"dp_{evt.ZoneId ?? "zone"}_{_warningSequence}";
                var rec = ClampState.StartWarning(carId, evt.ZoneId, transform.position, DoubleParkPolicy.WarningWindowSeconds);
                if (rec != null)
                {
                    EventBus.Publish(new VehicleClampedEvent(
                        rec.CarId,
                        rec.ZoneId,
                        rec.Position,
                        rec.RemainingWarningSeconds,
                        false));
                }
            }
        }

        private void HandleParkingTipCollected(ParkingTipCollectedEvent evt)
        {
            if (!evt.IsIllegalZone || evt.TipAmount <= 0) return;
            EnsureInitialized();
            int bonus = DoubleParkPolicy.CalculateBonusTip(evt.TipAmount, _currentBlock, _isMatchDay);
            _lastBonusTip = bonus;
            if (bonus > 0)
            {
                _wallet?.AddMoney(bonus, TransactionSource.ParkingTip);
            }
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            _currentBlock = evt.TimeBlock;
        }

        private void HandleWeatherChanged(WeatherChangedEvent evt)
        {
            _isRaining = evt.WeatherType == WeatherType.Rain;
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            if (evt.EventId == "event_match_day") _isMatchDay = true;
            if (evt.EventId == "event_police_raid") _isPoliceRaidActive = true;
        }

        private void HandleCityEventEnded(CityEventEndedEvent evt)
        {
            if (evt.EventId == "event_match_day") _isMatchDay = false;
            if (evt.EventId == "event_police_raid") _isPoliceRaidActive = false;
        }
    }
}
