using UnityEngine;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Core
{
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private ParkingGuideController parkingGuideController;
        [SerializeField] private ParkingDispatchController parkingDispatchController;
        [SerializeField] private ValetDriveController valetDriveController;
        [SerializeField] private WindshieldCleaner windshieldCleaner;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private ShopQuickBuyHandler shopQuickBuyHandler;
        [SerializeField] private int startingCash = 0;

        public WalletSystem Wallet { get; private set; }
        public LocaleService LocaleService { get; private set; }
        public TentStash TentStash { get; private set; }
        public SaveManager SaveManager { get; private set; }

        private UnityLocalizationLookup _unityLookup;

        private void Awake()
        {
            _unityLookup = new UnityLocalizationLookup();
            LocaleService = new LocaleService(_unityLookup);
            LocaleService.OnLocaleChanged += _unityLookup.SyncUnitySelectedLocale;
            _unityLookup.SyncUnitySelectedLocale(LocaleService.CurrentLocaleCode);
            CoreServices.SetLocaleService(LocaleService);

            Wallet = new WalletSystem(startingCash);
            TentStash = new TentStash();
            SaveManager = new SaveManager();

            if (parkingGuideController != null) parkingGuideController.SetWallet(Wallet);
            if (parkingDispatchController != null) parkingDispatchController.SetWallet(Wallet);
            if (valetDriveController != null) valetDriveController.SetWallet(Wallet);
            if (windshieldCleaner != null) windshieldCleaner.SetWallet(Wallet);
            if (shopQuickBuyHandler != null) shopQuickBuyHandler.SetWallet(Wallet);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            SaveCurrentState();
        }

        public bool SaveCurrentState()
        {
            if (SaveManager == null || Wallet == null) return false;
            var data = new GameSaveData
            {
                dayNumber = survivalRuntime != null ? survivalRuntime.CurrentDay : 1,
                walletCash = Wallet.Balance,
                tentStoredCash = TentStash != null ? TentStash.StoredCash : 0
            };

            if (survivalRuntime != null && survivalRuntime.Survival != null)
            {
                data.health = survivalRuntime.Survival.Health;
                data.stamina = survivalRuntime.Survival.Stamina;
                data.energy = survivalRuntime.Survival.Energy;
                data.hunger = survivalRuntime.Survival.Hunger;
                data.thirst = survivalRuntime.Survival.Thirst;
                data.bladder = survivalRuntime.Survival.Bladder;
                data.bowel = survivalRuntime.Survival.Bowel;
            }
            if (survivalRuntime != null && survivalRuntime.Addiction != null)
            {
                data.nicotineAddiction = survivalRuntime.Addiction.GetLevel(AddictionAxis.Nicotine);
                data.alcoholAddiction = survivalRuntime.Addiction.GetLevel(AddictionAxis.Alcohol);
                data.substancesAddiction = survivalRuntime.Addiction.GetLevel(AddictionAxis.Substances);
                data.nicotineCraving = survivalRuntime.Addiction.GetCraving(AddictionAxis.Nicotine);
                data.alcoholCraving = survivalRuntime.Addiction.GetCraving(AddictionAxis.Alcohol);
                data.substancesCraving = survivalRuntime.Addiction.GetCraving(AddictionAxis.Substances);
            }
            if (survivalRuntime != null && survivalRuntime.Inventory != null)
            {
                var slots = survivalRuntime.Inventory.Slots;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].Item != null && slots[i].Count > 0)
                    {
                        data.inventoryItems.Add(new SavedItemStack { itemId = slots[i].Item.Id, count = slots[i].Count });
                    }
                }
            }
            return SaveManager.Save(data);
        }

        private void OnDestroy()
        {
            if (LocaleService != null && _unityLookup != null)
            {
                LocaleService.OnLocaleChanged -= _unityLookup.SyncUnitySelectedLocale;
            }
        }

        public void ConfigureForSetup(ParkingGuideController guideController)
        {
            parkingGuideController = guideController;
        }

        public void ConfigureHito2(
            ParkingDispatchController dispatch,
            ValetDriveController valet,
            WindshieldCleaner cleaner)
        {
            parkingDispatchController = dispatch;
            valetDriveController = valet;
            windshieldCleaner = cleaner;
        }

        public void ConfigureHito3(SurvivalRuntime survival, ShopQuickBuyHandler shopHandler = null)
        {
            survivalRuntime = survival;
            if (shopHandler != null) shopQuickBuyHandler = shopHandler;
        }
    }
}
