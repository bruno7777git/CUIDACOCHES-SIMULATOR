using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.UI;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Scene glue for Hito 7 UI (Hotbar Croto, Inventory/Carpa panel, Shop panel).
    /// Lives in the UI assembly because the Gameplay assembly cannot reference UI types.
    /// </summary>
    public class Hito7UiBinder : MonoBehaviour
    {
        [SerializeField] private HotbarHudView hotbarHudView;
        [SerializeField] private InventoryPanelUI inventoryPanelUI;
        [SerializeField] private ShopPanelUI shopPanelUI;
        [SerializeField] private InputActionAsset inputActions;

        private void Start()
        {
            Wire();
        }

        public void Configure(HotbarHudView hotbar, InventoryPanelUI inventory, ShopPanelUI shop, InputActionAsset actions)
        {
            hotbarHudView = hotbar;
            inventoryPanelUI = inventory;
            shopPanelUI = shop;
            inputActions = actions;
        }

        public void Wire()
        {
            var bootstrap = FindFirstObjectByType<GameBootstrap>();
            var survival = FindFirstObjectByType<SurvivalRuntime>();
            if (survival == null) return;
            survival.EnsureRuntimeInitialized();

            if (hotbarHudView != null)
            {
                if (bootstrap != null) hotbarHudView.SetLocaleService(bootstrap.LocaleService);
                hotbarHudView.Refresh(survival.Inventory, survival.Equipment);
            }
            if (inventoryPanelUI != null)
            {
                inventoryPanelUI.Configure(
                    survival.Inventory,
                    survival.Equipment,
                    bootstrap != null ? bootstrap.TentStash : null,
                    bootstrap != null ? bootstrap.Wallet : null,
                    bootstrap != null ? bootstrap.LocaleService : null,
                    survival);
                inventoryPanelUI.BindInput(inputActions);
            }
            if (shopPanelUI != null)
            {
                shopPanelUI.ConfigureDependencies(
                    bootstrap != null ? bootstrap.Wallet : null,
                    survival.Inventory,
                    survival,
                    inputActions);
                if (bootstrap != null) shopPanelUI.SetLocaleService(bootstrap.LocaleService);
            }
        }
    }
}
