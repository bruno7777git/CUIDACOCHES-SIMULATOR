using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Combat
{
    public readonly struct KoOutcome
    {
        public readonly bool HandledByPolice;
        public readonly int CashLost;
        public readonly int ItemsLost;
        public readonly int HoursAdvanced;
        public readonly float WakeHealthRatio;

        public KoOutcome(bool handledByPolice, int cashLost, int itemsLost, int hoursAdvanced, float wakeHealthRatio)
        {
            HandledByPolice = handledByPolice;
            CashLost = cashLost;
            ItemsLost = itemsLost;
            HoursAdvanced = hoursAdvanced;
            WakeHealthRatio = wakeHealthRatio;
        }
    }

    public static class PlayerKoResolver
    {
        public static KoOutcome ResolveKo(
            bool causedByPolice,
            string attackerId,
            WalletSystem wallet,
            InventoryBag inventory,
            float stealPercent01,
            IJailFlowHandler jailHandler,
            ArrestContext policeContext)
        {
            if (causedByPolice && jailHandler != null)
            {
                ArrestResult arrest = jailHandler.HandleArrest(policeContext);
                return new KoOutcome(true, arrest.FinePaid, arrest.ConfiscatedCount, arrest.HoursLost, 0.50f);
            }

            float pct = Mathf.Clamp(stealPercent01, 0.40f, 0.60f) * (1f - ProgressionRuntime.GlobalLossReduction);
            int stolenCash = 0;
            if (wallet != null && wallet.Balance > 0)
            {
                stolenCash = Mathf.Clamp(Mathf.RoundToInt(wallet.Balance * pct), 1, wallet.Balance);
                wallet.TrySpend(stolenCash, TransactionSource.CombatLoot);
            }

            int stolenItems = 0;
            if (inventory != null)
            {
                stolenItems = inventory.RemoveAllIllegalItems();
            }

            EventBus.Publish(new PlayerKnockedOutEvent(attackerId ?? "Rival", stolenCash, stolenItems));
            return new KoOutcome(false, stolenCash, stolenItems, 1, 0.25f);
        }
    }
}
