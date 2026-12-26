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
        [SerializeField] private ShopInteractable[] shops;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float autoCloseDistance = 6.0f;

        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private FirstPersonController _fps;
        private ShopInteractable _activeShop;
        private bool _isOpen;
        private bool _subscribed;
        private InputAction[] _buyActions = new InputAction[7];
        private InputAction _closeAction;

        public bool IsOpen => _isOpen;
        public ShopInteractable ActiveShop => _activeShop != null ? _activeShop : targetShop;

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

        /// <summary>Quick-sells one inventory slot through the active shop (respects AcceptsStolenGoods).</summary>
        public bool TrySellSlot(int slotIndex)
        {
            var shop = ActiveShop;
            if (shop == null || _wallet == null || _survival == null || _survival.Inventory == null) return false;
            return shop.TrySellAtSlot(slotIndex, 1, _wallet, _survival.Inventory);
        }

        private ShopInteractable ResolveShop(string shopId)
        {
            if (shops != null)
            {
                for (int i = 0; i < shops.Length; i++)
                {
                    if (shops[i] != null && shops[i].ShopId == shopId) return shops[i];
                }
            }
            if (targetShop != null && targetShop.ShopId == shopId) return targetShop;
            var allShops = FindObjectsByType<ShopInteractable>();
            for (int i = 0; i < allShops.Length; i++)
            {
                if (allShops[i] != null && allShops[i].ShopId == shopId) return allShops[i];
            }
            return null;
        }

        private static string ShopTitleKey(string shopId)
        {
            if (shopId == "feria") return "shop_title_feria";
            if (shopId == "contacto") return "shop_title_contacto";
            return "shop_title_almacen";
        }

        public void CloseShop()
        {
            if (!_isOpen) return;
            string closedShopId = _activeShop != null ? _activeShop.ShopId : string.Empty;
            _isOpen = false;
            _fps?.SuppressPauseForCurrentFrame();
            _fps?.SetPauseSuppressed(false);
            _survival?.SetHotbarSuppressed(false);
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            EventBus.Publish(new ShopToggledEvent(false, closedShopId));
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
            _activeShop = evt.IsOpen ? ResolveShop(evt.ShopId) : _activeShop;
            _isOpen = evt.IsOpen && _activeShop != null;
            _fps?.SetPauseSuppressed(_isOpen);
            _survival?.SetHotbarSuppressed(_isOpen);

            if (_isOpen)
            {
                EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", ShopTitleKey(_activeShop.ShopId), "1-7 · Esc"));
            }
            else
            {
                EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            }
        }

        private void Update()
        {
            var shop = ActiveShop;
            if (!_isOpen || shop == null || shop.Inventory == null) return;

            if (Vector3.Distance(transform.position, shop.transform.position) > autoCloseDistance)
            {
                CloseShop();
                return;
            }

            if (_closeAction != null && _closeAction.WasPressedThisFrame())
            {
                CloseShop();
                return;
            }

            var items = shop.Inventory.Items;
            if (items == null) return;
            for (int i = 0; i < _buyActions.Length && i < items.Length; i++)
            {
                if (_buyActions[i] != null && _buyActions[i].WasPressedThisFrame())
                {
                    bool dirty = _survival != null && _survival.Effects != null && _survival.Effects.HasSmellDebuff;
                    shop.TryBuyItem(items[i], _wallet, _survival != null ? _survival.Inventory : null, dirty);
                }
            }
        }
    }
}
