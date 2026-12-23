using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Crime
{
    public sealed class QuickFineJailHandler : IJailFlowHandler
    {
        private readonly WalletSystem _wallet;
        private readonly InventoryBag _inventory;
        private readonly int _hoursLostDefault;

        public QuickFineJailHandler(WalletSystem wallet, InventoryBag inventory, int hoursLostDefault = 4)
        {
            _wallet = wallet;
            _inventory = inventory;
            _hoursLostDefault = Mathf.Max(1, hoursLostDefault);
        }

        public ArrestResult HandleArrest(ArrestContext context)
        {
            int confiscated = 0;
            if (context.ConfiscateContraband && _inventory != null)
            {
                confiscated = _inventory.RemoveAllIllegalItems();
            }

            int fineTarget = Mathf.Max(0, context.BaseFine);
            if (context.WasPoliceAssault)
            {
                fineTarget = Mathf.RoundToInt(fineTarget * 2f);
            }
            fineTarget = Mathf.RoundToInt(fineTarget * (1f - ProgressionRuntime.GlobalLossReduction));

            int finePaid = 0;
            if (_wallet != null && _wallet.Balance > 0)
            {
                finePaid = Mathf.Min(_wallet.Balance, fineTarget);
                if (finePaid > 0)
                {
                    _wallet.TrySpend(finePaid, TransactionSource.PoliceFine);
                }
            }

            int hours = context.WasPoliceAssault ? _hoursLostDefault + 2 : _hoursLostDefault;
            EventBus.Publish(new PlayerArrestedEvent(finePaid, confiscated, hours, context.Reason));
            return new ArrestResult(finePaid, confiscated, hours);
        }
    }
}
