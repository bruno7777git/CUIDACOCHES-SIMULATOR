using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Gameplay.Crime
{
    public class PoliceBribeRuntime : MonoBehaviour
    {
        private WalletSystem _wallet;
        private InventoryBag _inventory;
        private ContactTrustState _contactTrust;
        private CrimeWitnessSystem _witnessSystem;
        private bool _subscribed;
        private int _currentDay = 1;
        private TimeBlock _currentBlock = TimeBlock.Morning;

        public BribeLedger Ledger { get; private set; }
        public BribeNegotiationLogic Negotiation { get; private set; }
        public CorruptCopTipoffLogic TipoffLogic { get; private set; }
        public int RecentBribeAttempts { get; private set; }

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

        public void Configure(
            WalletSystem wallet,
            InventoryBag inventory,
            ContactTrustState contactTrust = null,
            CrimeWitnessSystem witnessSystem = null,
            int rngSeed = 20261226)
        {
            _wallet = wallet;
            _inventory = inventory;
            _contactTrust = contactTrust ?? new ContactTrustState();
            _witnessSystem = witnessSystem;
            Ledger = new BribeLedger();
            Negotiation = new BribeNegotiationLogic(rngSeed);
            TipoffLogic = new CorruptCopTipoffLogic();
            RecentBribeAttempts = 0;

            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        public void SetCurrentTime(int day, TimeBlock block)
        {
            _currentDay = day;
            _currentBlock = block;
        }

        public bool TryGetZoneProtectionCost(string zoneId, out int cost)
        {
            EnsureInitialized();
            cost = Ledger.CalculateProtectionCost(GetCaboSosaTrust());
            return !string.IsNullOrEmpty(zoneId);
        }

        public bool TryBuyZoneProtection(string zoneId, int durationBlocks = BribeLedger.DefaultProtectionDurationBlocks)
        {
            EnsureInitialized();
            return Ledger.TryPayProtection(zoneId, _wallet, GetCaboSosaTrust(), durationBlocks);
        }

        public BribeNegotiationResult AttemptBribe(
            string zoneId,
            int wantedStars,
            int cashOffered = 0,
            int inventorySlotIndex = -1,
            int itemQuantity = 1,
            float rollOverride = -1f)
        {
            EnsureInitialized();
            var request = new BribeNegotiationRequest(
                zoneId: zoneId,
                wantedStars: wantedStars,
                recentBribeCount: RecentBribeAttempts,
                caboSosaTrust: GetCaboSosaTrust(),
                zoneProtected: Ledger.IsZoneProtected(zoneId),
                cashOffered: cashOffered,
                selectedInventorySlot: inventorySlotIndex,
                itemQuantityToOffer: itemQuantity,
                roll01Override: rollOverride);

            var result = Negotiation.Resolve(request, _wallet, _inventory);

            if (result.Outcome == BribeOutcome.Accepted)
            {
                if (result.ProtectionGranted && !string.IsNullOrEmpty(zoneId))
                {
                    Ledger.GrantProtectionDirect(zoneId, 1, result.CashPaid + result.ItemValuePaid);
                }

                if (_witnessSystem != null && _witnessSystem.Router != null)
                {
                    _witnessSystem.Router.RecognitionState.DecayOnBlockOrSleep(wantedStars == 1 ? 1 : 2);
                }
            }
            else if (result.Outcome == BribeOutcome.RejectedHigherFine && result.RequiredAmount > 0)
            {
                RecentBribeAttempts++;
            }

            EventBus.Publish(new BribeResolvedEvent(
                zoneId ?? string.Empty,
                result.Outcome.ToString(),
                result.CashPaid,
                result.ItemValuePaid,
                wantedStars,
                result.ProtectionGranted));

            return result;
        }

        private int GetCaboSosaTrust()
        {
            return _contactTrust != null ? _contactTrust.GetTrust(ContactTrustState.ContactCaboSosa) : 0;
        }

        private void EnsureInitialized()
        {
            if (Ledger == null) Ledger = new BribeLedger();
            if (Negotiation == null) Negotiation = new BribeNegotiationLogic();
            if (TipoffLogic == null) TipoffLogic = new CorruptCopTipoffLogic();
            if (_contactTrust == null) _contactTrust = new ContactTrustState();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<CityEventStartedEvent>(HandleCityEventStarted);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleCityEventStarted);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            EnsureInitialized();
            _currentDay = evt.DayNumber;
            _currentBlock = evt.TimeBlock;
            Ledger.TickTimeBlock(evt.DayNumber, evt.TimeBlock);
            RecentBribeAttempts = 0;
        }

        private void HandleCityEventStarted(CityEventStartedEvent evt)
        {
            EnsureInitialized();
            var decision = TipoffLogic.EvaluateRaidTipoff(
                evt.EventId,
                evt.ZoneId,
                GetCaboSosaTrust(),
                Ledger,
                _currentDay,
                _currentBlock);

            if (!decision.ShouldSend) return;

            EventBus.Publish(new PoliceTipoffReceivedEvent(
                decision.ZoneId,
                evt.EventId,
                decision.TrustLevel,
                decision.ViaProtectionLedger));
            EventBus.Publish(new PhoneMessageReceivedEvent("El Cabo Sosa", decision.MessageKey));
        }
    }
}
