using System;
using UnityEngine;
using UnityEngine.InputSystem;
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
        private InteractionRaycaster _raycaster;
        private bool _savedRaycasterEnabled;
        private bool _showingPrompt;
        private GUIStyle _badgeStyle;
        private GUIStyle _hintStyle;

        public bool IsActive => _activeCar != null && _session != null;
        public CarAIController ActiveCar => _activeCar;
        public ExternalParkSession Session => _session;
        public CurbSpotQueryResult TargetSpot => _targetSpot;
        public ExternalParkAlignmentResult LastAlignment => _lastAlignment;

        public event Action<ParkingEvaluationResult> OnParkCompleted;
        public event Action OnParkCancelled;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnDisable()
        {
            if (IsActive)
            {
                CancelPark();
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
                _savedPauseSuppressed = firstPersonController.IsPauseSuppressed;
                firstPersonController.SetPauseSuppressed(true);
                firstPersonController.SetLookWhileMovementLocked(false);
                firstPersonController.SetMovementLocked(true);
            }

            if (_raycaster != null)
            {
                _savedRaycasterEnabled = _raycaster.enabled;
                _raycaster.enabled = false;
            }

            if (Application.isPlaying)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            car.EnterExternalFirstPersonPark();
            UpdateAlignmentFeedback();

            float width = car.Archetype != null ? car.Archetype.WidthMeters : 1.8f;
            ghostPreview?.Show(activeZone, spot, width);

            PublishPrompt("prompt_external_park_controls", "WASD · Space · E/Enter · Esc/RMB");
            return true;
        }

        public void TickSimulation(float throttle, float steer, bool handbrake, float dt, Vector2 lookDelta)
        {
            if (!IsActive) return;

            ApplySidewalkHeadLook(lookDelta);

            if (dt <= 0f) return;

            Vector3 prevPos = _session.Position;
            _session.Step(throttle, steer, handbrake, dt);

            if (_session.IsOutOfBounds)
            {
                _session.ClampToMaxRadius();
            }

            Vector3 deltaMove = _session.Position - prevPos;
            deltaMove.y = 0f;
            bool blocked = false;
            if (deltaMove.sqrMagnitude > 0.00001f)
            {
                float moveDist = deltaMove.magnitude;
                Vector3 moveDir = deltaMove / moveDist;
                Vector3 probeOrigin = prevPos + Vector3.up * 0.9f;
                float probeRadius = 0.55f;
                float probeDistance = moveDist + 0.85f;

                RaycastHit[] hits = Physics.SphereCastAll(
                    probeOrigin,
                    probeRadius,
                    moveDir,
                    probeDistance,
                    collisionMask,
                    QueryTriggerInteraction.Ignore);

                for (int i = 0; i < hits.Length; i++)
                {
                    Collider col = hits[i].collider;
                    if (col == null) continue;
                    bool isSelf = col.gameObject == _activeCar.gameObject || col.transform.IsChildOf(_activeCar.transform);
                    bool isStreet = ParkingAimFilter.IsStreetSurface(col);
                    bool isPlayer = col.gameObject == gameObject || col.transform.IsChildOf(transform);
                    if (!isSelf && !isStreet && !isPlayer)
                    {
                        blocked = true;
                        _session.SetPosition(prevPos);
                        _session.RegisterCollision(Mathf.Abs(_session.Speed));
                        break;
                    }
                }
            }

            if (!blocked)
            {
                _activeCar.transform.position = _session.Position;
            }
            _activeCar.transform.rotation = Quaternion.Euler(0f, _session.YawDegrees, 0f);

            UpdateAlignmentFeedback();
        }

        public void ConfirmPark()
        {
            if (!IsActive) return;

            var car = _activeCar;
            var zone = _activeZone;
            var spot = _targetSpot;
            var session = _session;

            RestorePlayerState();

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
                UnityEngine.Random.value,
                UnityEngine.Random.value);

            ParkingEvaluationResult eval = new ParkingEvaluationResult(
                rawEval.Grade,
                rawEval.GapMeters,
                rawEval.IsIllegalZone,
                ProgressionRuntime.ApplyTipModifiers(rawEval.TipAmount),
                rawEval.XpAwarded,
                rawEval.RefusedPayment,
                rawEval.Insulted);

            car.CompleteExternalFirstPersonPark(eval, spot);

            if (eval.TipAmount > 0 && _wallet != null)
            {
                _wallet.AddMoney(eval.TipAmount, TransactionSource.ParkingTip);
            }

            if (zone != null)
            {
                EventBus.Publish(new ParkingCompletedEvent(
                    zone.ZoneId,
                    eval.Grade,
                    eval.TipAmount,
                    eval.XpAwarded,
                    eval.IsIllegalZone));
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
            if (!IsActive) return;

            var car = _activeCar;
            RestorePlayerState();

            if (car != null)
            {
                car.CancelAndDepart();
            }

            OnParkCancelled?.Invoke();
        }

        private void Update()
        {
            if (!IsActive) return;
            if (_activeCar == null)
            {
                RestorePlayerState();
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if ((kb != null && kb.escapeKey.wasPressedThisFrame) ||
                (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                CancelPark();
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

            if (_badgeStyle == null)
            {
                _badgeStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 18,
                    fontStyle = FontStyle.Bold
                };
            }
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.box)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 13
                };
            }

            float cx = Screen.width * 0.5f;
            bool aligned = _lastAlignment.IsAligned;
            string status = aligned
                ? $"OK!  ({_lastAlignment.LateralErrorMeters:0.00}m | {_lastAlignment.AngleErrorDeg:0.0}°)"
                : $"Ajusta el auto  ({_lastAlignment.LateralErrorMeters:0.00}m | {_lastAlignment.AngleErrorDeg:0.0}°)";

            Color prevColor = GUI.color;
            GUI.color = aligned ? new Color(0.2f, 0.95f, 0.35f, 0.95f) : new Color(1f, 0.85f, 0.2f, 0.95f);
            GUI.Box(new Rect(cx - 170f, 18f, 340f, 36f), status, _badgeStyle);
            GUI.color = prevColor;

            GUI.Box(
                new Rect(cx - 260f, Screen.height - 86f, 520f, 30f),
                "[WASD] Manejar  [Mouse] Mirar  [Space] Freno  [E/Enter] Entregar  [Esc/RMB] Cancelar",
                _hintStyle);
        }

        private void ApplySidewalkHeadLook(Vector2 lookDelta)
        {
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

        private void RestorePlayerState()
        {
            _activeCar = null;
            _activeZone = null;
            _session = null;
            _lastAlignment = default;

            ghostPreview?.Hide();
            ClearPrompt();

            if (_raycaster != null)
            {
                _raycaster.enabled = _savedRaycasterEnabled;
            }

            if (firstPersonController != null)
            {
                firstPersonController.SetPauseSuppressed(_savedPauseSuppressed);
                firstPersonController.SetLookWhileMovementLocked(_savedLookWhileLocked);
                firstPersonController.SetMovementLocked(_savedMovementLocked);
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
        }

        private void PublishPrompt(string key, string hint)
        {
            _showingPrompt = true;
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", key, hint));
        }

        private void ClearPrompt()
        {
            if (!_showingPrompt) return;
            _showingPrompt = false;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }
    }
}
