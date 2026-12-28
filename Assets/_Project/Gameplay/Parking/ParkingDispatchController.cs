using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    public class ParkingDispatchController : MonoBehaviour
    {
        [SerializeField] private StreetZone streetZone;
        [SerializeField] private TrafficSpawner trafficSpawner;
        [SerializeField] private TrafficSpawner[] extraSpawners;
        [SerializeField] private ParkingGhostPreview ghostPreview;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float aimMaxDistance = 24f;
        [SerializeField] private LayerMask curbRaycastMask = ~0;
        [SerializeField] private bool autoParkUnlocked = false;
        [SerializeField] private ParkingGuideController manualGuideController;
        [SerializeField] private ExternalFirstPersonParkController externalParkController;
        [SerializeField] private CarExitGuideController exitGuideController;
        [SerializeField] private bool preferExternalFirstPersonPark = false;
        [SerializeField] private bool enableValetOffers = false;

        private WalletSystem _wallet;
        private InputActionMap _onFootMap;
        private InputAction _interactAction;
        private InputAction _rejectAction;
        private bool _showingPrompt;
        private string _lastPromptKey;
        private string _lastPromptHint;
        private bool _isValetDriving;
        private WindshieldCleaner _cleaner;
        private Player.InteractionRaycaster _raycaster;
        private Player.FirstPersonController _fps;

        public bool AutoParkUnlocked => autoParkUnlocked;
        public bool ValetOffersEnabled => enableValetOffers;
        public bool IsValetDriving => _isValetDriving;
        public bool IsManualGuideBusy => manualGuideController != null && manualGuideController.IsBusy;
        public bool IsExitGuideBusy => exitGuideController != null && exitGuideController.IsGuiding;
        public event Action<CarAIController> OnValetAccepted;

        private void Awake()
        {
            _cleaner = GetComponent<WindshieldCleaner>();
            _raycaster = GetComponent<Player.InteractionRaycaster>();
            _fps = GetComponent<Player.FirstPersonController>();
            if (externalParkController == null) externalParkController = GetComponent<ExternalFirstPersonParkController>();
            if (exitGuideController == null) exitGuideController = GetComponent<CarExitGuideController>();
            BindInput();
        }

        private void OnDisable()
        {
            if (ghostPreview != null) ghostPreview.Hide();
            ClearPrompt();
        }

        public void ConfigureRuntime(
            StreetZone zone,
            WalletSystem wallet,
            TrafficSpawner spawner,
            ParkingGhostPreview preview,
            Camera cam,
            InputActionAsset actions)
        {
            streetZone = zone;
            _wallet = wallet;
            trafficSpawner = spawner;
            ghostPreview = preview;
            playerCamera = cam;
            if (actions != null) inputActions = actions;
            BindInput();
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;
        public void SetAutoParkUnlocked(bool unlocked) => autoParkUnlocked = unlocked;
        public void SetValetOffersEnabled(bool enabled) => enableValetOffers = enabled;
        public void SetManualGuideController(ParkingGuideController guide) => manualGuideController = guide;
        public void SetExternalParkController(ExternalFirstPersonParkController controller) => externalParkController = controller;
        public void SetExitGuideController(CarExitGuideController controller) => exitGuideController = controller;
        public void SetPreferExternalFirstPersonPark(bool prefer) => preferExternalFirstPersonPark = prefer;

        public bool StartExternalFirstPersonPark(CarAIController car, CurbSpotQueryResult spot)
        {
            if (_isValetDriving || IsManualGuideBusy || IsExitGuideBusy) return false;
            if (car == null || !spot.Fits || externalParkController == null) return false;
            StreetZone zone = car.Zone != null ? car.Zone : streetZone;
            bool started = externalParkController.StartExternalPark(car, spot, zone);
            if (started)
            {
                ResetPromptSilently();
            }
            return started;
        }

        public void SetValetDrivingActive(bool active)
        {
            _isValetDriving = active;
            if (active)
            {
                ghostPreview?.Hide();
                ClearPrompt();
            }
        }

        public bool DispatchAutoPark(CarAIController car, CurbSpotQueryResult spot)
        {
            if (car == null || !spot.Fits) return false;
            return car.StartAutoPark(spot, _wallet);
        }

        public bool DispatchNonValetCar(CarAIController car, CurbSpotQueryResult spot)
        {
            if (car == null || !spot.Fits) return false;
            if (preferExternalFirstPersonPark && externalParkController != null)
            {
                return StartExternalFirstPersonPark(car, spot);
            }
            if (autoParkUnlocked)
            {
                return DispatchAutoPark(car, spot);
            }
            if (manualGuideController != null)
            {
                return manualGuideController.StartManualGuideForCar(car, spot);
            }
            return false;
        }

        public bool RejectValetOffer(CarAIController car, CurbSpotQueryResult fallbackSpot)
        {
            if (car == null) return false;
            if (!fallbackSpot.Fits)
            {
                car.CancelAndDepart();
                return false;
            }
            if (!DispatchNonValetCar(car, fallbackSpot))
            {
                car.CancelAndDepart();
                return false;
            }
            return true;
        }

        public bool AcceptValetOffer(CarAIController car)
        {
            if (!enableValetOffers || _isValetDriving || car == null || !car.IsValetOffered) return false;
            if (car.State != CarState.Approaching && car.State != CarState.WaitingForSpot) return false;
            if (OnValetAccepted == null) return false;

            car.EnterValetMode();
            ghostPreview?.Hide();
            ClearPrompt();
            OnValetAccepted.Invoke(car);
            return true;
        }

        private StreetZone ResolveActiveZone(TrafficSpawner chosenSpawner)
        {
            if (chosenSpawner != null && chosenSpawner.Zone != null) return chosenSpawner.Zone;
            return streetZone;
        }

        private TrafficSpawner ResolveActiveSpawner(out StreetZone activeZone)
        {
            activeZone = null;
            TrafficSpawner best = null;
            StreetZone bestZone = null;
            float bestDist = float.MaxValue;
            ConsiderSpawner(trafficSpawner, ref best, ref bestZone, ref bestDist);
            if (extraSpawners != null)
            {
                for (int i = 0; i < extraSpawners.Length; i++)
                {
                    ConsiderSpawner(extraSpawners[i], ref best, ref bestZone, ref bestDist);
                }
            }
            activeZone = bestZone;
            return best;
        }

        private void ConsiderSpawner(
            TrafficSpawner spawner,
            ref TrafficSpawner best,
            ref StreetZone bestZone,
            ref float bestDist)
        {
            if (spawner == null || spawner.Zone == null) return;
            var waitingCar = spawner.GetFirstWaitingCar();
            if (waitingCar == null || waitingCar.Archetype == null) return;
            var zone = spawner.Zone;
            float dist = Vector3.Distance(transform.position, zone.CurbMetersToWorld(zone.CurbLengthMeters * 0.5f));
            float maxRange = Mathf.Max(12f, zone.CurbLengthMeters * 0.5f + 10f);
            if (dist > maxRange) return;
            if (best == null || dist < bestDist)
            {
                best = spawner;
                bestZone = zone;
                bestDist = dist;
            }
        }

        private void Update()
        {
            if (externalParkController != null && externalParkController.IsActive) return;
            if (IsExitGuideBusy) { ghostPreview?.Hide(); ClearPrompt(); return; }
            if (_isValetDriving || streetZone == null || playerCamera == null) return;
            if (manualGuideController != null && manualGuideController.IsBusy) return;
            if (_raycaster != null) _raycaster.RefreshTargetNow();
            if ((_fps != null && _fps.IsMovementLocked) || (_cleaner != null && _cleaner.IsCleaning))
            {
                ghostPreview?.Hide();
                ClearPrompt();
                return;
            }
            if (_raycaster != null && _raycaster.CurrentTarget != null)
            {
                ghostPreview?.Hide();
                ResetPromptSilently();
                return;
            }

            TrafficSpawner activeSpawner = ResolveActiveSpawner(out StreetZone activeZone);
            if (activeSpawner == null) { ghostPreview?.Hide(); ClearPrompt(); return; }
            CarAIController waitingCar = activeSpawner.GetFirstWaitingCar();
            if (waitingCar == null || waitingCar.Archetype == null)
            {
                ghostPreview?.Hide();
                ClearPrompt();
                return;
            }
            StreetZone zone = activeZone ?? streetZone;

            if (enableValetOffers && waitingCar.IsValetOffered && waitingCar.State == CarState.WaitingForSpot)
            {
                Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
                CurbSpotQueryResult spot = default;
                bool aimingStreet = Physics.Raycast(ray, out RaycastHit hit, aimMaxDistance, curbRaycastMask)
                                    && ParkingAimFilter.IsStreetSurface(hit.collider);
                if (aimingStreet)
                {
                    float aimMeters = zone.WorldToCurbMeters(hit.point);
                    spot = zone.CurbSolver.EvaluateSpot(aimMeters, waitingCar.Archetype.LengthMeters);
                    ghostPreview?.Show(zone, spot, waitingCar.Archetype.WidthMeters);
                    bool canExternalPark = externalParkController != null && spot.Fits;
                    string hint = canExternalPark && !preferExternalFirstPersonPark ? "E/R" : "E";
                    PublishPrompt(autoParkUnlocked ? "prompt_accept_valet" : "prompt_accept_valet_manual", hint);
                    if (_interactAction != null && _interactAction.WasPressedThisFrame())
                    {
                        AcceptValetOffer(waitingCar);
                    }
                    else if (canExternalPark && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                    {
                        StartExternalFirstPersonPark(waitingCar, spot);
                    }
                    else if (_rejectAction != null && _rejectAction.WasPressedThisFrame())
                    {
                        RejectValetOffer(waitingCar, spot);
                    }
                }
                else
                {
                    ghostPreview?.Hide();
                    ClearPrompt();
                }
                return;
            }

            Ray r = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (Physics.Raycast(r, out RaycastHit curbHit, aimMaxDistance, curbRaycastMask)
                && ParkingAimFilter.IsStreetSurface(curbHit.collider))
            {
                float aimMeters = zone.WorldToCurbMeters(curbHit.point);
                var query = zone.CurbSolver.EvaluateSpot(aimMeters, waitingCar.Archetype.LengthMeters);
                ghostPreview?.Show(zone, query, waitingCar.Archetype.WidthMeters);

                if (query.Fits)
                {
                    bool canExternalPark = externalParkController != null;
                    string hint = canExternalPark && !preferExternalFirstPersonPark ? "E/R" : "E";
                    PublishPrompt(autoParkUnlocked ? "prompt_autopark_car" : "prompt_call_car", hint);
                    if (_interactAction != null && _interactAction.WasPressedThisFrame())
                    {
                        if (DispatchNonValetCar(waitingCar, query))
                        {
                            if (externalParkController == null || !externalParkController.IsActive)
                            {
                                ghostPreview?.Hide();
                                ClearPrompt();
                            }
                        }
                    }
                    else if (canExternalPark && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                    {
                        StartExternalFirstPersonPark(waitingCar, query);
                    }
                }
                else
                {
                    ClearPrompt();
                }
            }
            else
            {
                ghostPreview?.Hide();
                ClearPrompt();
            }
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _onFootMap = inputActions.FindActionMap("OnFoot", false);
            _interactAction = _onFootMap?.FindAction("Interact", false);
            _rejectAction = _onFootMap?.FindAction("RejectOffer", false);
        }

        private void PublishPrompt(string key, string hint)
        {
            if (_showingPrompt && _lastPromptKey == key && _lastPromptHint == hint) return;
            _showingPrompt = true;
            _lastPromptKey = key;
            _lastPromptHint = hint;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", key, hint));
        }

        private void ClearPrompt()
        {
            if (!_showingPrompt) return;
            ResetPromptSilently();
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }

        private void ResetPromptSilently()
        {
            _showingPrompt = false;
            _lastPromptKey = null;
            _lastPromptHint = null;
        }
    }
}
