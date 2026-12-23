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

        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private FirstPersonController _fps;
        private bool _isOpen;
        private InputAction[] _buyActions = new InputAction[6];
        private InputAction _closeAction;

        public bool IsOpen => _isOpen;

        public void ConfigureRuntime(ShopInteractable shop, WalletSystem wallet, SurvivalRuntime survival, FirstPersonController fps, InputActionAsset actions)
        {
            targetShop = shop;
            _wallet = wallet;
            _survival = survival;
            _fps = fps;
            inputActions = actions;
            BindInput();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        private void OnEnable() => EventBus.Subscribe<ShopToggledEvent>(HandleShopToggled);
        private void OnDisable() => EventBus.Unsubscribe<ShopToggledEvent>(HandleShopToggled);

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false);
            if (map == null) return;
            for (int i = 0; i < 6; i++) _buyActions[i] = map.FindAction($"Hotbar{i + 1}", false);
            _closeAction = map.FindAction("Pause", false);
        }

        private void HandleShopToggled(ShopToggledEvent evt)
        {
            _isOpen = evt.IsOpen;
            if (_isOpen)
            {
                EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "shop_title_almacen", "1-6 Buy · Esc"));
            }
            else
            {
                EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            }
        }

        private void Update()
        {
            if (!_isOpen || targetShop == null || targetShop.Inventory == null) return;

            if (_closeAction != null && _closeAction.WasPressedThisFrame())
            {
                EventBus.Publish(new ShopToggledEvent(false, targetShop.ShopId));
                return;
            }

            var items = targetShop.Inventory.Items;
            for (int i = 0; i < 6 && i < items.Length; i++)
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
