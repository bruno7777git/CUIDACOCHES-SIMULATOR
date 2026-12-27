using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Player
{
    /// <summary>
    /// Camera shake sutil en golpes, nocauts y choques de vehículos.
    /// Opera solo sobre localPosition del CameraRoot para no interferir con el pitch/yaw del mouse.
    /// </summary>
    public class CameraShakeEffect : MonoBehaviour
    {
        private Vector3 _baseLocalPosition;
        private Vector3 _externalOffset;
        private bool _baseCaptured;
        private float _remainingDuration;
        private float _totalDuration;
        private float _intensity;
        private bool _subscribed;

        public bool IsShaking => _remainingDuration > 0f;
        public float CurrentIntensity => _intensity;

        private void Awake()
        {
            CaptureBase();
            Subscribe();
        }

        private void OnEnable() => Subscribe();
        private void OnDisable()
        {
            Unsubscribe();
            ResetOffset();
        }

        private void CaptureBase()
        {
            if (_baseCaptured) return;
            _baseCaptured = true;
            _baseLocalPosition = transform.localPosition;
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandlePlayerKo);
            EventBus.Subscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Subscribe<ValetCompletedEvent>(HandleValet);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<NpcDamagedEvent>(HandleNpcDamaged);
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandlePlayerKo);
            EventBus.Unsubscribe<ParkingCompletedEvent>(HandleParking);
            EventBus.Unsubscribe<ValetCompletedEvent>(HandleValet);
        }

        public void TriggerShake(float intensity, float duration)
        {
            CaptureBase();
            if (intensity <= 0f || duration <= 0f) return;
            _intensity = Mathf.Max(_intensity, Mathf.Clamp(intensity, 0.01f, 0.35f));
            _totalDuration = Mathf.Max(0.05f, duration);
            _remainingDuration = Mathf.Max(_remainingDuration, _totalDuration);
        }

        private void LateUpdate()
        {
            TickShake(Time.deltaTime);
        }

        public void SetExternalOffset(Vector3 offset)
        {
            CaptureBase();
            _externalOffset = offset;
            if (_remainingDuration <= 0f)
            {
                transform.localPosition = _baseLocalPosition + _externalOffset;
            }
        }

        public void TickShake(float deltaTime)
        {
            if (_remainingDuration <= 0f) return;
            CaptureBase();
            _remainingDuration -= Mathf.Max(0f, deltaTime);
            if (_remainingDuration <= 0f)
            {
                ResetOffset();
                return;
            }

            float falloff = _totalDuration > 0f ? Mathf.Clamp01(_remainingDuration / _totalDuration) : 0f;
            float amp = _intensity * falloff;
            float t = Time.unscaledTime * 48f;
            Vector3 offset = new Vector3(
                Mathf.Sin(t * 1.13f) * amp,
                Mathf.Cos(t * 1.47f) * amp * 0.75f,
                0f);
            transform.localPosition = _baseLocalPosition + _externalOffset + offset;
        }

        private void ResetOffset()
        {
            _remainingDuration = 0f;
            _intensity = 0f;
            if (_baseCaptured) transform.localPosition = _baseLocalPosition + _externalOffset;
        }

        private void HandleNpcDamaged(NpcDamagedEvent evt) => TriggerShake(0.055f, 0.14f);
        private void HandlePlayerKo(PlayerKnockedOutEvent evt) => TriggerShake(0.18f, 0.38f);
        private void HandleParking(ParkingCompletedEvent evt)
        {
            if (evt.Grade == ParkingGrade.Crashed) TriggerShake(0.14f, 0.30f);
        }
        private void HandleValet(ValetCompletedEvent evt)
        {
            if (evt.Grade == ParkingGrade.Crashed) TriggerShake(0.14f, 0.30f);
        }
    }
}
