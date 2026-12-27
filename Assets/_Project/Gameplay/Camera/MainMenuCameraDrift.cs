using UnityEngine;

namespace Cuidacoches.Gameplay.CameraSystem
{
    /// <summary>
    /// Gentle idle drift for menu cameras, ported from camera_MainMenu.gd.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuCameraDrift : MonoBehaviour
    {
        [Header("Movement")]
        [Min(0f)] public float moveAmount = 0.08f;
        [Min(0f)] public float moveSpeed = 0.4f;

        [Header("Rotation")]
        [Min(0f)] public float rotationAmount = 0.4f;
        [Min(0f)] public float rotationSpeed = 0.3f;

        [Header("Time")]
        public bool useUnscaledTime;

        private Vector3 _startPosition;
        private Vector3 _startEulerAngles;
        private float _time;
        private bool _hasOrigin;

        private void Awake()
        {
            CacheOrigin();
        }

        private void OnEnable()
        {
            if (!_hasOrigin) CacheOrigin();
        }

        private void OnDisable()
        {
            if (!_hasOrigin) return;
            transform.position = _startPosition;
            transform.rotation = Quaternion.Euler(_startEulerAngles);
        }

        private void LateUpdate()
        {
            if (!_hasOrigin) CacheOrigin();

            _time += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

            float offsetX = Mathf.Sin(_time * moveSpeed) * moveAmount;
            float offsetY = Mathf.Cos(_time * moveSpeed * 0.7f) * (moveAmount * 0.5f);
            transform.position = _startPosition + new Vector3(offsetX, offsetY, 0f);

            float pitch = _startEulerAngles.x + Mathf.Sin(_time * rotationSpeed) * rotationAmount;
            float yaw = _startEulerAngles.y + Mathf.Cos(_time * rotationSpeed * 0.8f) * rotationAmount;
            transform.rotation = Quaternion.Euler(pitch, yaw, _startEulerAngles.z);
        }

        public void Configure(float moveAmountValue, float moveSpeedValue, float rotationAmountValue, float rotationSpeedValue)
        {
            moveAmount = Mathf.Max(0f, moveAmountValue);
            moveSpeed = Mathf.Max(0f, moveSpeedValue);
            rotationAmount = Mathf.Max(0f, rotationAmountValue);
            rotationSpeed = Mathf.Max(0f, rotationSpeedValue);
        }

        private void CacheOrigin()
        {
            _startPosition = transform.position;
            _startEulerAngles = transform.eulerAngles;
            _time = 0f;
            _hasOrigin = true;
        }
    }
}
