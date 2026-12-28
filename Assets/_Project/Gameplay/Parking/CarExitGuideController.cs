using System;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Lets the player stand on the sidewalk with free look and beckon a returning car out
    /// into traffic ("va, va, dale, dale") using LMB. Releasing LMB brakes; RMB/Esc cancels.
    /// Real vehicle collisions stop the car, void the tip, and publish a vandalism crime.
    /// </summary>
    public class CarExitGuideController : MonoBehaviour
    {
        [SerializeField] private FirstPersonController firstPersonController;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private ParkingDispatchController dispatchController;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private bool showOverlay = true;

        private WalletSystem _wallet;
        private CarAIController _activeCar;
        private bool _savedMovementLocked;
        private bool _savedLookWhileLocked;
        private bool _savedPauseSuppressed;
        private bool _stateCaptured;
        private int _startedFrame = -1;
        private bool _isBeckoning;
        private GUIStyle _hintStyle;
        private GUIStyle _titleStyle;
        private Texture2D _whiteTex;

        public bool IsGuiding => _activeCar != null;
        public CarAIController ActiveCar => _activeCar;

        private void Awake()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
            if (dispatchController == null) dispatchController = GetComponent<ParkingDispatchController>();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PrisonEnteredEvent>(HandlePrisonEntered);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PrisonEnteredEvent>(HandlePrisonEntered);
            if (IsGuiding)
            {
                CancelGuiding();
            }
        }

        private void OnDestroy()
        {
            if (_whiteTex != null)
            {
                if (Application.isPlaying) Destroy(_whiteTex);
                else DestroyImmediate(_whiteTex);
                _whiteTex = null;
            }
        }

        public void ConfigureRuntime(
            FirstPersonController fps,
            Camera cam,
            ParkingDispatchController dispatch,
            WalletSystem wallet = null)
        {
            if (fps != null) firstPersonController = fps;
            if (cam != null) playerCamera = cam;
            if (dispatch != null) dispatchController = dispatch;
            if (wallet != null) _wallet = wallet;
        }

        public void SetWallet(WalletSystem wallet) => _wallet = wallet;

        public bool BeginGuidingExit(CarAIController car)
        {
            if (IsGuiding || car == null || car.State != CarState.WaitingForExitGuide) return false;
            if (dispatchController != null && (dispatchController.IsValetDriving || dispatchController.IsManualGuideBusy))
            {
                return false;
            }
            var extPark = GetComponent<ExternalFirstPersonParkController>();
            if (extPark != null && extPark.IsActive) return false;

            if (!car.StartGuidedExit()) return false;

            _activeCar = car;
            _startedFrame = Time.frameCount;
            _isBeckoning = false;

            if (firstPersonController != null && !_stateCaptured)
            {
                _savedMovementLocked = firstPersonController.IsMovementLocked;
                _savedLookWhileLocked = firstPersonController.IsLookWhileLockedEnabled;
                _savedPauseSuppressed = firstPersonController.IsPauseSuppressed;
                _stateCaptured = true;
                firstPersonController.SetMovementLocked(true);
                firstPersonController.SetLookWhileMovementLocked(true);
                firstPersonController.SetPauseSuppressed(true);
            }

            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_guide_exit", "LMB"));
            return true;
        }

        public void CancelGuiding()
        {
            var car = _activeCar;
            _activeCar = null;
            _isBeckoning = false;
            if (car != null && car.State == CarState.GuidedExiting)
            {
                car.CancelGuidedExit();
            }
            RestorePlayerState();
        }

        private void FinishGuiding()
        {
            _activeCar = null;
            _isBeckoning = false;
            RestorePlayerState();
        }

        private void RestorePlayerState()
        {
            if (firstPersonController != null && _stateCaptured)
            {
                firstPersonController.SetMovementLocked(_savedMovementLocked);
                firstPersonController.SetLookWhileMovementLocked(_savedLookWhileLocked);
                firstPersonController.SetPauseSuppressed(_savedPauseSuppressed);
                _stateCaptured = false;
            }
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
        }

        private void HandlePrisonEntered(PrisonEnteredEvent evt)
        {
            if (IsGuiding) CancelGuiding();
        }

        private void Update()
        {
            if (!IsGuiding) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            bool cancelPressed = false;
            if (Time.frameCount > _startedFrame)
            {
                bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
                if (esc) firstPersonController?.SuppressPauseForCurrentFrame();
                cancelPressed = esc || (mouse != null && mouse.rightButton.wasPressedThisFrame);
            }
            bool beckonPressed = mouse != null && mouse.leftButton.isPressed;
            TickGuideInput(Time.deltaTime, beckonPressed, cancelPressed);
        }

        public void TickGuideInput(
            float deltaTime,
            bool beckonPressed,
            bool cancelPressed,
            Func<Vector3, Quaternion, Vector3, Quaternion, bool> isMoveBlockedOverride = null)
        {
            if (!IsGuiding) return;
            var car = _activeCar;
            if (car == null || car.State != CarState.GuidedExiting)
            {
                FinishGuiding();
                return;
            }

            if (cancelPressed)
            {
                CancelGuiding();
                return;
            }

            _isBeckoning = beckonPressed;
            Func<Vector3, Quaternion, Vector3, Quaternion, bool> checkBlocked = isMoveBlockedOverride ??
                ((prevPos, prevRot, nextPos, nextRot) =>
                    VehicleHitboxUtility.IsMoveBlockedByWorld(car, prevPos, prevRot, nextPos, nextRot, collisionMask, ignoredExtraRoot: transform));

            car.TickGuidedExit(deltaTime, beckonPressed, checkBlocked);

            if (car.ExitSession != null && car.ExitSession.Collided)
            {
                EventBus.Publish(new CrimeCommittedEvent(
                    CrimeType.Vandalism,
                    car.transform.position,
                    "Player",
                    14f,
                    CrimeMaskUtility.IsPlayerMasked()));
                FinishGuiding();
                return;
            }

            if (car.State != CarState.GuidedExiting)
            {
                FinishGuiding();
            }
        }

        private void OnGUI()
        {
            if (!IsGuiding || !showOverlay || !Application.isPlaying) return;
            EnsureGuiResources();

            float cx = Screen.width * 0.5f;
            float cardW = 460f;
            float cardX = cx - cardW * 0.5f;
            DrawRect(new Rect(cardX, Screen.height - 92f, cardW, 56f), new Color(0.08f, 0.09f, 0.11f, 0.82f));

            float progress = _activeCar != null && _activeCar.ExitSession != null ? _activeCar.ExitSession.Progress01 : 0f;
            Color accent = _isBeckoning ? new Color(0.2f, 0.92f, 0.38f, 1f) : new Color(1f, 0.78f, 0.2f, 1f);
            string status = _isBeckoning ? "¡Va, va, dale, dale!" : "Frenando — mirá el tránsito";

            GUI.color = accent;
            GUI.Label(new Rect(cardX + 12f, Screen.height - 88f, cardW - 24f, 20f), status, _titleStyle);
            GUI.color = Color.white;
            DrawRect(new Rect(cardX + 12f, Screen.height - 64f, cardW - 24f, 8f), new Color(0.22f, 0.24f, 0.28f, 0.95f));
            DrawRect(new Rect(cardX + 12f, Screen.height - 64f, (cardW - 24f) * Mathf.Clamp01(progress), 8f), accent);
            GUI.Label(new Rect(cardX + 12f, Screen.height - 54f, cardW - 24f, 16f), "[LMB] Dale, dale · Soltar: Frenar · [RMB/Esc] Cancelar", _hintStyle);
        }

        private void EnsureGuiResources()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
            }
            if (_hintStyle == null)
            {
                _hintStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 11,
                    alignment = TextAnchor.MiddleCenter
                };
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
