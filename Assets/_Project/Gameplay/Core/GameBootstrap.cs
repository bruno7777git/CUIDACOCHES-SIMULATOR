using UnityEngine;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Core
{
    public class GameBootstrap : MonoBehaviour
    {
        [SerializeField] private ParkingGuideController parkingGuideController;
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
            if (parkingGuideController != null)
            {
                parkingGuideController.SetWallet(Wallet);
            }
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
    }
}
