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
            if (cameraRoot != null && cameraRoot.GetComponent<CameraShakeEffect>() == null)
            {
                cameraRoot.gameObject.AddComponent<CameraShakeEffect>();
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

            Vector2 moveInput = _moveAction != null ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            bool sprinting = _sprintAction != null && _sprintAction.IsPressed();
            float speed = (sprinting ? sprintSpeed : walkSpeed) * _speedMultiplier;

            Vector3 horizontal = (transform.right * moveInput.x + transform.forward * moveInput.y);
            if (horizontal.sqrMagnitude > 1f) horizontal.Normalize();

            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2f;
                if (!_jumpSuppressed && _jumpAction != null && _jumpAction.WasPressedThisFrame())
                {
                    _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                }
            }

            _verticalVelocity += gravity * Time.deltaTime;
            Vector3 velocity = horizontal * speed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);
        }
    }
}
