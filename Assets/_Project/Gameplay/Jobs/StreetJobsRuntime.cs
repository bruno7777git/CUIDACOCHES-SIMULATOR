using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Jobs
{
    public class StreetJobsRuntime : MonoBehaviour
    {
        private ProgressionRuntime _progression;
        private bool _subscribed;

        public StreetJobBoard Board { get; private set; }
        public ContactTrustState TrustState { get; private set; }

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
            ContactTrustState sharedTrust = null,
            IReadOnlyList<StreetJobDefinition> catalog = null,
            ProgressionRuntime progression = null,
            int seed = 20261226)
        {
            _progression = progression;
            TrustState = sharedTrust ?? new ContactTrustState();
            Board = new StreetJobBoard(catalog ?? StreetJobCatalog.CreateDefaultCatalog(), TrustState, wallet, seed);
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        public void TriggerInitialRotation(int dayNumber, TimeBlock block)
        {
            EnsureInitialized();
            var assigned = Board.RotateOnTimeBlock(dayNumber, block);
            if (assigned.Count > 0)
            {
                EventBus.Publish(new PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.7f));
            }
        }

        public bool DebugForceAssign(string jobId, int dayNumber = 1, TimeBlock block = TimeBlock.Morning)
        {
            EnsureInitialized();
            bool assigned = Board.ForceAssign(jobId, dayNumber, block);
            if (assigned)
            {
                EventBus.Publish(new PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.7f));
            }
            return assigned;
        }

        private void EnsureInitialized()
        {
            if (TrustState == null) TrustState = new ContactTrustState();
            if (Board == null) Board = new StreetJobBoard(StreetJobCatalog.CreateDefaultCatalog(), TrustState);
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Subscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Subscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Subscribe<CarLootedEvent>(HandleCarLooted);
            EventBus.Subscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Subscribe<BribeResolvedEvent>(HandleBribeResolved);
            EventBus.Subscribe<ClampRemovedEvent>(HandleClampRemoved);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParkingCompleted);
            EventBus.Unsubscribe<WindshieldCleanedEvent>(HandleWindshieldCleaned);
            EventBus.Unsubscribe<CarScratchedEvent>(HandleCarScratched);
            EventBus.Unsubscribe<CarLootedEvent>(HandleCarLooted);
            EventBus.Unsubscribe<ItemSoldEvent>(HandleItemSold);
            EventBus.Unsubscribe<BribeResolvedEvent>(HandleBribeResolved);
            EventBus.Unsubscribe<ClampRemovedEvent>(HandleClampRemoved);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            EnsureInitialized();
            var assigned = Board.RotateOnTimeBlock(evt.DayNumber, evt.TimeBlock);
            if (assigned.Count > 0)
            {
                EventBus.Publish(new PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.7f));
            }
        }

        private void HandleParkingCompleted(ParkingCompletedEvent evt)
        {
            if (evt.Grade == ParkingGrade.Crashed) return;
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.ParkCars, 1, evt.ZoneId, isIllegalZone: evt.IsIllegalZone));
        }

        private void HandleWindshieldCleaned(WindshieldCleanedEvent evt)
        {
            if (evt.WasInsulted && evt.TipAmount <= 0) return;
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.CleanWindshields, 1));
        }

        private void HandleCarScratched(CarScratchedEvent evt)
        {
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.ScratchCars, 1));
        }

        private void HandleCarLooted(CarLootedEvent evt)
        {
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.LootCars, 1));
        }

        private void HandleItemSold(ItemSoldEvent evt)
        {
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.SellItems, Mathf.Max(1, evt.Quantity)));
        }

        private void HandleBribeResolved(BribeResolvedEvent evt)
        {
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(
                StreetJobObjectiveType.ResolveBribe,
                1,
                evt.ZoneId,
                bribeAccepted: evt.Outcome == "Accepted"));
        }

        private void HandleClampRemoved(ClampRemovedEvent evt)
        {
            EnsureInitialized();
            ProcessCompletions(Board.ReportProgress(StreetJobObjectiveType.RemoveClamp, 1, evt.ZoneId));
        }

        private void ProcessCompletions(IReadOnlyList<ActiveStreetJob> completed)
        {
            if (completed == null || completed.Count == 0) return;
            for (int i = 0; i < completed.Count; i++)
            {
                var def = completed[i].Definition;
                if (_progression != null && def.RewardXp > 0)
                {
                    _progression.AwardXp(def.RewardXp);
                }
            }
            EventBus.Publish(new PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.7f));
        }
    }
}
