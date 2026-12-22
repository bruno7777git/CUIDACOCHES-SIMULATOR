using UnityEngine;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Core
{
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private ParkingGuideController parkingGuideController;
        [SerializeField] private ParkingDispatchController parkingDispatchController;
        [SerializeField] private ValetDriveController valetDriveController;
        [SerializeField] private WindshieldCleaner windshieldCleaner;
        [SerializeField] private int startingCash = 0;

        public WalletSystem Wallet { get; private set; }
        public LocaleService LocaleService { get; private set; }

        private UnityLocalizationLookup _unityLookup;

        private void Awake()
        {
            _unityLookup = new UnityLocalizationLookup();
            LocaleService = new LocaleService(_unityLookup);
            LocaleService.OnLocaleChanged += _unityLookup.SyncUnitySelectedLocale;
            _unityLookup.SyncUnitySelectedLocale(LocaleService.CurrentLocaleCode);
            CoreServices.SetLocaleService(LocaleService);

            Wallet = new WalletSystem(startingCash);
            if (parkingGuideController != null) parkingGuideController.SetWallet(Wallet);
            if (parkingDispatchController != null) parkingDispatchController.SetWallet(Wallet);
            if (valetDriveController != null) valetDriveController.SetWallet(Wallet);
            if (windshieldCleaner != null) windshieldCleaner.SetWallet(Wallet);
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
    }
}
