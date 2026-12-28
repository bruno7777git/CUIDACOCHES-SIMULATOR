using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Lets the player steer a car into a curb spot while remaining standing on the sidewalk
    /// in first-person perspective. The camera is never reparented or moved into the car.
    /// </summary>
    public class ExternalFirstPersonParkController : MonoBehaviour
    {
        private const float MaxConfirmCurbLateralMeters = 2.4f;

        [Header("References")]
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private ParkingDispatchController dispatchController;
        [SerializeField] private ParkingGhostPreview ghostPreview;

        [Header("Remote Driving")]
        [SerializeField] private float maxRadiusFromOrigin = 35f;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Alignment Feedback")]
        [SerializeField] private float lateralTolerance = ExternalParkSession.DefaultLateralToleranceMeters;
        [SerializeField] private float angleToleranceDeg = ExternalParkSession.DefaultAngleToleranceDegrees;
        [SerializeField] private float longitudinalTolerance = ExternalParkSession.DefaultLongitudinalToleranceMeters;
        [SerializeField] private bool showAlignmentOverlay = true;

        private WalletSystem _wallet;
        private CarAIController _activeCar;
        private StreetZone _activeZone;
        private CurbSpotQueryResult _targetSpot;
        private ExternalParkSession _session;
        private ExternalParkAlignmentResult _lastAlignment;

        private float _playerPitch;
        private bool _savedLookWhileLocked;
        private bool _savedPauseSuppressed;
        private bool _savedMovementLocked;
        private bool _restorePauseNextFrame;
        private bool _pendingPauseRestoreValue;

        private InteractionRaycaster _raycaster;
        private bool _savedRaycasterEnabled;
        private CarKeyingController _keyingController;
        private bool _savedKeyingEnabled;

        private GameObject _leftLightGo;
        private GameObject _rightLightGo;
        private Material _lightMaterial;

        private GUIStyle _badgeStyle;
        private GUIStyle _detailStyle;
        private GUIStyle _hintStyle;
        private Texture2D _whiteTex;

        public bool IsActive => _activeCar != null && _session != null;
        public CarAIController ActiveCar => _activeCar;
        public ExternalParkSession Session => _session;
        public CurbSpotQueryResult TargetSpot => _targetSpot;
        public ExternalParkAlignmentResult LastAlignment => _lastAlignment;
        public bool HasPendingPauseRestore => _restorePauseNextFrame;

        public event Action<ParkingEvaluationResult> OnParkCompleted;
        public event Action OnParkCancelled;

        public static bool IsTraversableSurface(Collider collider)
        {
            if (collider == null) return false;
            string name = collider.gameObject.name;
            if (string.IsNullOrEmpty(name)) return false;

            return ContainsIgnoreCase(name, "Road")
                || ContainsIgnoreCase(name, "Sidewalk")
                || ContainsIgnoreCase(name, "Av_")
                || ContainsIgnoreCase(name, "Ring_")
                || ContainsIgnoreCase(name, "Roundabout_")
                || ContainsIgnoreCase(name, "SW_")
                || ContainsIgnoreCase(name, "Curb_")
                || ContainsIgnoreCase(name, "ParkingLot")
                || ContainsIgnoreCase(name, "VIP_Bay");
        }

        private static bool ContainsIgnoreCase(string source, string value)
        {
            return source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            if (IsActive)
            {
                CancelPark(deferPauseRestore: false);
            }
            else if (_session != null)
            {
                RestorePlayerState(deferPauseRestore: false);
            }
            if (_restorePauseNextFrame)
            {
                FlushPendingPauseRestore();
            }
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            if (IsActive)
            {
                CancelPark(deferPauseRestore: false);
            }
            else if (_session != null)
            {
                RestorePlayerState(deferPauseRestore: false);
            }
            if (_restorePauseNextFrame)
            {
                FlushPendingPauseRestore();
            }
        }

        private void OnDestroy()
        {
            DestroyBrakeLights();
            if (_whiteTex != null)
            {
                if (Application.isPlaying) Destroy(_whiteTex);
                else DestroyImmediate(_whiteTex);
                _whiteTex = null;
            }
            if (_restorePauseNextFrame)
            {
                FlushPendingPauseRestore();
            }
        }

        public void ConfigureRuntime(
            FirstPersonController fps,
            Camera cam,
            ParkingDispatchController dispatch,
            ParkingGhostPreview preview,
            WalletSystem wallet = null)
        {
            if (fps != null) firstPersonController = fps;
            if (cam != null) playerCamera = cam;
            if (dispatch != null) dispatchController = dispatch;
            if (preview != null) ghostPreview = preview;
            if (wallet != null) _wallet = wallet;
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public bool StartExternalPark(CarAIController car, CurbSpotQueryResult spot, StreetZone zone = null)
        {
            if (IsActive || car == null || !spot.Fits) return false;
            StreetZone activeZone = zone != null ? zone : car.Zone;
            if (activeZone == null) return false;

            ResolveReferences();

            if (firstPersonController != null && firstPersonController.IsPaused) return false;
            if (dispatchController != null && (dispatchController.IsValetDriving || dispatchController.IsManualGuideBusy || dispatchController.IsExitGuideBusy))
            {
                return false;
            }

            if (!car.EnterExternalFirstPersonPark(spot))
            {
                return false;
            }

            _activeCar = car;
            _activeZone = activeZone;
            _targetSpot = spot;

            _session = new ExternalParkSession(
                car.transform.position,
                car.transform.eulerAngles.y,
                maxRadiusFromOrigin);

            // Preserve sidewalk first-person position & camera hierarchy untouched
            CapturePlayerLookPitch();
            if (firstPersonController != null)
            {
                _savedMovementLocked = firstPersonController.IsMovementLocked;
                _savedLookWhileLocked = firstPersonController.IsLookWhileLockedEnabled;
                _savedPauseSuppressed = _restorePauseNextFrame
                    ? _pendingPauseRestoreValue
                    : firstPersonController.IsPauseSuppressed;
                _restorePauseNextFrame = false;

                // Enable look-while-locked before locking movement so Cursor.lockState never flashes to None
                firstPersonController.SetPauseSuppressed(true);
                firstPersonController.SetLookWhileMovementLocked(true);
                firstPersonController.SetMovementLocked(true);
            }
            else if (Application.isPlaying)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            if (_raycaster != null)
            {
                _savedRaycasterEnabled = _raycaster.enabled;
                _raycaster.enabled = false;
            }

            if (_keyingController != null)
            {
                _savedKeyingEnabled = _keyingController.enabled;
                _keyingController.enabled = false;
            }

            CreateBrakeLights(car);
            UpdateBrakeLights(throttle: 0f, handbrake: false);
            UpdateAlignmentFeedback();

            float width = car.Archetype != null ? car.Archetype.WidthMeters : 1.8f;
            ghostPreview?.Show(activeZone, spot, width);

            // Clear any lingering interaction prompt so only the compact OnGUI overlay is shown
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            return true;
        }

        public void TickSimulation(float throttle, float steer, bool handbrake, float dt, Vector2 lookDelta)
        {
            if (_session == null) return;
            if (_activeCar == null || _activeCar.State != CarState.ValetActive)
            {
                RestorePlayerState(deferPauseRestore: false);
                return;
            }

            ApplySidewalkHeadLook(lookDelta);

            if (dt <= 0f) return;

            Vector3 prevPos = _session.Position;
            float prevYaw = _session.YawDegrees;
            Quaternion prevRot = Quaternion.Euler(0f, prevYaw, 0f);
            _session.Step(throttle, steer, handbrake, dt);

            if (_session.IsOutOfBounds)
            {
                _session.ClampToMaxRadius();
            }

            Vector3 nextPos = _session.Position;
            Quaternion nextRot = Quaternion.Euler(0f, _session.YawDegrees, 0f);
            Vector3 deltaMove = nextPos - prevPos;
            deltaMove.y = 0f;
            float yawDelta = Mathf.Abs(Mathf.DeltaAngle(prevYaw, _session.YawDegrees));

            bool blocked = false;
            if (deltaMove.sqrMagnitude > 0.00001f || yawDelta > 0.05f)
            {
                blocked = VehicleHitboxUtility.IsMoveBlockedByWorld(
                    _activeCar,
                    prevPos,
                    prevRot,
                    nextPos,
                    nextRot,
                    collisionMask,
                    ignoredExtraRoot: transform,
                    extraFrontPadding: 0.04f);

                if (blocked)
                {
                    _session.SetPose(prevPos, prevYaw);
                    bool registered = _session.RegisterCollision(Mathf.Abs(_session.Speed));
                    if (_session.IsMaxDamaged)
                    {
                        _activeCar.transform.position = prevPos;
                        _activeCar.transform.rotation = prevRot;
                        ConfirmPark();
                        return;
                    }
                    if (registered)
                    {
                        EventBus.Publish(new PlaySfxEvent(SfxCueId.Thump, _activeCar.transform.position, 0.7f));
                    }
                }
            }

            if (!blocked)
            {
                _activeCar.transform.position = _session.Position;
                _activeCar.transform.rotation = nextRot;
            }
            else
            {
                _activeCar.transform.position = prevPos;
                _activeCar.transform.rotation = prevRot;
            }

            UpdateBrakeLights(throttle, handbrake);
            UpdateAlignmentFeedback();
        }

        public void ConfirmPark()
        {
            if (!IsActive) return;

            var car = _activeCar;
            var zone = _activeZone;
            var spot = _targetSpot;
            var session = _session;

            RestorePlayerState(deferPauseRestore: false);

            bool hasVest = false;
            var survival = GetComponent<Cuidacoches.Gameplay.Survival.SurvivalRuntime>();
            if (survival != null && survival.Equipment != null && survival.Equipment.IsGearEquipped(GearSlot.Vest))
            {
                hasVest = true;
            }

            ParkingEvaluationResult rawEval = session.ComputeEvaluation(
                zone,
                spot,
                car.Archetype,
                car.Driver,
                hasVest,
                1f,
                UnityEngine.Random.value,
                lateralTolerance,
                angleToleranceDeg,
                longitudinalTolerance);

            ParkingEvaluationResult eval = new ParkingEvaluationResult(
                rawEval.Grade,
                rawEval.GapMeters,
                rawEval.IsIllegalZone,
                ProgressionRuntime.ApplyTipModifiers(rawEval.TipAmount),
                rawEval.XpAwarded,
                refusedPayment: false,
                rawEval.Insulted);

            CurbSpotQueryResult? parkedSpot = ComputeActualParkedSpot(car, zone, spot, eval);
            car.CompleteExternalFirstPersonPark(eval, parkedSpot);

            if (zone != null)
            {
                EventBus.Publish(new ParkingCompletedEvent(
                    zone.ZoneId,
                    eval.Grade,
                    0,
                    eval.XpAwarded,
                    eval.IsIllegalZone,
                    refusedPayment: false,
                    hasVest,
                    ProgressionRuntime.GlobalTipMultiplier,
                    Cuidacoches.Gameplay.World.CityEventSystem.GlobalTipMultiplier));
            }

            if (eval.Grade == ParkingGrade.Crashed)
            {
                EventBus.Publish(new CrimeCommittedEvent(
                    CrimeType.Vandalism,
                    car.transform.position,
                    "Player",
                    14f,
                    Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
            }

            OnParkCompleted?.Invoke(eval);
        }

        public void CancelPark()
        {
            CancelPark(deferPauseRestore: false);
        }

        public void CancelPark(bool deferPauseRestore)
        {
            if (!IsActive) return;

            var car = _activeCar;
            RestorePlayerState(deferPauseRestore);

            if (car != null)
            {
                car.CancelAndDepart();
            }

            OnParkCancelled?.Invoke();
        }

        private void Update()
        {
            if (_restorePauseNextFrame && _session == null)
            {
                FlushPendingPauseRestore();
            }

            if (_session == null) return;
            if (_activeCar == null || _activeCar.State != CarState.ValetActive)
            {
                RestorePlayerState(deferPauseRestore: false);
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                CancelPark(deferPauseRestore: true);
                return;
            }

            if (mouse != null && mouse.rightButton.wasPressedThisFrame)
            {
                CancelPark(deferPauseRestore: false);
                return;
            }

            if (kb != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                ConfirmPark();
                return;
            }

            float throttle = 0f;
            float steer = 0f;
            bool handbrake = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                handbrake = kb.spaceKey.isPressed;
            }

            Vector2 lookDelta = mouse != null ? mouse.delta.ReadValue() : Vector2.zero;
            TickSimulation(throttle, steer, handbrake, Time.deltaTime, lookDelta);
        }

        private void OnGUI()
        {
            if (!IsActive || !showAlignmentOverlay || !Application.isPlaying) return;

            EnsureGuiResources();

            float cx = Screen.width * 0.5f;
            bool aligned = _lastAlignment.IsAligned;
            float signedLon = _lastAlignment.SignedLongitudinalErrorMeters;
            string lonHint = Mathf.Abs(signedLon) <= 0.1f
                ? Loc("parking_centered", "Centrado")
                : (signedLon > 0f
                    ? Format(Loc("parking_behind", "Atrás {0:0.0}m"), Mathf.Abs(signedLon))
                    : Format(Loc("parking_ahead", "Adelante {0:0.0}m"), Mathf.Abs(signedLon)));

            string badgeText = aligned ? "OK!" : Loc("parking_adjust", "Ajustar");
            string metrics = Format(Loc("parking_metrics", "Desvío {0:0.00}m · Áng {1:0.0}° · {2}"), _lastAlignment.LateralErrorMeters, _lastAlignment.AngleErrorDeg, lonHint);

            Color prevColor = GUI.color;
            Color accent = aligned ? new Color(0.2f, 0.92f, 0.38f, 1f) : new Color(1f, 0.82f, 0.2f, 1f);

            // Top compact card
            float cardW = 340f;
            float cardX = cx - cardW * 0.5f;
            DrawRect(new Rect(cardX, 16f, cardW, 104f), new Color(0.08f, 0.09f, 0.11f, 0.82f));

            GUI.color = accent;
            GUI.Label(new Rect(cardX + 10f, 19f, 96f, 26f), badgeText, _badgeStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(cardX + 104f, 20f, cardW - 114f, 24f), metrics, _detailStyle);

            // Alignment progress bar
            float barX = cardX + 14f;
            float barW = cardW - 28f;
            float barY = 50f;
            DrawRect(new Rect(barX, barY, barW, 10f), new Color(0.22f, 0.24f, 0.28f, 0.95f));
            DrawRect(new Rect(barX, barY, barW * Mathf.Clamp01(_lastAlignment.AlignmentScore01), 10f), accent);

            // Horizontal steering wheel indicator
            float steerNorm = _session != null && _session.MaxSteerAngleDegrees > 0.01f
                ? Mathf.Clamp(_session.SteerAngle / _session.MaxSteerAngleDegrees, -1f, 1f)
                : 0f;
            float steerTrackY = 70f;
            DrawRect(new Rect(barX, steerTrackY + 3f, barW, 4f), new Color(0.45f, 0.48f, 0.54f, 0.85f));
            DrawRect(new Rect(cx - 1f, steerTrackY, 2f, 10f), new Color(0.85f, 0.88f, 0.92f, 0.7f));
            float markerX = cx + steerNorm * (barW * 0.5f - 8f) - 7f;
            DrawRect(new Rect(markerX, steerTrackY - 1f, 14f, 12f), new Color(0.35f, 0.78f, 1f, 0.95f));

            // Crash / damage meter ("Chocado")
            float damage01 = _session != null ? Mathf.Clamp01(_session.DamageRatio) : 0f;
            Color damageColor = damage01 >= 0.75f
                ? new Color(0.95f, 0.22f, 0.22f, 1f)
                : (damage01 >= 0.40f
                    ? new Color(1.0f, 0.55f, 0.15f, 1f)
                    : new Color(0.95f, 0.82f, 0.25f, 1f));
            float dmgLabelY = 84f;
            GUI.color = damage01 > 0.01f ? damageColor : new Color(0.75f, 0.78f, 0.82f, 0.9f);
            GUI.Label(new Rect(barX, dmgLabelY, 110f, 16f), $"Chocado {Mathf.RoundToInt(damage01 * 100f)}%", _hintStyle);
            float dmgBarX = barX + 114f;
            float dmgBarW = barW - 114f;
            DrawRect(new Rect(dmgBarX, dmgLabelY + 4f, dmgBarW, 10f), new Color(0.22f, 0.24f, 0.28f, 0.95f));
            if (damage01 > 0.001f)
            {
                DrawRect(new Rect(dmgBarX, dmgLabelY + 4f, dmgBarW * damage01, 10f), damageColor);
            }

            // Compact bottom controls bar
            GUI.color = Color.white;
            float hintW = 540f;
            DrawRect(new Rect(cx - hintW * 0.5f, Screen.height - 54f, hintW, 28f), new Color(0.08f, 0.09f, 0.11f, 0.78f));
            GUI.Label(
                new Rect(cx - hintW * 0.5f, Screen.height - 54f, hintW, 28f),
                Loc("parking_controls", "[WASD] Manejar · [Space] Freno · [E/Enter] Entregar · [Esc/RMB] Salir"),
                _hintStyle);

            GUI.color = prevColor;
        }

        private CurbSpotQueryResult? ComputeActualParkedSpot(
            CarAIController car,
            StreetZone zone,
            CurbSpotQueryResult targetSpot,
            ParkingEvaluationResult eval)
        {
            if (zone == null || eval.Grade == ParkingGrade.Crashed) return null;

            Vector3 localPos = zone.CurbOrigin.InverseTransformPoint(car.transform.position);
            float carHalfLen = car.Archetype != null ? car.Archetype.LengthMeters * 0.5f : 2.0f;
            bool nearCurb = Mathf.Abs(localPos.x) <= MaxConfirmCurbLateralMeters;
            bool withinLength = localPos.z >= -carHalfLen * 0.5f && localPos.z <= zone.CurbLengthMeters + carHalfLen * 0.5f;
            if (!nearCurb || !withinLength) return null;

            float curbMeters = zone.WorldToCurbMeters(car.transform.position);
            float startMeters = Mathf.Clamp(curbMeters - carHalfLen, 0f, zone.CurbLengthMeters);
            float endMeters = Mathf.Clamp(curbMeters + carHalfLen, 0f, zone.CurbLengthMeters);
            if (endMeters <= startMeters) return null;

            return new CurbSpotQueryResult(
                fits: true,
                isIllegalZone: targetSpot.IsIllegalZone,
                startMeters: startMeters,
                endMeters: endMeters,
                rearLimitMeters: startMeters,
                zoneType: targetSpot.ZoneType,
                clearanceMeters: 0f);
        }

        private void ApplySidewalkHeadLook(Vector2 lookDelta)
        {
            if (Application.isPlaying && firstPersonController != null && firstPersonController.IsLookWhileLockedEnabled)
            {
                return;
            }
            if (lookDelta.sqrMagnitude <= 0.000001f) return;

            transform.Rotate(Vector3.up * (lookDelta.x * lookSensitivity));
            _playerPitch = Mathf.Clamp(_playerPitch - lookDelta.y * lookSensitivity, minPitch, maxPitch);

            Transform pitchTarget = GetPitchTransform();
            if (pitchTarget != null)
            {
                pitchTarget.localRotation = Quaternion.Euler(_playerPitch, 0f, 0f);
            }
        }

        private void CapturePlayerLookPitch()
        {
            Transform pitchTarget = GetPitchTransform();
            if (pitchTarget == null)
            {
                _playerPitch = 0f;
                return;
            }
            float rawPitch = pitchTarget.localEulerAngles.x;
            _playerPitch = rawPitch > 180f ? rawPitch - 360f : rawPitch;
        }

        private Transform GetPitchTransform()
        {
            if (firstPersonController != null && firstPersonController.CameraRoot != null)
            {
                return firstPersonController.CameraRoot;
            }
            if (playerCamera != null && playerCamera.transform != transform)
            {
                return playerCamera.transform;
            }
            return null;
        }

        private void UpdateAlignmentFeedback()
        {
            if (_session == null || _activeZone == null) return;
            float centerMeters = (_targetSpot.StartMeters + _targetSpot.EndMeters) * 0.5f;
            Vector3 targetCenter = _activeZone.CurbMetersToWorld(centerMeters, 0f);
            float targetYaw = _activeZone.CurbOrigin.eulerAngles.y;

            _lastAlignment = _session.EvaluateAlignment(
                targetCenter,
                targetYaw,
                lateralTolerance,
                angleToleranceDeg,
                longitudinalTolerance);
        }

        private void CreateBrakeLights(CarAIController car)
        {
            DestroyBrakeLights();
            if (car == null) return;

            float halfWidth = car.Archetype != null ? car.Archetype.WidthMeters * 0.5f : 0.9f;
            float halfLength = car.Archetype != null ? car.Archetype.LengthMeters * 0.5f : 2.1f;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                _lightMaterial = new Material(shader);
                if (_lightMaterial.HasProperty("_EmissionColor"))
                {
                    _lightMaterial.EnableKeyword("_EMISSION");
                }
            }

            _leftLightGo = CreateLightCube("ExtPark_TailLight_L", car.transform, new Vector3(-halfWidth * 0.65f, 0.72f, -halfLength + 0.05f));
            _rightLightGo = CreateLightCube("ExtPark_TailLight_R", car.transform, new Vector3(halfWidth * 0.65f, 0.72f, -halfLength + 0.05f));
        }

        private GameObject CreateLightCube(string objName, Transform parent, Vector3 localPos)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = objName;
            var col = cube.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = localPos;
            cube.transform.localScale = new Vector3(0.28f, 0.14f, 0.08f);
            var renderer = cube.GetComponent<Renderer>();
            if (renderer != null && _lightMaterial != null)
            {
                renderer.sharedMaterial = _lightMaterial;
            }
            return cube;
        }

        private void UpdateBrakeLights(float throttle, bool handbrake)
        {
            if (_lightMaterial == null || _session == null) return;

            bool braking = handbrake
                           || (_session.Speed > 0.08f && throttle < -0.05f)
                           || (_session.Speed < -0.08f && throttle > 0.05f);
            bool reversing = !braking && (_session.Speed < -0.05f || throttle < -0.05f);

            Color color;
            Color emission;
            if (braking)
            {
                color = new Color(1f, 0.1f, 0.06f, 1f);
                emission = color * 3.2f;
            }
            else if (reversing)
            {
                color = new Color(1f, 1f, 0.94f, 1f);
                emission = color * 2.4f;
            }
            else
            {
                color = new Color(0.3f, 0.05f, 0.04f, 1f);
                emission = color * 0.25f;
            }

            if (_lightMaterial.HasProperty("_BaseColor")) _lightMaterial.SetColor("_BaseColor", color);
            if (_lightMaterial.HasProperty("_Color")) _lightMaterial.SetColor("_Color", color);
            if (_lightMaterial.HasProperty("_EmissionColor")) _lightMaterial.SetColor("_EmissionColor", emission);
        }

        private void DestroyBrakeLights()
        {
            if (_leftLightGo != null)
            {
                if (Application.isPlaying) Destroy(_leftLightGo);
                else DestroyImmediate(_leftLightGo);
                _leftLightGo = null;
            }
            if (_rightLightGo != null)
            {
                if (Application.isPlaying) Destroy(_rightLightGo);
                else DestroyImmediate(_rightLightGo);
                _rightLightGo = null;
            }
            if (_lightMaterial != null)
            {
                if (Application.isPlaying) Destroy(_lightMaterial);
                else DestroyImmediate(_lightMaterial);
                _lightMaterial = null;
            }
        }

        private void FlushPendingPauseRestore()
        {
            _restorePauseNextFrame = false;
            if (firstPersonController != null)
            {
                firstPersonController.SetPauseSuppressed(_pendingPauseRestoreValue);
            }
        }

        private void RestorePlayerState(bool deferPauseRestore)
        {
            DestroyBrakeLights();

            _activeCar = null;
            _activeZone = null;
            _session = null;
            _lastAlignment = default;

            ghostPreview?.Hide();

            if (_raycaster != null)
            {
                _raycaster.enabled = _savedRaycasterEnabled;
            }

            if (_keyingController != null)
            {
                _keyingController.enabled = _savedKeyingEnabled;
            }

            if (firstPersonController != null)
            {
                // Restore movement lock before look-while-locked so Cursor.lockState does not flash to None
                firstPersonController.SetMovementLocked(_savedMovementLocked);
                firstPersonController.SetLookWhileMovementLocked(_savedLookWhileLocked);
                if (deferPauseRestore)
                {
                    firstPersonController.SetPauseSuppressed(true);
                    _restorePauseNextFrame = true;
                    _pendingPauseRestoreValue = _savedPauseSuppressed;
                }
                else
                {
                    _restorePauseNextFrame = false;
                    firstPersonController.SetPauseSuppressed(_savedPauseSuppressed);
                }
            }
            else if (Application.isPlaying)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void ResolveReferences()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
                if (playerCamera == null) playerCamera = Camera.main;
            }
            if (dispatchController == null) dispatchController = GetComponent<ParkingDispatchController>();
            if (_raycaster == null) _raycaster = GetComponent<InteractionRaycaster>();
            if (_keyingController == null) _keyingController = GetComponent<CarKeyingController>();
        }

        private void EnsureGuiResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_badgeStyle == null)
            {
                _badgeStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleLeft,
                    fontSize = 16,
                    fontStyle = FontStyle.Bold
                };
            }
            if (_detailStyle == null)
            {
                _detailStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleRight,
                    fontSize = 12
                };
            }
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 12
                };
            }
        }

        private static string Loc(string key, string fallback)
        {
            var locale = CoreServices.LocaleService;
            if (locale == null) return fallback;
            string value = locale.GetString("UI_Strings", key);
            return string.IsNullOrEmpty(value) || value.StartsWith("[") ? fallback : value;
        }

        private static string Format(string pattern, params object[] args)
        {
            try
            {
                return string.Format(pattern, args);
            }
            catch
            {
                return pattern;
            }
        }

        private void DrawRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = prev;
        }
    }
}
