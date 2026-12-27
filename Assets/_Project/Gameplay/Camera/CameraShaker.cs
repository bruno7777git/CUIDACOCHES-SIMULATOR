using UnityEngine;
using Cuidacoches.Core.Events;

namespace Cuidacoches.Gameplay.CameraSystem
{
    /// <summary>
    /// Trauma-based camera shake ported from the Godot CameraShaker.gd script.
    /// Applies local position offsets and roll on the camera, then restores its transform.
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraShaker : MonoBehaviour
    {
        [Header("Target")]
        public Camera targetCamera;

        [Header("Shake")]
        [Min(0f)] public float maxOffset = 0.15f;
        [Min(0f)] public float maxRotationDegrees = 0.86f;
        [Min(0f)] public float decay = 4.5f;
        [Min(0f)] public float stopThreshold = 0.01f;

        [Header("Damage Hook")]
        public bool shakeOnHealthDrop = true;
        [Range(0f, 1f)] public float healthShakeIntensity = 0.8f;
        [Min(0f)] public float minimumHealthDrop = 1f;

        private HealthDropTracker _healthDropTracker;
        private Vector3 _appliedLocalOffset;
        private float _appliedRollDegrees;
        private float _trauma;
        private bool _subscribed;

        public float Trauma => _trauma;
        public Camera TargetCamera => targetCamera;

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<Camera>();
            _healthDropTracker = new HealthDropTracker(minimumHealthDrop);
        }

        private void OnEnable()
        {
            _trauma = 0f;
            _healthDropTracker ??= new HealthDropTracker(minimumHealthDrop);
            _healthDropTracker.Reset();

            if (shakeOnHealthDrop)
            {
                EventBus.Subscribe<SurvivalUpdatedEvent>(HandleSurvivalUpdated);
                _subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (_subscribed)
            {
                EventBus.Unsubscribe<SurvivalUpdatedEvent>(HandleSurvivalUpdated);
                _subscribed = false;
            }

            RestoreAppliedTransform();
            _trauma = 0f;
            _healthDropTracker?.Reset();
        }

        /// <summary>Adds trauma in the 0..1 range. Mirrors shake(intensity) from CameraShaker.gd.</summary>
        public void Shake(float intensity)
        {
            _trauma = Mathf.Clamp01(_trauma + intensity);
        }

        public void Configure(Camera camera, float maxOffsetValue, float maxRotationRadians, float decayPerSecond)
        {
            targetCamera = camera;
            maxOffset = Mathf.Max(0f, maxOffsetValue);
            maxRotationDegrees = Mathf.Max(0f, maxRotationRadians * Mathf.Rad2Deg);
            decay = Mathf.Max(0f, decayPerSecond);
        }

        private void HandleSurvivalUpdated(SurvivalUpdatedEvent evt)
        {
            if (_healthDropTracker == null) return;
            if (_healthDropTracker.Observe(evt.Health))
            {
                Shake(healthShakeIntensity);
            }
        }

        private void LateUpdate()
        {
            if (targetCamera == null) return;

            Transform cameraTransform = targetCamera.transform;

            // Remove the offset applied last frame so external movement/reparenting (for example
            // ValetDriveController) is preserved as the new base transform.
            Quaternion appliedRoll = Quaternion.Euler(0f, 0f, _appliedRollDegrees);
            Quaternion baseRotation = cameraTransform.localRotation * Quaternion.Inverse(appliedRoll);
            Vector3 basePosition = cameraTransform.localPosition - _appliedLocalOffset;

            if (_trauma <= 0f)
            {
                _appliedRollDegrees = 0f;
                _appliedLocalOffset = Vector3.zero;
                return;
            }

            float amount = _trauma * _trauma;
            float offsetX = maxOffset * amount * Random.Range(-1f, 1f);
            float offsetY = maxOffset * amount * Random.Range(-1f, 1f);
            float roll = maxRotationDegrees * amount * Random.Range(-1f, 1f);

            _appliedLocalOffset = new Vector3(offsetX, offsetY, 0f);
            _appliedRollDegrees = roll;

            cameraTransform.localPosition = basePosition + _appliedLocalOffset;
            cameraTransform.localRotation = baseRotation * Quaternion.Euler(0f, 0f, _appliedRollDegrees);

            _trauma = Mathf.Max(0f, _trauma - decay * Time.deltaTime);
            if (_trauma <= stopThreshold)
            {
                _trauma = 0f;
                RestoreAppliedTransform();
            }
        }

        private void RestoreAppliedTransform()
        {
            if (_appliedLocalOffset == Vector3.zero && Mathf.Approximately(_appliedRollDegrees, 0f)) return;

            Transform cameraTransform = targetCamera != null ? targetCamera.transform : transform;
            Quaternion appliedRoll = Quaternion.Euler(0f, 0f, _appliedRollDegrees);
            cameraTransform.localPosition -= _appliedLocalOffset;
            cameraTransform.localRotation *= Quaternion.Inverse(appliedRoll);
            _appliedLocalOffset = Vector3.zero;
            _appliedRollDegrees = 0f;
        }
    }
}
