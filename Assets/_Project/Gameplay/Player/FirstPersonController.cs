using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;

namespace Cuidacoches.Gameplay.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraRoot;
        [SerializeField] private InputActionAsset inputActions;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.6f;
        [SerializeField] private float sprintSpeed = 7.2f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -19.62f;
        [SerializeField] private float groundAcceleration = 16f;
        [SerializeField] private float groundDeceleration = 18f;

        [Header("Camera Feel")]
        [SerializeField] private float walkBobAmplitude = 0.028f;
        [SerializeField] private float sprintBobAmplitude = 0.048f;
        [SerializeField] private float walkBobFrequency = 9.2f;
        [SerializeField] private float sprintBobFrequency = 13.0f;
        [SerializeField] private float sprintFovBoost = 4.5f;

        [Header("Look")]
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 80f;

        private CharacterController _controller;
        private InputActionMap _onFootMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _jumpAction;
        private InputAction _pauseAction;

        private float _pitch;
        private float _verticalVelocity;
        private Vector3 _smoothedHorizontalVelocity;
        private float _bobPhase;
        private float _lastStepSin;
        private CameraShakeEffect _cameraShake;
        private Camera _playerCamera;
        private Cuidacoches.Gameplay.Audio.AudioManager _audioManager;
        private bool _audioSearched;
        private float _baseFov = 66f;
        private bool _fovCaptured;
        private bool _movementLocked;
        private bool _isPaused;
        private bool _lookWhileMovementLocked;
        private bool _jumpSuppressed;
        private bool _pauseSuppressed;
        private int _pauseSuppressedUntilFrame = -1;
        private float _speedMultiplier = 1f;

        public Transform CameraRoot => cameraRoot;
        public bool IsMovementLocked => _movementLocked || _isPaused;
        public bool IsPaused => _isPaused;
        public bool IsLookWhileLockedEnabled => _lookWhileMovementLocked;
        public bool IsJumpSuppressed => _jumpSuppressed;
        public bool IsPauseSuppressed => _pauseSuppressed;
        public bool IsPauseSuppressedForFrame(int frame) => _pauseSuppressed || frame <= _pauseSuppressedUntilFrame;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            BindInput();
            if (cameraRoot != null)
            {
                _cameraShake = cameraRoot.GetComponent<CameraShakeEffect>() ?? cameraRoot.gameObject.AddComponent<CameraShakeEffect>();
                _playerCamera = cameraRoot.GetComponentInChildren<Camera>();
                if (_playerCamera != null)
                {
                    _baseFov = _playerCamera.fieldOfView;
                    _fovCaptured = true;
                }
            }
        }

        private void OnEnable()
        {
            _onFootMap?.Enable();
            if (!IsMovementLocked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void OnDisable()
        {
            _onFootMap?.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ConfigureForSetup(Transform camRoot, InputActionAsset actions)
        {
            cameraRoot = camRoot;
            inputActions = actions;
            BindInput();
        }

        public void SetMovementLocked(bool locked)
        {
            _movementLocked = locked;
            if (!locked) _isPaused = false;
            ApplyCursorState();
        }

        private void ApplyCursorState()
        {
            if (IsMovementLocked && !_lookWhileMovementLocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void SetLookWhileMovementLocked(bool enabled)
        {
            _lookWhileMovementLocked = enabled;
            if (enabled)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void SetJumpSuppressed(bool suppressed)
        {
            _jumpSuppressed = suppressed;
        }

        public void SetPauseSuppressed(bool suppressed)
        {
            _pauseSuppressed = suppressed;
        }

        public void SuppressPauseForCurrentFrame()
        {
            _pauseSuppressedUntilFrame = Time.frameCount;
        }

        public void ResumeFromPause()
        {
            if (!_isPaused) return;
            _isPaused = false;
            ApplyCursorState();
            EventBus.Publish(new PauseToggledEvent(false));
        }

        public void SetSpeedMultiplier(float multiplier)
        {
            _speedMultiplier = Mathf.Clamp(multiplier, 0.35f, 2.0f);
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            _onFootMap = inputActions.FindActionMap("OnFoot", false) ?? inputActions.FindActionMap("Player", false);
            if (_onFootMap == null) return;

            _moveAction = _onFootMap.FindAction("Move", false);
            _lookAction = _onFootMap.FindAction("Look", false);
            _sprintAction = _onFootMap.FindAction("Sprint", false);
            _jumpAction = _onFootMap.FindAction("Jump", false);
            _pauseAction = _onFootMap.FindAction("Pause", false);
        }

        private void Update()
        {
            if (!IsPauseSuppressedForFrame(Time.frameCount) && _pauseAction != null && _pauseAction.WasPressedThisFrame())
            {
                if (!_movementLocked || _isPaused)
                {
                    _isPaused = !_isPaused;
                    ApplyCursorState();
                    EventBus.Publish(new PauseToggledEvent(_isPaused));
                }
            }

            if (IsMovementLocked)
            {
                _smoothedHorizontalVelocity = Vector3.zero;
                UpdateCameraFeel(0f, false, Time.deltaTime);
                if (_lookWhileMovementLocked && !_isPaused) HandleLook();
                return;
            }

            HandleLook();
            HandleMove();
        }

        private void HandleLook()
        {
            if (_lookAction == null) return;
            Vector2 look = _lookAction.ReadValue<Vector2>() * lookSensitivity;
            transform.Rotate(Vector3.up * look.x);
            _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            if (cameraRoot != null)
            {
                cameraRoot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void HandleMove()
        {
            if (_controller == null) return;

            float dt = Time.deltaTime;
            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            bool sprinting = _sprintAction != null && _sprintAction.IsPressed();
            float speed = (sprinting ? sprintSpeed : walkSpeed) * _speedMultiplier;

            Vector3 horizontal = (transform.right * moveInput.x + transform.forward * moveInput.y);
            if (horizontal.sqrMagnitude > 1f) horizontal.Normalize();

            Vector3 targetHorizontal = horizontal * speed;
            float accel = targetHorizontal.sqrMagnitude > 0.01f ? groundAcceleration : groundDeceleration;
            _smoothedHorizontalVelocity = Vector3.MoveTowards(_smoothedHorizontalVelocity, targetHorizontal, accel * speed * dt);

            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
                if (!_jumpSuppressed && _jumpAction != null && _jumpAction.WasPressedThisFrame())
                {
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }

            _verticalVelocity += gravity * dt;
            Vector3 velocity = _smoothedHorizontalVelocity + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * dt);

            float planarSpeed = _controller.isGrounded ? _smoothedHorizontalVelocity.magnitude : 0f;
            UpdateCameraFeel(planarSpeed, sprinting && planarSpeed > walkSpeed * 0.9f, dt);
        }

        private void UpdateCameraFeel(float planarSpeed, bool isSprinting, float dt)
        {
            if (dt <= 0f) return;

            // Headbob sutil sincronizado con pasos
            if (_cameraShake == null && cameraRoot != null)
            {
                _cameraShake = cameraRoot.GetComponent<CameraShakeEffect>();
            }
            if (_cameraShake != null)
            {
                if (planarSpeed > 0.35f)
                {
                    float freq = isSprinting ? sprintBobFrequency : walkBobFrequency;
                    float amp = isSprinting ? sprintBobAmplitude : walkBobAmplitude;
                    _bobPhase += dt * freq;
                    float sinY = Mathf.Sin(_bobPhase);
                    float cosX = Mathf.Cos(_bobPhase * 0.5f);

                    // Disparar paso suave en el valle de cada zancada
                    if (_lastStepSin >= -0.85f && sinY < -0.85f)
                    {
                        if (!_audioSearched)
                        {
                            _audioSearched = true;
                            _audioManager = FindAnyObjectByType<Cuidacoches.Gameplay.Audio.AudioManager>();
                        }
                        if (_audioManager != null) _audioManager.PlayFootstep(isSprinting);
                    }
                    _lastStepSin = sinY;

                    Vector3 bobOffset = new Vector3(cosX * amp * 0.45f, sinY * amp, 0f);
                    _cameraShake.SetExternalOffset(bobOffset);
                }
                else
                {
                    _lastStepSin = 0f;
                    _cameraShake.SetExternalOffset(Vector3.zero);
                }
            }

            // FOV dinámico sutil al correr
            if (_playerCamera == null && cameraRoot != null)
            {
                _playerCamera = cameraRoot.GetComponentInChildren<Camera>();
                if (_playerCamera != null && !_fovCaptured)
                {
                    _baseFov = _playerCamera.fieldOfView;
                    _fovCaptured = true;
                }
            }
            if (_playerCamera != null && _fovCaptured)
            {
                float targetFov = isSprinting ? _baseFov + sprintFovBoost : _baseFov;
                _playerCamera.fieldOfView = Mathf.Lerp(_playerCamera.fieldOfView, targetFov, Mathf.Clamp01(dt * 8f));
            }
        }
    }
}
