using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Economy
{
    public class ShopQuickBuyHandler : MonoBehaviour
    {
        [SerializeField] private ShopInteractable targetShop;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float autoCloseDistance = 6.0f;

        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private FirstPersonController _fps;
        private bool _isOpen;
        private bool _subscribed;
        private InputAction[] _buyActions = new InputAction[7];
        private InputAction _closeAction;

        public bool IsOpen => _isOpen;

        private void Awake()
        {
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();
            if (_fps == null) _fps = GetComponent<FirstPersonController>();
            BindInput();
        }

        private void OnEnable()
        {
            if (!_subscribed)
            {
                _subscribed = true;
                EventBus.Subscribe<ShopToggledEvent>(HandleShopToggled);
            }
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                _subscribed = false;
                EventBus.Unsubscribe<ShopToggledEvent>(HandleShopToggled);
            }
            if (_isOpen) CloseShop();
        }

        public void ConfigureRuntime(ShopInteractable shop, WalletSystem wallet, SurvivalRuntime survival, FirstPersonController fps, InputActionAsset actions)
        {
            targetShop = shop;
            _wallet = wallet;
            _survival = survival;
            _fps = fps;
            if (actions != null) inputActions = actions;
            BindInput();
            if (!_subscribed)
            {
                _subscribed = true;
                EventBus.Subscribe<ShopToggledEvent>(HandleShopToggled);
            }
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public void CloseShop()
        {
            if (!_isOpen) return;
            _isOpen = false;
            _fps?.SetPauseSuppressed(false);
            _survival?.SetHotbarSuppressed(false);
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            if (map == null) return;
            for (int i = 0; i < 7; i++) _buyActions[i] = map.FindAction($"Hotbar{i + 1}", false);
            _closeAction = map.FindAction("Pause", false);
        }

        private void HandleShopToggled(ShopToggledEvent evt)
        {
            _isOpen = evt.IsOpen;
            _fps?.SetPauseSuppressed(_isOpen);
            _survival?.SetHotbarSuppressed(_isOpen);

            if (_isOpen)
            {
                EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "shop_title_almacen", "1-7 · Esc"));
            }
            else
            {
                EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            }
        }

        private void Update()
        {
            if (!_isOpen || targetShop == null || targetShop.Inventory == null) return;

            if (Vector3.Distance(transform.position, targetShop.transform.position) > autoCloseDistance)
            {
                CloseShop();
                return;
            }

            if (_closeAction != null && _closeAction.WasPressedThisFrame())
            {
                CloseShop();
                return;
            }

            var items = targetShop.Inventory.Items;
            for (int i = 0; i < _buyActions.Length && i < items.Length; i++)
            {
                if (_buyActions[i] != null && _buyActions[i].WasPressedThisFrame())
                {
                    bool dirty = _survival != null && _survival.Effects != null && _survival.Effects.HasSmellDebuff;
                    targetShop.TryBuyItem(items[i], _wallet, _survival != null ? _survival.Inventory : null, dirty);
                }
            }
        }
    }
}
