using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Driver-side window interactable active while the exited car stops in the lane
    /// offering a cash tip. Shows a cash prop and prevents double collection.
    /// </summary>
    public class DriverWindowPaymentInteractable : MonoBehaviour, IInteractable
    {
        private CarAIController _car;
        private WalletSystem _wallet;
        private BoxCollider _triggerCollider;
        private GameObject _cashVisual;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_collect_tip";
        public string KeyHint => "E";
        public bool CanInteract => _car != null
                                   && _car.State == CarState.OfferingPayment
                                   && _car.PendingOfferedTipAmount > 0;

        public void Initialize(CarAIController car, float halfWidthMeters)
        {
            _car = car;
            transform.localPosition = new Vector3(-Mathf.Max(0.7f, halfWidthMeters) - 0.15f, 1.05f, 0.25f);
            EnsureCollider();
            EnsureCashVisual();
            SyncVisualAndCollider();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        private void Awake()
        {
            if (_car == null) _car = GetComponentInParent<CarAIController>();
            EnsureCollider();
            EnsureCashVisual();
        }

        private void Update()
        {
            SyncVisualAndCollider();
        }

        private void EnsureCollider()
        {
            if (_triggerCollider == null) _triggerCollider = GetComponent<BoxCollider>();
            if (_triggerCollider == null) _triggerCollider = gameObject.AddComponent<BoxCollider>();
            _triggerCollider.isTrigger = true;
            _triggerCollider.size = new Vector3(0.9f, 0.9f, 1.1f);
            _triggerCollider.center = Vector3.zero;
        }

        private void EnsureCashVisual()
        {
            if (_cashVisual != null) return;
            var bill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bill.name = "CashBillVisual";
            bill.transform.SetParent(transform, false);
            bill.transform.localPosition = Vector3.zero;
            bill.transform.localScale = new Vector3(0.28f, 0.08f, 0.16f);
            var col = bill.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            var renderer = bill.GetComponent<Renderer>();
            if (renderer != null && renderer.sharedMaterial != null)
            {
                renderer.material = new Material(renderer.sharedMaterial)
                {
                    color = new Color(0.22f, 0.85f, 0.35f, 1f)
                };
            }
            _cashVisual = bill;
        }

        private void SyncVisualAndCollider()
        {
            bool active = CanInteract;
            if (_triggerCollider != null) _triggerCollider.enabled = active;
            if (_cashVisual != null) _cashVisual.SetActive(active);
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            WalletSystem wallet = _wallet;
            if (wallet == null)
            {
                var bootstrap = FindAnyObjectByType<GameBootstrap>();
                if (bootstrap != null) wallet = bootstrap.Wallet;
            }
            _car.TryCollectWindowPayment(wallet, out _);
            SyncVisualAndCollider();
        }
    }
}
