using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;

namespace Cuidacoches.UI
{
    /// <summary>
    /// Full-screen damage flash and dark vignette pulse, ported from ScreenEffects.gd.
    /// The source ColorRect becomes a full-stretch UI Image that is driven through its Graphic color.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public class ScreenEffects : MonoBehaviour
    {
        [Header("Overlay")]
        public Graphic overlayGraphic;

        [Header("Damage Flash")]
        public Color flashColor = new Color(0.986f, 0.278f, 0f, 0.55f);
        [Min(0f)] public float flashDuration = 0.1f;

        [Header("Vignette")]
        public Color vignetteColor = new Color(0f, 0f, 0f, 0.4f);
        [Min(0f)] public float vignetteFadeInDuration = 0.08f;
        [Min(0f)] public float vignetteDuration = 1f;

        [Header("Damage Hook")]
        public bool flashOnHealthDrop = true;
        [Min(0f)] public float minimumHealthDrop = 1f;

        private HealthDropTracker _healthDropTracker;
        private float _effectTime = -1f;
        private float _flashEndTime;
        private float _vignetteStartTime;
        private float _vignetteFadeInEndTime;
        private float _effectEndTime;
        private bool _subscribed;

        private void Reset()
        {
            overlayGraphic = GetComponent<Graphic>();
        }

        private void Awake()
        {
            if (overlayGraphic == null) overlayGraphic = GetComponent<Graphic>();
            _healthDropTracker = new HealthDropTracker(minimumHealthDrop);
            ClearOverlay();
        }

        private void OnEnable()
        {
            _healthDropTracker ??= new HealthDropTracker(minimumHealthDrop);
            _healthDropTracker.Reset();
            _effectTime = -1f;
            ClearOverlay();

            if (flashOnHealthDrop)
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

            _effectTime = -1f;
            ClearOverlay();
        }

        private void HandleSurvivalUpdated(SurvivalUpdatedEvent evt)
        {
            if (_healthDropTracker == null) return;
            if (_healthDropTracker.Observe(evt.Health))
            {
                FlashDamage();
            }
        }

        /// <summary>Starts the damage flash followed by the dark vignette pulse.</summary>
        public void FlashDamage()
        {
            if (overlayGraphic == null) overlayGraphic = GetComponent<Graphic>();
            if (overlayGraphic == null) return;

            _flashEndTime = flashDuration * 1.25f;
            _vignetteStartTime = flashDuration;
            _vignetteFadeInEndTime = _vignetteStartTime + vignetteFadeInDuration;
            _effectEndTime = _vignetteFadeInEndTime + vignetteDuration;
            _effectTime = 0f;

            overlayGraphic.color = Color.clear;
        }

        private void Update()
        {
            if (_effectTime < 0f || overlayGraphic == null) return;

            _effectTime += Time.deltaTime;

            Color color;
            if (_effectTime < _vignetteStartTime)
            {
                color = EvaluateFlash(_effectTime);
            }
            else if (_effectTime < _vignetteFadeInEndTime)
            {
                // The original tween takes over from the flash color currently on screen.
                Color flashAtVignetteStart = EvaluateFlash(_vignetteStartTime);
                float t = Mathf.InverseLerp(_vignetteStartTime, _vignetteFadeInEndTime, _effectTime);
                color = Color.Lerp(flashAtVignetteStart, vignetteColor, t);
            }
            else if (_effectTime < _effectEndTime)
            {
                float t = Mathf.InverseLerp(_vignetteFadeInEndTime, _effectEndTime, _effectTime);
                color = Color.Lerp(vignetteColor, Color.clear, t);
            }
            else
            {
                _effectTime = -1f;
                ClearOverlay();
                return;
            }

            overlayGraphic.color = color;
        }

        private Color EvaluateFlash(float time)
        {
            float flashInDuration = flashDuration * 0.25f;
            if (flashInDuration <= 0f || time <= flashInDuration) return flashColor;
            if (time >= _flashEndTime) return Color.clear;

            float t = Mathf.InverseLerp(flashInDuration, _flashEndTime, time);
            return Color.Lerp(flashColor, Color.clear, t);
        }

        private void ClearOverlay()
        {
            if (overlayGraphic != null) overlayGraphic.color = Color.clear;
        }
    }
}
