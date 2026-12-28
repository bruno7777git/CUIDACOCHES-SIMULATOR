using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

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
        [SerializeField] private TimeOfDaySystem timeOfDaySystem;
        [SerializeField] private WeatherSystem weatherSystem;
        [SerializeField] private CityEventSystem cityEventSystem;
        [SerializeField] private ProgressionRuntime progressionRuntime;
        [SerializeField] private ItemSO[] itemCatalog;
        [SerializeField] private StartingTraitId startingTrait = StartingTraitId.None;
        [SerializeField] private int startingCash = 0;
        [SerializeField] private bool autoLoadOnStart = true;

        public WalletSystem Wallet { get; private set; }
        public LocaleService LocaleService { get; private set; }
        public TentStash TentStash { get; private set; }
        public BurnerPhoneState PhoneState { get; private set; }
        public SaveManager SaveManager { get; private set; }

        public BurnerPhoneState GetOrCreatePhoneState()
        {
            EnsureCoreState();
            return PhoneState;
        }
        public StreetJobsRuntime StreetJobsRuntime { get; private set; }
        public PoliceBribeRuntime PoliceBribeRuntime { get; private set; }
        public DoubleParkClampRuntime DoubleParkClampRuntime { get; private set; }
        public StartingTraitId StartingTrait => startingTrait;
        public int TimesArrested => _timesArrested;
        public int CarsSavedCount => _carsSavedCount;
        public int CarsLootedCount => _carsLootedCount;

        private UnityLocalizationLookup _unityLookup;
        private bool _eventsSubscribed;
        private bool _savePending;
        private bool _sessionStarted;
        private int _totalGamblingNetProfit;
        private int _timesArrested;
        private int _carsSavedCount;
        private int _carsLootedCount;

        public void SetSaveManager(SaveManager manager)
        {
            EnsureCoreState();
            EnsureEventSubscriptions();
            if (manager != null) SaveManager = manager;
        }

        public void StartNewGameWithTrait(StartingTraitId trait)
        {
            EnsureCoreState();
            SaveManager?.DeleteSave();
            _savePending = false;
            _sessionStarted = true;
            startingTrait = trait;
            if (Wallet != null) Wallet.RestoreBalance(startingCash);

            // E4: arrancar completamente limpio sin heredar estaticos, progreso, inventario, carpa, reloj ni cuadras.
            StartingTraitApplier.ResetForNewGame();
            ZoneAcquisitionService.Shared.ClearPurchasedZones();
            _totalGamblingNetProfit = 0;
            _timesArrested = 0;
            _carsSavedCount = 0;
            _carsLootedCount = 0;
            TentStash = new TentStash();

            if (progressionRuntime != null)
            {
                progressionRuntime.RestoreProgress(1, 0, 0, System.Array.Empty<string>(), System.Array.Empty<string>());
            }
            if (survivalRuntime != null)
            {
                survivalRuntime.CurrentDay = 1;
                if (survivalRuntime.Survival != null)
                {
                    var survival = survivalRuntime.Survival;
                    survival.MaxHealth = 100f;
                    survival.Health = 100f;
                    survival.Stamina = 100f;
                    survival.Energy = 100f;
                    survival.Hunger = 100f;
                    survival.Thirst = 100f;
                    survival.Bladder = 0f;
                    survival.Bowel = 0f;
                }
                if (survivalRuntime.Inventory != null)
                {
                    survivalRuntime.Inventory.ClearAll();
                    survivalRuntime.Equipment?.RestoreEquipmentState(survivalRuntime.Inventory, -1, string.Empty, null);
                }
                survivalRuntime.Effects?.ClearAll();
            }

            var zones = FindObjectsByType<StreetZone>(FindObjectsInactive.Include);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null) zones[i].ResetForNewGame();
            }
            var empireRuntime = FindAnyObjectByType<Cuidacoches.Gameplay.Empire.EmpireRuntime>(FindObjectsInactive.Include);
            if (empireRuntime != null && empireRuntime.Roster != null) empireRuntime.Roster.Clear();
            var witnessSystem = FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>(FindObjectsInactive.Include);
            if (witnessSystem != null && witnessSystem.Router != null)
            {
                witnessSystem.Router.RecognitionState.RestoreWantedStars(0);
            }
            if (PoliceBribeRuntime != null && PoliceBribeRuntime.Ledger != null)
            {
                PoliceBribeRuntime.Ledger.RestoreSnapshot(new List<ZoneProtectionRecord>());
            }
            if (StreetJobsRuntime != null)
            {
                StreetJobsRuntime.Board?.ResetForNewGame();
                if (StreetJobsRuntime.TrustState != null)
                {
                    StreetJobsRuntime.TrustState.RestoreSnapshot(new Dictionary<string, int>());
                }
            }
            var eventsSystem = cityEventSystem != null ? cityEventSystem : CityEventSystem.Instance;
            if (eventsSystem != null) eventsSystem.ResetForNewGame();

            var spots = FindObjectsByType<SleepSpotInteractable>(FindObjectsInactive.Include);
            SleepSpotInteractable tentSpot = null;
            SleepSpotInteractable cardboardSpot = null;
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i] == null) continue;
                if (spots[i].IsCardboardFallback) cardboardSpot = spots[i];
                else tentSpot = spots[i];
            }
            if (tentSpot != null) tentSpot.SetTentState(TentState.Pitched);

            int day = 1;
            TimeBlock block = TimeBlock.Morning;
            if (timeOfDaySystem != null)
            {
                timeOfDaySystem.RestoreClock(1, 0f);
                if (timeOfDaySystem.Clock != null)
                {
                    day = timeOfDaySystem.Clock.DayNumber;
                    block = timeOfDaySystem.Clock.CurrentBlock;
                }
            }
            if (weatherSystem != null) weatherSystem.SetWeather(WeatherType.Clear);
            PhoneState?.ClearMessages();
            EventBus.Publish(new PhoneMessagesRestoredEvent(0));
            if (StreetJobsRuntime != null) StreetJobsRuntime.TriggerInitialRotation(day, block);

            StartingTraitApplier.Apply(startingTrait, survivalRuntime, tentSpot, cardboardSpot);
            survivalRuntime?.PublishVitals();
        }

        private void EnsureCoreState()
        {
            if (Wallet == null) Wallet = new WalletSystem(startingCash);
            if (TentStash == null) TentStash = new TentStash();
            if (PhoneState == null) PhoneState = new BurnerPhoneState();
            if (SaveManager == null) SaveManager = new SaveManager();
        }

        private void Awake()
        {
            _unityLookup = new UnityLocalizationLookup();
            LocaleService = new LocaleService(_unityLookup);
            LocaleService.OnLocaleChanged += _unityLookup.SyncUnitySelectedLocale;
            _unityLookup.SyncUnitySelectedLocale(LocaleService.CurrentLocaleCode);
            CoreServices.SetLocaleService(LocaleService);

            EnsureCoreState();

            if (parkingGuideController != null) parkingGuideController.SetWallet(Wallet);
            if (parkingDispatchController != null) parkingDispatchController.SetWallet(Wallet);
            if (valetDriveController != null) valetDriveController.SetWallet(Wallet);
            if (windshieldCleaner != null) windshieldCleaner.SetWallet(Wallet);
            if (shopQuickBuyHandler != null) shopQuickBuyHandler.SetWallet(Wallet);

            GameObject playerGo = parkingDispatchController != null
                ? parkingDispatchController.gameObject
                : null;
            if (playerGo == null)
            {
                var fps = FindAnyObjectByType<Cuidacoches.Gameplay.Player.FirstPersonController>();
                playerGo = fps != null ? fps.gameObject : GameObject.Find("Player");
            }
            if (playerGo != null)
            {
                var externalPark = playerGo.GetComponent<ExternalFirstPersonParkController>();
                if (externalPark == null)
                {
                    externalPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                }
                externalPark.SetWallet(Wallet);
                var preview = FindAnyObjectByType<ParkingGhostPreview>(FindObjectsInactive.Include);
                var fps = playerGo.GetComponent<Cuidacoches.Gameplay.Player.FirstPersonController>();
                var cam = playerGo.GetComponentInChildren<Camera>(true);
                externalPark.ConfigureRuntime(fps, cam, parkingDispatchController, preview, Wallet);
                var exitGuide = playerGo.GetComponent<CarExitGuideController>();
                if (exitGuide == null)
                {
                    exitGuide = playerGo.AddComponent<CarExitGuideController>();
                }
                exitGuide.ConfigureRuntime(fps, cam, parkingDispatchController, Wallet);
                if (parkingDispatchController != null)
                {
                    parkingDispatchController.SetExternalParkController(externalPark);
                    parkingDispatchController.SetExitGuideController(exitGuide);
                }
            }

            var playerKo = FindAnyObjectByType<PlayerKoHandler>();
            if (playerKo != null)
            {
                var prisonHandler = new Cuidacoches.Gameplay.Prison.PrisonSceneJailHandler(
                    Wallet,
                    survivalRuntime != null ? survivalRuntime.Inventory : null)
                {
                    Player = playerKo.transform,
                    CityWorldRoot = GameObject.Find("CityWorldRoot"),
                    AdditionalRootsToSuspend = new[]
                    {
                        GameObject.Find("CityParametric_Root"),
                        GameObject.Find("Hito22_RoadWaypointGraph")
                    },
                    EmpireRuntime = FindAnyObjectByType<Cuidacoches.Gameplay.Empire.EmpireRuntime>(),
                    PlayerZones = FindObjectsByType<Cuidacoches.Gameplay.Parking.StreetZone>()
                };
                var exitSpawn = GameObject.Find("ComisariaExitSpawn");
                prisonHandler.ComisariaExitSpawn = exitSpawn != null ? exitSpawn.transform : null;
                var witnessSystem = FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>();
                prisonHandler.Recognition = witnessSystem != null && witnessSystem.Router != null
                    ? witnessSystem.Router.RecognitionState
                    : null;
                if (timeOfDaySystem != null)
                {
                    prisonHandler.AdvanceHours = hours => timeOfDaySystem.AdvanceHours(hours);
                }
                playerKo.Configure(survivalRuntime, Wallet, prisonHandler);
            }

            WireTrack7Runtimes(FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>());
        }

        private void WireTrack7Runtimes(Cuidacoches.Gameplay.Crime.CrimeWitnessSystem witnessSystem)
        {
            var inv = survivalRuntime != null ? survivalRuntime.Inventory : null;
            var sharedTrust = new ContactTrustState();

            StreetJobsRuntime = GetComponent<StreetJobsRuntime>() ?? gameObject.AddComponent<StreetJobsRuntime>();
            StreetJobsRuntime.Configure(Wallet, sharedTrust, null, progressionRuntime);

            PoliceBribeRuntime = GetComponent<PoliceBribeRuntime>() ?? gameObject.AddComponent<PoliceBribeRuntime>();
            PoliceBribeRuntime.Configure(Wallet, inv, sharedTrust, witnessSystem);

            DoubleParkClampRuntime = GetComponent<DoubleParkClampRuntime>() ?? gameObject.AddComponent<DoubleParkClampRuntime>();
            DoubleParkClampRuntime.Configure(Wallet, inv, PoliceBribeRuntime.Ledger, witnessSystem);

            if (timeOfDaySystem != null && timeOfDaySystem.Clock != null)
            {
                int day = timeOfDaySystem.Clock.DayNumber;
                TimeBlock block = timeOfDaySystem.Clock.CurrentBlock;
                PoliceBribeRuntime.SetCurrentTime(day, block);
                DoubleParkClampRuntime.SetWorldContext(
                    block,
                    false,
                    false,
                    weatherSystem != null && weatherSystem.CurrentWeather == WeatherType.Rain);
            }
        }

        private void Update()
        {
            var prison = Cuidacoches.Gameplay.Prison.PrisonSceneJailHandler.ActiveInstance;
            if (prison != null && prison.IsPlayerInPrison)
            {
                prison.TickSession(Time.deltaTime);
            }
        }

        private void Start()
        {
            // E4: ya no se auto-carga el save al arrancar; "Continuar" llama LoadCurrentState explicitamente.
            if (StreetJobsRuntime != null)
            {
                int day = timeOfDaySystem != null && timeOfDaySystem.Clock != null ? timeOfDaySystem.Clock.DayNumber : 1;
                TimeBlock block = timeOfDaySystem != null && timeOfDaySystem.Clock != null ? timeOfDaySystem.Clock.CurrentBlock : TimeBlock.Morning;
                StreetJobsRuntime.TriggerInitialRotation(day, block);
            }
            if (startingTrait == StartingTraitId.None) return;
            var spots = FindObjectsByType<SleepSpotInteractable>(FindObjectsInactive.Include);
            SleepSpotInteractable tentSpot = null;
            SleepSpotInteractable cardboardSpot = null;
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i] == null) continue;
                if (spots[i].IsCardboardFallback) cardboardSpot = spots[i];
                else tentSpot = spots[i];
            }
            StartingTraitApplier.Apply(startingTrait, survivalRuntime, tentSpot, cardboardSpot);
        }

        private void OnEnable()
        {
            EnsureEventSubscriptions();
        }

        private void EnsureEventSubscriptions()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<GamblingRoundResolvedEvent>(HandleGamblingRoundResolved);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Subscribe<CarTheftAttemptResolvedEvent>(HandleCarTheftResolved);
            EventBus.Subscribe<CarLootedEvent>(HandleCarLooted);
        }

        private void OnDisable()
        {
            if (!_eventsSubscribed) return;
            _eventsSubscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<GamblingRoundResolvedEvent>(HandleGamblingRoundResolved);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Unsubscribe<CarTheftAttemptResolvedEvent>(HandleCarTheftResolved);
            EventBus.Unsubscribe<CarLootedEvent>(HandleCarLooted);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            // E13: se difiere al final del frame para que TimeOfDay/Weather/Progression ya hayan procesado el evento.
            _savePending = true;
        }

        private void LateUpdate()
        {
            if (!_savePending) return;
            _savePending = false;
            SaveCurrentState();
        }

        private void OnApplicationQuit()
        {
            if (_sessionStarted) SaveCurrentState();
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus && _sessionStarted) SaveCurrentState();
        }

        private void HandleGamblingRoundResolved(GamblingRoundResolvedEvent evt)
        {
            _totalGamblingNetProfit += evt.PayoutAmount - evt.BetAmount;
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            _timesArrested++;
        }

        private void HandleCarTheftResolved(CarTheftAttemptResolvedEvent evt)
        {
            if (evt.PreventedByPlayer || evt.PreventedByWorker) _carsSavedCount++;
        }

        private void HandleCarLooted(CarLootedEvent evt)
        {
            _carsLootedCount++;
        }

        public bool SaveCurrentState()
        {
            if (SaveManager == null || Wallet == null) return false;
            // E5: si el jugador esta preso no se guarda; recargar lo liberaria gratis.
            var prison = Cuidacoches.Gameplay.Prison.PrisonSceneJailHandler.ActiveInstance;
            if (prison != null && prison.IsPlayerInPrison) return false;
            var clock = timeOfDaySystem != null ? timeOfDaySystem.Clock : null;
            var data = new GameSaveData
            {
                dayNumber = clock != null ? clock.DayNumber : (survivalRuntime != null ? survivalRuntime.CurrentDay : 1),
                currentHour = clock != null ? clock.CurrentHour : 7f,
                timeBlock = clock != null ? clock.CurrentBlock : TimeBlock.Morning,
                weatherType = weatherSystem != null ? weatherSystem.CurrentWeather : WeatherType.Clear,
                walletCash = Wallet.Balance,
                tentStoredCash = TentStash != null ? TentStash.StoredCash : 0
            };

            var playerTransform = ResolvePlayerTransform();
            if (playerTransform != null && !IsPlayerInActivity())
            {
                var playerPos = playerTransform.position;
                if (!float.IsNaN(playerPos.x) && !float.IsNaN(playerPos.y) && !float.IsNaN(playerPos.z))
                {
                    data.hasPlayerPosition = true;
                    data.playerPosX = playerPos.x;
                    data.playerPosY = playerPos.y;
                    data.playerPosZ = playerPos.z;
                    data.playerRotY = playerTransform.eulerAngles.y;
                }
            }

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
            if (survivalRuntime != null && survivalRuntime.Equipment != null)
            {
                data.equippedMaskItemId = survivalRuntime.Equipment.EquippedMaskItemId;
                data.activeWeaponHotbarIndex = survivalRuntime.Equipment.ActiveWeaponHotbarIndex;
                data.equippedGearIds.Clear();
                var gearIds = survivalRuntime.Equipment.EquippedGearIds;
                for (int i = 0; i < gearIds.Count; i++)
                {
                    if (!string.IsNullOrEmpty(gearIds[i])) data.equippedGearIds.Add(gearIds[i]);
                }
            }
            data.purchasedZoneIds.Clear();
            foreach (var purchasedZoneId in ZoneAcquisitionService.Shared.PurchasedZoneIds)
            {
                if (!string.IsNullOrEmpty(purchasedZoneId)) data.purchasedZoneIds.Add(purchasedZoneId);
            }
            var empireRuntime = FindAnyObjectByType<Cuidacoches.Gameplay.Empire.EmpireRuntime>(FindObjectsInactive.Include);
            ExportHiredWorkers(data, empireRuntime != null ? empireRuntime.Roster : null);
            var witnessSystem = FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>(FindObjectsInactive.Include);
            data.wantedStars = witnessSystem != null && witnessSystem.Router != null
                ? witnessSystem.Router.RecognitionState.WantedStars
                : 0;
            data.totalGamblingNetProfit = _totalGamblingNetProfit;
            data.timesArrested = _timesArrested;
            data.carsSavedCount = _carsSavedCount;
            data.carsLootedCount = _carsLootedCount;
            data.contactTrusts.Clear();
            if (StreetJobsRuntime != null && StreetJobsRuntime.TrustState != null)
            {
                foreach (var kvp in StreetJobsRuntime.TrustState.ExportSnapshot())
                {
                    data.contactTrusts.Add(new SavedContactTrust { contactId = kvp.Key, trustValue = kvp.Value });
                }
            }
            data.zoneProtections.Clear();
            if (PoliceBribeRuntime != null && PoliceBribeRuntime.Ledger != null)
            {
                var protections = PoliceBribeRuntime.Ledger.ExportSnapshot();
                for (int i = 0; i < protections.Count; i++)
                {
                    data.zoneProtections.Add(new SavedZoneProtection
                    {
                        zoneId = protections[i].ZoneId,
                        blocksRemaining = protections[i].BlocksRemaining,
                        lastPaidAmount = protections[i].LastPaidAmount
                    });
                }
            }
            if (TentStash != null)
            {
                data.tentHasExtraStash = TentStash.HasExtraStash;
                data.tentHasPadlock = TentStash.HasPadlock;
                data.tentHasMattress = TentStash.HasMattress;
                if (TentStash.Items != null)
                {
                    var stashSlots = TentStash.Items.Slots;
                    for (int i = 0; i < stashSlots.Count; i++)
                    {
                        if (stashSlots[i].Item != null && stashSlots[i].Count > 0)
                        {
                            data.tentStashItems.Add(new SavedItemStack { itemId = stashSlots[i].Item.Id, count = stashSlots[i].Count });
                        }
                    }
                }
            }
            if (survivalRuntime != null && survivalRuntime.Effects != null)
            {
                data.activeStatusEffects.Clear();
                var effectSnapshots = new List<StatusEffectSnapshot>();
                survivalRuntime.Effects.ExportActive(effectSnapshots);
                for (int i = 0; i < effectSnapshots.Count; i++)
                {
                    data.activeStatusEffects.Add(new SavedActiveStatusEffect
                    {
                        effectId = effectSnapshots[i].EffectId,
                        remainingSeconds = effectSnapshots[i].RemainingSeconds
                    });
                }
            }
            var events = cityEventSystem != null ? cityEventSystem : CityEventSystem.Instance;
            if (events != null)
            {
                events.ExportActiveEvents(data.activeCityEvents);
            }
            if (StreetJobsRuntime != null && StreetJobsRuntime.Board != null)
            {
                StreetJobsRuntime.Board.ExportActiveJobs(data.activeStreetJobs);
                data.streetJobsCompletedCount = StreetJobsRuntime.Board.CompletedCount;
                data.streetJobsExpiredCount = StreetJobsRuntime.Board.ExpiredCount;
            }
            if (PhoneState != null && PhoneState.Messages != null)
            {
                var msgs = PhoneState.Messages;
                int start = msgs.Count > BurnerPhoneState.MaxPersistedMessages
                    ? msgs.Count - BurnerPhoneState.MaxPersistedMessages
                    : 0;
                for (int i = start; i < msgs.Count; i++)
                {
                    var msg = msgs[i];
                    if (msg == null) continue;
                    data.phoneMessages.Add(new SavedPhoneMessage
                    {
                        sender = msg.Sender ?? string.Empty,
                        messageKey = msg.MessageKey ?? string.Empty,
                        isRead = msg.IsRead
                    });
                }
            }
            var sleepSpots = FindObjectsByType<SleepSpotInteractable>(FindObjectsInactive.Include);
            for (int i = 0; i < sleepSpots.Length; i++)
            {
                if (sleepSpots[i] != null && !sleepSpots[i].IsCardboardFallback)
                {
                    data.tentState = sleepSpots[i].CurrentTentState;
                    break;
                }
            }
            var cuidacochesList = FindObjectsByType<CuidacochesAI>(FindObjectsInactive.Include);
            for (int i = 0; i < cuidacochesList.Length; i++)
            {
                var c = cuidacochesList[i];
                if (c != null && c.Logic != null)
                {
                    data.npcRelationships.Add(new SavedNpcRelationship
                    {
                        npcId = c.Logic.NpcId,
                        relationshipScore = c.Logic.RelationshipScore
                    });
                }
            }
            var zones = FindObjectsByType<StreetZone>(FindObjectsInactive.Include);
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] != null)
                {
                    data.zoneOwners.Add(new SavedZoneOwner
                    {
                        zoneId = zones[i].ZoneId,
                        ownerId = zones[i].OwnerId,
                        streetReputation = zones[i].StreetReputation
                    });
                }
            }
            var vehicles = FindObjectsByType<PlayerPoorVehicleController>(FindObjectsInactive.Include);
            for (int i = 0; i < vehicles.Length; i++)
            {
                var vehicle = vehicles[i];
                if (vehicle == null || !vehicle.IsOwned || vehicle.State == null || vehicle.State.Data == null) continue;
                var saved = new SavedPoorVehicle
                {
                    vehicleId = vehicle.VehicleId,
                    vehicleType = vehicle.State.Data.VehicleType,
                    posX = vehicle.transform.position.x,
                    posY = vehicle.transform.position.y,
                    posZ = vehicle.transform.position.z,
                    fuel01 = vehicle.State.Fuel01
                };
                var trunk = vehicle.State.Trunk;
                if (trunk != null)
                {
                    var slots = trunk.Slots;
                    for (int s = 0; s < slots.Count; s++)
                    {
                        if (slots[s].Item != null && slots[s].Count > 0)
                        {
                            saved.trunkItems.Add(new SavedItemStack { itemId = slots[s].Item.Id, count = slots[s].Count });
                        }
                    }
                }
                data.ownedVehicles.Add(saved);
            }
            data.startingTrait = startingTrait;
            if (progressionRuntime != null && progressionRuntime.State != null)
            {
                data.level = progressionRuntime.State.Level;
                data.xp = progressionRuntime.State.Xp;
                data.skillPoints = progressionRuntime.State.SkillPoints;
                if (progressionRuntime.SkillTree != null)
                {
                    foreach (var skillId in progressionRuntime.SkillTree.UnlockedSkillIds)
                    {
                        data.unlockedSkillIds.Add(skillId);
                    }
                }
                if (progressionRuntime.Milestones != null)
                {
                    foreach (var milestoneId in progressionRuntime.Milestones.CompletedIds)
                    {
                        data.completedMilestoneIds.Add(milestoneId);
                    }
                    foreach (var kvp in progressionRuntime.Milestones.ProgressById)
                    {
                        if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value > 0 && !progressionRuntime.Milestones.IsCompleted(kvp.Key))
                        {
                            data.milestoneProgress.Add(new SavedMilestoneProgress
                            {
                                milestoneId = kvp.Key,
                                progress = kvp.Value
                            });
                        }
                    }
                }
            }
            return SaveManager.Save(data);
        }

        public bool LoadCurrentState()
        {
            if (SaveManager == null || !SaveManager.TryLoad(out var data)) return false;
            if (!RestoreLoadedState(data)) return false;
            if (data.npcRelationships != null && data.npcRelationships.Count > 0)
            {
                var cuidacochesList = FindObjectsByType<CuidacochesAI>(FindObjectsInactive.Include);
                for (int i = 0; i < cuidacochesList.Length; i++)
                {
                    var c = cuidacochesList[i];
                    if (c == null || c.Logic == null) continue;
                    for (int j = 0; j < data.npcRelationships.Count; j++)
                    {
                        if (data.npcRelationships[j].npcId == c.Logic.NpcId)
                        {
                            c.Logic.SetRelationshipScoreRaw(data.npcRelationships[j].relationshipScore);
                            break;
                        }
                    }
                }
            }
            if (data.zoneOwners != null && data.zoneOwners.Count > 0)
            {
                var zones = FindObjectsByType<StreetZone>(FindObjectsInactive.Include);
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i] == null) continue;
                    for (int j = 0; j < data.zoneOwners.Count; j++)
                    {
                        if (data.zoneOwners[j].zoneId == zones[i].ZoneId)
                        {
                            zones[i].SetOwner(data.zoneOwners[j].ownerId);
                            zones[i].RestoreReputation(data.zoneOwners[j].streetReputation);
                            break;
                        }
                    }
                }
            }

            int day = Mathf.Max(1, data.dayNumber);
            float hour = data.currentHour > 0f && !float.IsNaN(data.currentHour) && !float.IsInfinity(data.currentHour)
                ? data.currentHour
                : 7f;
            TimeBlock block = data.timeBlock;
            if (timeOfDaySystem != null && timeOfDaySystem.Clock != null)
            {
                block = timeOfDaySystem.Clock.GetBlockForHour(hour);
            }

            // E15e: restaurar trabajos activos antes del pulso de bloque para que la rotacion no los pise.
            if (StreetJobsRuntime != null && StreetJobsRuntime.Board != null)
            {
                StreetJobsRuntime.Board.RestoreCounters(data.streetJobsCompletedCount, data.streetJobsExpiredCount);
                StreetJobsRuntime.Board.RestoreActiveJobs(data.activeStreetJobs, day, block);
            }

            // E16: los estaticos del rasgo deben estar aplicados antes de recalcular MaxHealth por progresion.
            startingTrait = data.startingTrait;
            ApplyLoadedStartingTrait();

            if (timeOfDaySystem != null)
            {
                // E18: restaura reloj + dia + luz + tiendas y publica TimeBlockChangedEvent una sola vez.
                timeOfDaySystem.RestoreClock(day, hour);
                if (timeOfDaySystem.Clock != null) block = timeOfDaySystem.Clock.CurrentBlock;
            }
            // E15e: recien despues del reloj, reemplazar eventos activos por los guardados.
            var eventsSystem = cityEventSystem != null ? cityEventSystem : CityEventSystem.Instance;
            if (eventsSystem != null)
            {
                eventsSystem.RestoreActiveEvents(data.activeCityEvents, day, block);
            }
            if (weatherSystem != null)
            {
                weatherSystem.SetWeather(data.weatherType);
            }
            if (progressionRuntime != null)
            {
                var milestoneProgressPairs = new List<KeyValuePair<string, int>>();
                if (data.milestoneProgress != null)
                {
                    for (int i = 0; i < data.milestoneProgress.Count; i++)
                    {
                        var mp = data.milestoneProgress[i];
                        if (!string.IsNullOrEmpty(mp.milestoneId) && mp.progress > 0)
                        {
                            milestoneProgressPairs.Add(new KeyValuePair<string, int>(mp.milestoneId, mp.progress));
                        }
                    }
                }
                progressionRuntime.RestoreProgressForLoad(
                    data.level,
                    data.xp,
                    data.skillPoints,
                    data.unlockedSkillIds,
                    data.completedMilestoneIds,
                    milestoneProgressPairs);
            }
            // E17: si el reloj no publico el evento (o no habia trabajos guardados), rotar trabajos iniciales.
            if (StreetJobsRuntime != null)
            {
                StreetJobsRuntime.TriggerInitialRotation(day, block);
            }
            RestoreOwnedVehicles(data.ownedVehicles);
            // E15a: restaurar pose solo si el jugador no estaba en una actividad al guardar.
            if (data.hasPlayerPosition && !IsPlayerInActivity())
            {
                RestorePlayerPose(
                    new Vector3(data.playerPosX, data.playerPosY, data.playerPosZ),
                    data.playerRotY);
            }
            _savePending = false;
            _sessionStarted = true;
            return true;
        }

        /// <summary>
        /// Restores money, inventory, tent stash, tent state and equipment from a save payload
        /// (migrating v1 -> v2 if needed). Safe to call without scene NPCs/world objects present.
        /// </summary>
        public bool RestoreLoadedState(GameSaveData data)
        {
            if (data == null) return false;
            data = Cuidacoches.Gameplay.Save.SaveManager.MigrateIfNeeded(data);
            EnsureCoreState();

            if (Wallet != null)
            {
                Wallet.RestoreBalance(data.walletCash);
            }
            if (TentStash != null)
            {
                // E15b: aplicar mejoras antes de repoblar para no perder items en el baul extendido.
                TentStash.RestoreUpgrades(data.tentHasExtraStash, data.tentHasPadlock, data.tentHasMattress);
                TentStash.SetStoredCashRaw(data.tentStoredCash);
                RestoreBagFromSaved(TentStash.Items, data.tentStashItems);
            }
            if (PhoneState != null)
            {
                var restoredMsgs = new List<BurnerPhoneMessage>();
                if (data.phoneMessages != null)
                {
                    for (int i = 0; i < data.phoneMessages.Count; i++)
                    {
                        var m = data.phoneMessages[i];
                        restoredMsgs.Add(new BurnerPhoneMessage
                        {
                            Sender = m.sender ?? string.Empty,
                            MessageKey = m.messageKey ?? string.Empty,
                            IsRead = m.isRead
                        });
                    }
                }
                PhoneState.RestoreMessages(restoredMsgs);
                EventBus.Publish(new PhoneMessagesRestoredEvent(PhoneState.UnreadCount));
            }
            if (survivalRuntime != null)
            {
                survivalRuntime.CurrentDay = data.dayNumber;
                if (survivalRuntime.Survival != null)
                {
                    survivalRuntime.Survival.Health = data.health;
                    survivalRuntime.Survival.Stamina = data.stamina;
                    survivalRuntime.Survival.Energy = data.energy;
                    survivalRuntime.Survival.Hunger = data.hunger;
                    survivalRuntime.Survival.Thirst = data.thirst;
                    survivalRuntime.Survival.Bladder = data.bladder;
                    survivalRuntime.Survival.Bowel = data.bowel;
                }
                if (survivalRuntime.Addiction != null)
                {
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Nicotine, data.nicotineAddiction, data.nicotineCraving);
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Alcohol, data.alcoholAddiction, data.alcoholCraving);
                    survivalRuntime.Addiction.SetRaw(AddictionAxis.Substances, data.substancesAddiction, data.substancesCraving);
                }
                if (survivalRuntime.Inventory != null)
                {
                    RestoreBagFromSaved(survivalRuntime.Inventory, data.inventoryItems);
                    if (survivalRuntime.Equipment != null)
                    {
                        survivalRuntime.Equipment.RestoreEquipmentState(
                            survivalRuntime.Inventory,
                            data.activeWeaponHotbarIndex,
                            data.equippedMaskItemId,
                            data.equippedGearIds);
                    }
                }
                if (survivalRuntime.Effects != null)
                {
                    // E15c: efectos activos (id + tiempo restante); el aftermath queda enlazado en la definicion.
                    var snapshots = new List<StatusEffectSnapshot>();
                    if (data.activeStatusEffects != null)
                    {
                        for (int i = 0; i < data.activeStatusEffects.Count; i++)
                        {
                            var saved = data.activeStatusEffects[i];
                            if (string.IsNullOrEmpty(saved.effectId) || saved.remainingSeconds <= 0f) continue;
                            snapshots.Add(new StatusEffectSnapshot
                            {
                                EffectId = saved.effectId,
                                RemainingSeconds = saved.remainingSeconds
                            });
                        }
                    }
                    survivalRuntime.Effects.RestoreActive(snapshots, ResolveStatusEffectById);
                    EventBus.Publish(new StatusEffectsChangedEvent(
                        survivalRuntime.Effects.ActiveCount,
                        survivalRuntime.Effects.HasHangover,
                        false,
                        survivalRuntime.Effects.HasSmellDebuff));
                }
                survivalRuntime.PublishVitals();
            }

            var spots = FindObjectsByType<SleepSpotInteractable>(FindObjectsInactive.Include);
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i] == null || spots[i].IsCardboardFallback) continue;
                spots[i].SetTentState(data.tentState);
                break;
            }
            ZoneAcquisitionService.Shared.ClearPurchasedZones();
            if (data.purchasedZoneIds != null)
            {
                for (int i = 0; i < data.purchasedZoneIds.Count; i++)
                {
                    ZoneAcquisitionService.Shared.RegisterPurchasedZone(data.purchasedZoneIds[i]);
                }
            }
            var empireRuntime = FindAnyObjectByType<Cuidacoches.Gameplay.Empire.EmpireRuntime>(FindObjectsInactive.Include);
            if (empireRuntime != null) ImportHiredWorkers(data, empireRuntime.Roster, null);
            var witnessSystem = FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>(FindObjectsInactive.Include);
            if (witnessSystem != null && witnessSystem.Router != null)
            {
                witnessSystem.Router.RecognitionState.RestoreWantedStars(data.wantedStars);
            }
            _totalGamblingNetProfit = data.totalGamblingNetProfit;
            _timesArrested = data.timesArrested;
            _carsSavedCount = data.carsSavedCount;
            _carsLootedCount = data.carsLootedCount;
            if (StreetJobsRuntime != null && StreetJobsRuntime.TrustState != null && data.contactTrusts != null && data.contactTrusts.Count > 0)
            {
                var trustMap = new System.Collections.Generic.Dictionary<string, int>(data.contactTrusts.Count);
                for (int i = 0; i < data.contactTrusts.Count; i++)
                {
                    var ct = data.contactTrusts[i];
                    if (!string.IsNullOrEmpty(ct.contactId)) trustMap[ct.contactId] = ct.trustValue;
                }
                StreetJobsRuntime.TrustState.RestoreSnapshot(trustMap);
            }
            if (PoliceBribeRuntime != null && PoliceBribeRuntime.Ledger != null && data.zoneProtections != null)
            {
                var protections = new System.Collections.Generic.List<ZoneProtectionRecord>(data.zoneProtections.Count);
                for (int i = 0; i < data.zoneProtections.Count; i++)
                {
                    var p = data.zoneProtections[i];
                    if (!string.IsNullOrEmpty(p.zoneId) && p.blocksRemaining > 0)
                    {
                        protections.Add(new ZoneProtectionRecord(p.zoneId, p.blocksRemaining, p.lastPaidAmount));
                    }
                }
                PoliceBribeRuntime.Ledger.RestoreSnapshot(protections);
            }
            return true;
        }

        /// <summary>Vuelca la plantilla de empleados y sus cajas al payload de save v2.</summary>
        public static void ExportHiredWorkers(GameSaveData data, Cuidacoches.Gameplay.Empire.WorkerRosterState roster)
        {
            if (data == null) return;
            if (data.hiredWorkers == null) data.hiredWorkers = new System.Collections.Generic.List<SavedHiredWorker>();
            data.hiredWorkers.Clear();
            if (roster == null) return;
            var workers = roster.Workers;
            for (int i = 0; i < workers.Count; i++)
            {
                var worker = workers[i];
                if (worker == null || string.IsNullOrEmpty(worker.WorkerId)) continue;
                data.hiredWorkers.Add(new SavedHiredWorker
                {
                    workerId = worker.WorkerId,
                    assignedZoneId = worker.AssignedZoneId ?? string.Empty,
                    personality = worker.Personality,
                    declaredCash = worker.DeclaredCash,
                    skimmedCash = worker.SkimmedCash,
                    loyalty = worker.Loyalty,
                    slackingSuppressedUntilHour = worker.SlackingSuppressedUntilHour
                });
            }
        }

        /// <summary>Restaura la plantilla de empleados y reasigna sus cuadras desde un save.</summary>
        public static void ImportHiredWorkers(
            GameSaveData data,
            Cuidacoches.Gameplay.Empire.WorkerRosterState roster,
            System.Collections.Generic.IEnumerable<StreetZone> zones)
        {
            if (data == null || roster == null) return;
            var zoneList = zones != null
                ? new System.Collections.Generic.List<StreetZone>(zones)
                : new System.Collections.Generic.List<StreetZone>(FindObjectsByType<StreetZone>());
            for (int i = 0; i < zoneList.Count; i++)
            {
                if (zoneList[i] != null) zoneList[i].AssignedWorkerIds.Clear();
            }
            roster.Clear();
            if (data.hiredWorkers == null) return;
            for (int i = 0; i < data.hiredWorkers.Count; i++)
            {
                var saved = data.hiredWorkers[i];
                if (saved == null || string.IsNullOrEmpty(saved.workerId)) continue;
                StreetZone zone = null;
                if (!string.IsNullOrEmpty(saved.assignedZoneId))
                {
                    for (int z = 0; z < zoneList.Count; z++)
                    {
                        if (zoneList[z] != null && zoneList[z].ZoneId == saved.assignedZoneId)
                        {
                            zone = zoneList[z];
                            break;
                        }
                    }
                }
                var worker = new Cuidacoches.Gameplay.Empire.WorkerRecord
                {
                    WorkerId = saved.workerId,
                    AssignedZoneId = saved.assignedZoneId ?? string.Empty,
                    Personality = saved.personality,
                    DeclaredCash = saved.declaredCash,
                    SkimmedCash = saved.skimmedCash,
                    Loyalty = saved.loyalty,
                    SlackingSuppressedUntilHour = saved.slackingSuppressedUntilHour,
                    WorkState = zone != null ? Cuidacoches.Core.Types.WorkerWorkState.Working : Cuidacoches.Core.Types.WorkerWorkState.Idle
                };
                roster.RestoreWorker(worker, zone);
            }
        }

        private void RestoreBagFromSaved(InventoryBag bag, System.Collections.Generic.List<SavedItemStack> items)
        {
            if (bag == null) return;
            bag.ClearAll();
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].count <= 0) continue;
                var item = FindCatalogItem(items[i].itemId);
                if (item == null) continue;
                bag.TryAdd(item, items[i].count);
            }
        }

        private void ApplyLoadedStartingTrait()
        {
            var spots = FindObjectsByType<SleepSpotInteractable>(FindObjectsInactive.Include);
            SleepSpotInteractable tentSpot = null;
            SleepSpotInteractable cardboardSpot = null;
            for (int i = 0; i < spots.Length; i++)
            {
                if (spots[i] == null) continue;
                if (spots[i].IsCardboardFallback) cardboardSpot = spots[i];
                else tentSpot = spots[i];
            }
            StartingTraitApplier.Apply(startingTrait, null, tentSpot, cardboardSpot);
        }

        private Transform ResolvePlayerTransform()
        {
            if (parkingDispatchController != null) return parkingDispatchController.transform;
            var fps = FindAnyObjectByType<Cuidacoches.Gameplay.Player.FirstPersonController>(FindObjectsInactive.Include);
            if (fps != null) return fps.transform;
            var playerGo = GameObject.Find("Player");
            return playerGo != null ? playerGo.transform : null;
        }

        private bool IsPlayerInActivity()
        {
            if (valetDriveController != null && valetDriveController.IsDriving) return true;
            if (windshieldCleaner != null && windshieldCleaner.IsCleaning) return true;
            if (parkingGuideController != null && (parkingGuideController.IsGuiding || parkingGuideController.IsBusy)) return true;
            if (parkingDispatchController != null)
            {
                var externalPark = parkingDispatchController.GetComponent<ExternalFirstPersonParkController>();
                if (externalPark != null && externalPark.IsActive) return true;
            }
            return false;
        }

        private void RestorePlayerPose(Vector3 position, float yaw)
        {
            if (float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z)) return;
            var player = ResolvePlayerTransform();
            if (player == null) return;
            var cc = player.GetComponent<CharacterController>();
            bool wasEnabled = cc != null && cc.enabled;
            if (wasEnabled) cc.enabled = false;
            player.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            Physics.SyncTransforms();
            if (wasEnabled) cc.enabled = true;
        }

        private StatusEffectSO ResolveStatusEffectById(string effectId)
        {
            if (string.IsNullOrEmpty(effectId)) return null;
            var known = StatusEffectRunner.FindKnownEffect(effectId);
            if (known != null) return known;
            if (itemCatalog != null)
            {
                for (int i = 0; i < itemCatalog.Length; i++)
                {
                    if (!(itemCatalog[i] is ConsumableItemSO consumable) || consumable.StatusEffectsToApply == null) continue;
                    for (int e = 0; e < consumable.StatusEffectsToApply.Length; e++)
                    {
                        var effect = consumable.StatusEffectsToApply[e];
                        if (effect != null && effect.Id == effectId) return effect;
                    }
                }
            }
            var loaded = Resources.FindObjectsOfTypeAll<StatusEffectSO>();
            for (int i = 0; i < loaded.Length; i++)
            {
                if (loaded[i] != null && loaded[i].Id == effectId) return loaded[i];
            }
            return null;
        }

        private void RestoreOwnedVehicles(System.Collections.Generic.List<SavedPoorVehicle> ownedVehicles)
        {
            if (ownedVehicles == null || ownedVehicles.Count == 0) return;
            var vehicles = FindObjectsByType<PlayerPoorVehicleController>(FindObjectsInactive.Include);
            for (int i = 0; i < ownedVehicles.Count; i++)
            {
                var saved = ownedVehicles[i];
                if (saved == null) continue;
                for (int v = 0; v < vehicles.Length; v++)
                {
                    var controller = vehicles[v];
                    if (controller == null || controller.VehicleId != saved.vehicleId) continue;
                    if (controller.State == null) continue;
                    controller.State.LoadFuel(saved.fuel01);
                    controller.transform.position = new Vector3(saved.posX, saved.posY, saved.posZ);
                    if (saved.trunkItems != null)
                    {
                        controller.State.RestoreTrunkItems(saved.trunkItems, FindCatalogItem);
                    }
                    break;
                }
            }
        }

        /// <summary>Busca un item del catalogo por Id (loot, ganzuas, mascaras, etc.).</summary>
        public ItemSO ResolveCatalogItem(string itemId)
        {
            return FindCatalogItem(itemId);
        }

        private ItemSO FindCatalogItem(string itemId)
        {
            if (itemCatalog == null || string.IsNullOrEmpty(itemId)) return null;
            for (int i = 0; i < itemCatalog.Length; i++)
            {
                if (itemCatalog[i] != null && itemCatalog[i].Id == itemId) return itemCatalog[i];
            }
            return null;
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

        public void ConfigureHito5(TimeOfDaySystem time, WeatherSystem weather, CityEventSystem events, ItemSO[] items = null)
        {
            timeOfDaySystem = time;
            weatherSystem = weather;
            cityEventSystem = events;
            if (items != null) itemCatalog = items;
        }

        public void ConfigureHito6(ProgressionRuntime progression, StartingTraitId trait = StartingTraitId.None)
        {
            progressionRuntime = progression;
            startingTrait = trait;
        }
    }
}
