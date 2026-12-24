using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>Street broker that sells a CashPurchase zone to the player.</summary>
    public class ZoneBrokerInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private StreetZone zone;

        private WalletSystem _wallet;
        private ZoneAcquisitionService _service;

        public StreetZone Zone => zone;
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_buy_zone";
        public string KeyHint => "E";
        public bool CanInteract => zone != null && zone.Config != null &&
                                   zone.OwnerId != "Player" &&
                                   zone.Config.AcquisitionMode == ZoneAcquisitionMode.CashPurchase;

        public void Configure(StreetZone targetZone, WalletSystem wallet = null, ZoneAcquisitionService service = null)
        {
            zone = targetZone;
            _wallet = wallet;
            _service = service;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            if (_wallet == null)
            {
                var bootstrap = FindFirstObjectByType<GameBootstrap>();
                if (bootstrap != null) _wallet = bootstrap.Wallet;
            }
            bool ok = (_service ?? ZoneAcquisitionService.Shared).TryPurchaseZone(zone, _wallet);
            if (!ok)
            {
                EventBus_PublishPrompt();
            }
        }

        private void EventBus_PublishPrompt()
        {
            Cuidacoches.Core.Events.EventBus.Publish(new Cuidacoches.Core.Events.InteractionPromptEvent(
                true, "UI_Strings", "toast_zone_purchase_failed", string.Empty));
        }
    }
}
