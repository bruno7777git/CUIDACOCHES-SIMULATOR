using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Driver-side window interactable active while the exited car stops in the lane
    /// offering a cash tip. Uses a generous trigger collider protruding outside the car body
    /// so the vehicle's solid collider never occludes the pickup ray, plus an animated cash prop.
    /// </summary>
    public class DriverWindowPaymentInteractable : MonoBehaviour, IInteractable
    {
        private CarAIController _car;
        private WalletSystem _wallet;
        private BoxCollider _triggerCollider;
        private GameObject _cashVisual;
        private Material _cashMaterial;
        private float _halfWidth = 0.9f;
        private float _carLength = 4.0f;
        private float _sidewalkSign = -1f;
        private Vector3 _cashBaseLocalPos;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_collect_tip";
        public string KeyHint => "E";
        public bool CanInteract => _car != null
                                   && _car.State == CarState.OfferingPayment
                                   && _car.PendingOfferedTipAmount > 0;

        public void Initialize(CarAIController car, float halfWidthMeters)
        {
            _car = car;
            _halfWidth = Mathf.Max(0.75f, halfWidthMeters);
            _carLength = car != null ? Mathf.Max(3.4f, VehicleHitboxUtility.GetVehicleLength(car)) : 4.0f;
            _sidewalkSign = (car != null && car.Zone != null && car.Zone.LaneOffsetX < 0f) ? 1f : -1f;

            // Keep this child at car local origin; offset collider & cash prop cleanly relative to car dimensions.
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;

            _cashBaseLocalPos = new Vector3(_sidewalkSign * (_halfWidth + 0.32f), 1.25f, 0.25f);
            EnsureCollider();
            EnsureCashVisual();
            SyncVisualAndCollider();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;
        public void RefreshState() => SyncVisualAndCollider();

        private void Awake()
        {
            if (_car == null) _car = GetComponentInParent<CarAIController>();
            EnsureCollider();
            EnsureCashVisual();
        }

        private void OnDestroy()
        {
            if (_cashMaterial != null)
            {
                if (Application.isPlaying) Destroy(_cashMaterial);
                else DestroyImmediate(_cashMaterial);
                _cashMaterial = null;
            }
        }

        private void Update()
        {
            SyncVisualAndCollider();
            if (_cashVisual != null && _cashVisual.activeSelf && Application.isPlaying)
            {
                float bob = Mathf.Sin(Time.time * 4.5f) * 0.08f;
                _cashVisual.transform.localPosition = _cashBaseLocalPos + new Vector3(0f, bob, 0f);
                _cashVisual.transform.Rotate(Vector3.up, 110f * Time.deltaTime, Space.Self);
            }
        }

        private void EnsureCollider()
        {
            if (_triggerCollider == null) _triggerCollider = GetComponent<BoxCollider>();
            if (_triggerCollider == null) _triggerCollider = gameObject.AddComponent<BoxCollider>();
            _triggerCollider.isTrigger = true;
            // Protrude well outside the solid root BoxCollider on every side (extra margin on sidewalk/window side)
            // so InteractionRaycaster hits the payment trigger before the car's solid collider.
            _triggerCollider.size = new Vector3(_halfWidth * 2f + 1.8f, 2.2f, _carLength + 0.8f);
            _triggerCollider.center = new Vector3(_sidewalkSign * 0.4f, 1.1f, 0f);
        }

        private void EnsureCashVisual()
        {
            if (_cashVisual == null)
            {
                var bill = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bill.name = "CashBillVisual";
                bill.transform.SetParent(transform, false);
                bill.transform.localScale = new Vector3(0.42f, 0.14f, 0.24f);
                var col = bill.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                var renderer = bill.GetComponent<Renderer>();
                if (renderer != null && renderer.sharedMaterial != null)
                {
                    _cashMaterial = new Material(renderer.sharedMaterial)
                    {
                        color = new Color(0.18f, 0.95f, 0.35f, 1f)
                    };
                    renderer.sharedMaterial = _cashMaterial;
                }
                _cashVisual = bill;
            }
            _cashVisual.transform.localPosition = _cashBaseLocalPos;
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
