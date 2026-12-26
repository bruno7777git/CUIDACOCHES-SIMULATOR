using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Crime
{
    public struct BribeNegotiationRequest
    {
        public string ZoneId;
        public int WantedStars;
        public int RecentBribeCount;
        public int CaboSosaTrust;
        public bool ZoneProtected;
        public int CashOffered;
        public int SelectedInventorySlot;
        public int ItemQuantityToOffer;
        public float Roll01Override;

        public BribeNegotiationRequest(
            string zoneId,
            int wantedStars,
            int recentBribeCount = 0,
            int caboSosaTrust = 0,
            bool zoneProtected = false,
            int cashOffered = 0,
            int selectedInventorySlot = -1,
            int itemQuantityToOffer = 1,
            float roll01Override = -1f)
        {
            ZoneId = zoneId;
            WantedStars = wantedStars;
            RecentBribeCount = recentBribeCount;
            CaboSosaTrust = caboSosaTrust;
            ZoneProtected = zoneProtected;
            CashOffered = cashOffered;
            SelectedInventorySlot = selectedInventorySlot;
            ItemQuantityToOffer = itemQuantityToOffer;
            Roll01Override = roll01Override;
        }
    }

    public struct BribeNegotiationResult
    {
        public BribeOutcome Outcome;
        public int RequiredAmount;
        public int CashPaid;
        public int ItemValuePaid;
        public int ItemsConsumed;
        public int HigherFineAmount;
        public float AcceptanceChance;
        public bool ProtectionGranted;
        public string ZoneId;
    }

    public sealed class BribeNegotiationLogic
    {
        public const int MinNegotiableStars = 1;
        public const int MaxNegotiableStars = 2;
        public const int BaseBribePerStar = 35;
        public const int RecidivismPenaltyPerAttempt = 15;
        public const float MaxRecidivismPenaltyMultiplier = 2.0f;
        public const float RejectedFineMultiplier = 1.6f;
        public const float BaseAcceptChance1Star = 0.72f;
        public const float BaseAcceptChance2Stars = 0.45f;
        public const float MinAcceptChance = 0.15f;
        public const float MaxAcceptChance = 0.95f;
        public const float IllegalItemValueMultiplier = 1.15f;

        private readonly System.Random _rng;

        public BribeNegotiationLogic(int rngSeed = 20261226)
        {
            _rng = new System.Random(rngSeed);
        }

        public static int CalculateRequiredBribe(int wantedStars, int recentBribeCount, int caboSosaTrust, bool zoneProtected)
        {
            if (wantedStars < MinNegotiableStars) return 0;

            float baseAmount = BaseBribePerStar * wantedStars;
            float recidivismRatio = Mathf.Min(
                MaxRecidivismPenaltyMultiplier - 1f,
                Mathf.Max(0, recentBribeCount) * (RecidivismPenaltyPerAttempt / (float)BaseBribePerStar));
            float recidivism = baseAmount * recidivismRatio;
            float trustDiscount = Mathf.Clamp01(caboSosaTrust / 100f * 0.35f);
            float zoneFactor = zoneProtected ? 0.75f : 1.0f;

            return Mathf.Max(15, Mathf.RoundToInt((baseAmount + recidivism) * (1f - trustDiscount) * zoneFactor));
        }

        public static float CalculateAcceptanceChance(
            int wantedStars,
            int totalOffered,
            int requiredAmount,
            int recentBribeCount,
            int caboSosaTrust,
            bool zoneProtected)
        {
            if (wantedStars < MinNegotiableStars || wantedStars > MaxNegotiableStars) return 0f;

            float baseChance = wantedStars == 1 ? BaseAcceptChance1Star : BaseAcceptChance2Stars;
            float trustBonus = Mathf.Clamp01(caboSosaTrust / 100f) * 0.25f;
            float zoneBonus = zoneProtected ? 0.15f : 0f;
            float recidivismPenalty = Mathf.Min(0.30f, Mathf.Max(0, recentBribeCount) * 0.08f);
            float overpayBonus = requiredAmount > 0
                ? Mathf.Clamp((totalOffered - requiredAmount) / (float)requiredAmount * 0.25f, 0f, 0.20f)
                : 0f;

            return Mathf.Clamp(baseChance + trustBonus + zoneBonus + overpayBonus - recidivismPenalty, MinAcceptChance, MaxAcceptChance);
        }

        public static int EvaluateItemUnitValue(ItemSO item)
        {
            if (item == null) return 0;
            int baseValue = item.SellValue > 0 ? item.SellValue : item.Price;
            if (baseValue <= 0) return 0;
            return item.IsIllegal ? Mathf.RoundToInt(baseValue * IllegalItemValueMultiplier) : baseValue;
        }

        public BribeNegotiationResult Resolve(BribeNegotiationRequest request, WalletSystem wallet, InventoryBag inventory = null)
        {
            var result = new BribeNegotiationResult
            {
                ZoneId = request.ZoneId ?? string.Empty
            };

            if (request.WantedStars < MinNegotiableStars || request.WantedStars > MaxNegotiableStars)
            {
                result.Outcome = BribeOutcome.RejectedHigherFine;
                result.AcceptanceChance = 0f;
                result.HigherFineAmount = request.WantedStars <= 0
                    ? 0
                    : Mathf.RoundToInt(BaseBribePerStar * request.WantedStars * RejectedFineMultiplier);
                return result;
            }

            int required = CalculateRequiredBribe(
                request.WantedStars,
                request.RecentBribeCount,
                request.CaboSosaTrust,
                request.ZoneProtected);
            result.RequiredAmount = required;

            int unitItemValue = 0;
            int itemOfferQty = 0;
            int itemOfferValue = 0;
            int slotIndex = request.SelectedInventorySlot;
            if (inventory != null && slotIndex >= 0 && slotIndex < inventory.Slots.Count)
            {
                var slot = inventory.Slots[slotIndex];
                if (slot != null && slot.Item != null && slot.Count > 0)
                {
                    unitItemValue = EvaluateItemUnitValue(slot.Item);
                    if (unitItemValue > 0)
                    {
                        int requestedQty = request.ItemQuantityToOffer > 0 ? request.ItemQuantityToOffer : 1;
                        itemOfferQty = Mathf.Min(requestedQty, slot.Count);
                        itemOfferValue = unitItemValue * itemOfferQty;
                    }
                }
            }

            int walletBalance = wallet != null ? wallet.Balance : 0;
            int cashAvailable;
            if (request.CashOffered > 0)
            {
                cashAvailable = Mathf.Min(walletBalance, request.CashOffered);
            }
            else
            {
                int neededCash = Mathf.Max(0, required - itemOfferValue);
                cashAvailable = Mathf.Min(walletBalance, neededCash);
            }

            int totalOffered = cashAvailable + itemOfferValue;
            if (totalOffered < required)
            {
                result.Outcome = BribeOutcome.NoFunds;
                result.AcceptanceChance = 0f;
                return result;
            }

            float chance = CalculateAcceptanceChance(
                request.WantedStars,
                totalOffered,
                required,
                request.RecentBribeCount,
                request.CaboSosaTrust,
                request.ZoneProtected);
            result.AcceptanceChance = chance;

            float roll = request.Roll01Override >= 0f ? request.Roll01Override : (float)_rng.NextDouble();
            if (roll < chance)
            {
                int cashToPay = request.CashOffered > 0
                    ? cashAvailable
                    : Mathf.Max(0, required - itemOfferValue);
                int cashPaid = 0;
                if (cashToPay > 0)
                {
                    if (wallet == null || !wallet.TrySpend(cashToPay, TransactionSource.PoliceFine))
                    {
                        result.Outcome = BribeOutcome.NoFunds;
                        result.AcceptanceChance = 0f;
                        return result;
                    }
                    cashPaid = cashToPay;
                }

                int itemsConsumed = 0;
                int itemValuePaid = 0;
                if (itemOfferQty > 0 && unitItemValue > 0 && inventory != null)
                {
                    itemsConsumed = inventory.RemoveAtSlot(slotIndex, itemOfferQty);
                    itemValuePaid = itemsConsumed * unitItemValue;
                }

                result.Outcome = BribeOutcome.Accepted;
                result.CashPaid = cashPaid;
                result.ItemValuePaid = itemValuePaid;
                result.ItemsConsumed = itemsConsumed;
                result.ProtectionGranted = request.WantedStars == 1 && !request.ZoneProtected && totalOffered >= required;
                return result;
            }

            int higherFine = Mathf.RoundToInt(required * RejectedFineMultiplier);
            int deducted = 0;
            if (wallet != null && wallet.Balance > 0)
            {
                int toCharge = Mathf.Min(wallet.Balance, higherFine);
                if (wallet.TrySpend(toCharge, TransactionSource.PoliceFine))
                {
                    deducted = toCharge;
                }
            }

            result.Outcome = BribeOutcome.RejectedHigherFine;
            result.HigherFineAmount = higherFine;
            result.CashPaid = deducted;
            result.ProtectionGranted = false;
            return result;
        }
    }
}
