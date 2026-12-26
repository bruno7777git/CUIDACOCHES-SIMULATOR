using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class BribeLedgerAndNegotiationTests
    {
        private ItemSO _illegalItem;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _illegalItem = ScriptableObject.CreateInstance<ItemSO>();
            _illegalItem.Id = "item_radio";
            _illegalItem.Price = 50;
            _illegalItem.SellValue = 40;
            _illegalItem.IsIllegal = true;
            _illegalItem.MaxStack = 5;
        }

        [TearDown]
        public void TearDown()
        {
            if (_illegalItem != null) Object.DestroyImmediate(_illegalItem);
            EventBus.ClearAll();
        }

        [Test]
        public void BribeLedger_CalculatesTrustDiscountedCost_AndGrantsProtection()
        {
            var ledger = new BribeLedger();
            Assert.AreEqual(45, ledger.CalculateProtectionCost(0));
            Assert.AreEqual(40, ledger.CalculateProtectionCost(30)); // 45 * 0.9 = 40.5 -> 40 (banker's rounding)
            Assert.AreEqual(36, ledger.CalculateProtectionCost(60)); // 45 * 0.8 = 36
            Assert.AreEqual(29, ledger.CalculateProtectionCost(90)); // 45 * 0.65 = 29.25 -> 29

            var wallet = new WalletSystem(50);
            Assert.IsTrue(ledger.TryPayProtection("zone_a", wallet, 60));
            Assert.AreEqual(14, wallet.Balance);
            Assert.IsTrue(ledger.IsZoneProtected("zone_a"));
            Assert.AreEqual(BribeLedger.DefaultProtectionDurationBlocks, ledger.GetRemainingBlocks("zone_a"));
        }

        [Test]
        public void BribeLedger_ReturnsReducedHeatAndInspectorRiskMultipliersWhenProtected()
        {
            var ledger = new BribeLedger();
            Assert.AreEqual(1f, ledger.GetMinorHeatMultiplier("zone_a"));
            Assert.AreEqual(1f, ledger.GetInspectorRiskMultiplier("zone_a"));

            ledger.GrantProtectionDirect("zone_a", 2, 45);
            Assert.AreEqual(BribeLedger.ProtectedHeatMultiplier, ledger.GetMinorHeatMultiplier("zone_a"));
            Assert.AreEqual(BribeLedger.ProtectedInspectorRiskMultiplier, ledger.GetInspectorRiskMultiplier("zone_a"));
        }

        [Test]
        public void BribeLedger_ExpiresProtectionAfterBlocks_AndIsIdempotentPerBlock()
        {
            var ledger = new BribeLedger();
            ledger.GrantProtectionDirect("zone_a", 2, 45);

            ledger.TickTimeBlock(1, TimeBlock.Morning);
            Assert.AreEqual(1, ledger.GetRemainingBlocks("zone_a"));
            ledger.TickTimeBlock(1, TimeBlock.Morning);
            Assert.AreEqual(1, ledger.GetRemainingBlocks("zone_a"));

            ledger.TickTimeBlock(1, TimeBlock.Afternoon);
            Assert.IsFalse(ledger.IsZoneProtected("zone_a"));
            Assert.AreEqual(0, ledger.GetProtectedZoneCount());
        }

        [Test]
        public void BribeNegotiation_Rejects0StarsAnd3StarsWithoutConsumingItemsOrCash()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(200);
            var bag = new InventoryBag(4);
            bag.TryAdd(_illegalItem, 1);

            var r0 = logic.Resolve(new BribeNegotiationRequest("z1", 0, selectedInventorySlot: 0, roll01Override: 0f), wallet, bag);
            Assert.AreEqual(BribeOutcome.RejectedHigherFine, r0.Outcome);
            Assert.AreEqual(0, r0.HigherFineAmount);

            var r3 = logic.Resolve(new BribeNegotiationRequest("z1", 3, selectedInventorySlot: 0, roll01Override: 0f), wallet, bag);
            Assert.AreEqual(BribeOutcome.RejectedHigherFine, r3.Outcome);
            Assert.Greater(r3.HigherFineAmount, 0);

            Assert.AreEqual(200, wallet.Balance);
            Assert.AreEqual(1, bag.GetCount("item_radio"));
        }

        [Test]
        public void BribeNegotiation_AppliesRecidivismPenaltyUpToCap_AndTrustDiscount()
        {
            Assert.AreEqual(35, BribeNegotiationLogic.CalculateRequiredBribe(1, 0, 0, false));
            Assert.AreEqual(50, BribeNegotiationLogic.CalculateRequiredBribe(1, 1, 0, false));
            Assert.AreEqual(65, BribeNegotiationLogic.CalculateRequiredBribe(1, 2, 0, false));
            Assert.AreEqual(70, BribeNegotiationLogic.CalculateRequiredBribe(1, 10, 0, false)); // capped at 2.0x

            int discounted = BribeNegotiationLogic.CalculateRequiredBribe(1, 0, 100, true);
            Assert.Less(discounted, 35);
            Assert.GreaterOrEqual(discounted, 15);
        }

        [Test]
        public void BribeNegotiation_AcceptsCashOnly_GrantsShortProtectionFor1Star()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(100);
            var req = new BribeNegotiationRequest("z1", 1, roll01Override: 0.1f);

            var result = logic.Resolve(req, wallet);
            Assert.AreEqual(BribeOutcome.Accepted, result.Outcome);
            Assert.AreEqual(35, result.CashPaid);
            Assert.AreEqual(65, wallet.Balance);
            Assert.IsTrue(result.ProtectionGranted);
        }

        [Test]
        public void BribeNegotiation_AcceptsIllegalItemFromInventoryBag_With15PercentBonus()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(10);
            var bag = new InventoryBag(4);
            bag.TryAdd(_illegalItem, 1); // SellValue=40 illegal -> 46

            var req = new BribeNegotiationRequest("z1", 1, selectedInventorySlot: 0, itemQuantityToOffer: 1, roll01Override: 0.1f);
            var result = logic.Resolve(req, wallet, bag);

            Assert.AreEqual(BribeOutcome.Accepted, result.Outcome);
            Assert.AreEqual(46, result.ItemValuePaid);
            Assert.AreEqual(1, result.ItemsConsumed);
            Assert.AreEqual(0, result.CashPaid);
            Assert.AreEqual(10, wallet.Balance);
            Assert.AreEqual(0, bag.GetCount("item_radio"));
        }

        [Test]
        public void BribeNegotiation_RejectedHigherFine_DeductsCappedAtWalletBalance()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(40);
            var req = new BribeNegotiationRequest("z1", 1, roll01Override: 0.99f);

            var result = logic.Resolve(req, wallet);
            Assert.AreEqual(BribeOutcome.RejectedHigherFine, result.Outcome);
            Assert.AreEqual(Mathf.RoundToInt(35 * BribeNegotiationLogic.RejectedFineMultiplier), result.HigherFineAmount);
            Assert.AreEqual(40, result.CashPaid);
            Assert.AreEqual(0, wallet.Balance);
        }

        [Test]
        public void BribeNegotiation_NoFunds_DoesNotModifyWalletOrInventory()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(20);
            var bag = new InventoryBag(4);
            var req = new BribeNegotiationRequest("z1", 1, roll01Override: 0.1f);

            var result = logic.Resolve(req, wallet, bag);
            Assert.AreEqual(BribeOutcome.NoFunds, result.Outcome);
            Assert.AreEqual(20, wallet.Balance);
        }

        [Test]
        public void BribeNegotiation_OverpayCashOffered_DeductsActualCommittedCash()
        {
            var logic = new BribeNegotiationLogic();
            var wallet = new WalletSystem(100);
            var req = new BribeNegotiationRequest("z1", 1, cashOffered: 60, roll01Override: 0.1f);

            var result = logic.Resolve(req, wallet);
            Assert.AreEqual(BribeOutcome.Accepted, result.Outcome);
            Assert.AreEqual(35, result.RequiredAmount);
            Assert.AreEqual(60, result.CashPaid);
            Assert.AreEqual(40, wallet.Balance);
        }

        [Test]
        public void BribeNegotiation_ZeroValueItem_IsNotConsumed()
        {
            var zeroItem = ScriptableObject.CreateInstance<ItemSO>();
            try
            {
                zeroItem.Id = "item_junk";
                zeroItem.Price = 0;
                zeroItem.SellValue = 0;
                zeroItem.IsIllegal = false;
                zeroItem.MaxStack = 5;

                var logic = new BribeNegotiationLogic();
                var wallet = new WalletSystem(100);
                var bag = new InventoryBag(4);
                bag.TryAdd(zeroItem, 1);

                var req = new BribeNegotiationRequest("z1", 1, selectedInventorySlot: 0, itemQuantityToOffer: 1, roll01Override: 0.1f);
                var result = logic.Resolve(req, wallet, bag);

                Assert.AreEqual(BribeOutcome.Accepted, result.Outcome);
                Assert.AreEqual(0, result.ItemsConsumed);
                Assert.AreEqual(0, result.ItemValuePaid);
                Assert.AreEqual(35, result.CashPaid);
                Assert.AreEqual(65, wallet.Balance);
                Assert.AreEqual(1, bag.GetCount("item_junk"));
            }
            finally
            {
                Object.DestroyImmediate(zeroItem);
            }
        }
    }
}
