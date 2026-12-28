using System.Collections;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Gameplay.World
{
    /// <summary>Street broker that sells a CashPurchase zone to the player.</summary>
    public class ZoneBrokerInteractable : MonoBehaviour, IInteractable
    {
        private const float PurchaseFailedPromptSeconds = 1.8f;

        [SerializeField] private StreetZone zone;

        private WalletSystem _wallet;
        private ZoneAcquisitionService _service;
        private Coroutine _errorRoutine;
        private bool _showingError;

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

        private void OnDisable()
        {
            if (_errorRoutine != null)
            {
                StopCoroutine(_errorRoutine);
                _errorRoutine = null;
            }
            if (!_showingError) return;
            _showingError = false;
            RestorePrompt();
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            if (_wallet == null)
            {
                var bootstrap = FindAnyObjectByType<GameBootstrap>();
                if (bootstrap != null) _wallet = bootstrap.Wallet;
            }
            bool ok = (_service ?? ZoneAcquisitionService.Shared).TryPurchaseZone(zone, _wallet);
            if (!ok)
            {
                ShowPurchaseFailedPrompt();
            }
        }

        private void ShowPurchaseFailedPrompt()
        {
            if (_errorRoutine != null)
            {
                StopCoroutine(_errorRoutine);
                _errorRoutine = null;
            }
            _showingError = true;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "toast_zone_purchase_failed", string.Empty));
            _errorRoutine = StartCoroutine(RestorePromptAfterDelay());
        }

        private IEnumerator RestorePromptAfterDelay()
        {
            yield return new WaitForSecondsRealtime(PurchaseFailedPromptSeconds);
            _errorRoutine = null;
            _showingError = false;
            RestorePrompt();
        }

        private void RestorePrompt()
        {
            var raycaster = FindAnyObjectByType<InteractionRaycaster>();
            if (raycaster != null)
            {
                // Si sigue apuntando al broker, el raycaster conserva el mismo estado cacheado
                // (prompt_buy_zone) y no lo republicaría solo: forzamos el refresco. Si mira
                // otro objetivo o hay un panel abierto, no pisamos el prompt vigente.
                if (raycaster.isActiveAndEnabled && ReferenceEquals(raycaster.CurrentTarget, this))
                {
                    raycaster.RepublishCurrentPrompt();
                }
                else if (!raycaster.isActiveAndEnabled || raycaster.CurrentTarget == null)
                {
                    // Sin otro objetivo válido que tenga su propio prompt, limpiar el error evita
                    // que el texto de compra fallida quede pegado en pantalla.
                    PublishHiddenPrompt();
                }
                return;
            }

            if (isActiveAndEnabled && CanInteract)
            {
                EventBus.Publish(new InteractionPromptEvent(true, PromptTable, PromptKey, KeyHint));
            }
            else
            {
                PublishHiddenPrompt();
            }
        }

        private static void PublishHiddenPrompt()
        {
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }
    }
}
