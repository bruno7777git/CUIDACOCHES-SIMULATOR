using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;

namespace Cuidacoches.UI
{
    public class WorldBarkBubble : MonoBehaviour
    {
        [SerializeField] private RectTransform bubbleRect;
        [SerializeField] private Text barkText;
        [SerializeField] private Camera worldCamera;

        private Vector3 _worldAnchor;
        private float _remainingSeconds;
        private LocaleService _locale;
        private CanvasGroup _canvasGroup;
        private bool _subscribed;

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void Start()
        {
            _locale = CoreServices.LocaleService;
            if (worldCamera == null) worldCamera = Camera.main;
            if (bubbleRect != null) bubbleRect.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void ConfigureForSetup(RectTransform rect, Text text, Camera cam)
        {
            bubbleRect = rect;
            barkText = text;
            worldCamera = cam;
            SubscribeEvents();
            if (bubbleRect != null) bubbleRect.gameObject.SetActive(false);
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<DriverBarkEvent>(HandleDriverBark);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<DriverBarkEvent>(HandleDriverBark);
        }

        private void HandleDriverBark(DriverBarkEvent evt)
        {
            if (bubbleRect == null || barkText == null) return;
            if (_locale == null) _locale = CoreServices.LocaleService;

            _worldAnchor = evt.WorldPosition;
            _remainingSeconds = evt.DurationSeconds;
            barkText.text = _locale != null ? _locale.GetString(evt.TableName, evt.EntryKey) : evt.EntryKey;
            if (_canvasGroup == null && !bubbleRect.TryGetComponent(out _canvasGroup))
            {
                _canvasGroup = bubbleRect.gameObject.AddComponent<CanvasGroup>();
            }
            _canvasGroup.alpha = 1f;
            bubbleRect.gameObject.SetActive(true);
            UpdateScreenPosition();
        }

        private void LateUpdate()
        {
            TickBark(Time.deltaTime);
        }

        public void TickBark(float deltaTime)
        {
            if (_remainingSeconds <= 0f || bubbleRect == null) return;

            _remainingSeconds -= deltaTime;
            if (_remainingSeconds <= 0f)
            {
                _remainingSeconds = 0f;
                bubbleRect.gameObject.SetActive(false);
                return;
            }
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = _remainingSeconds < 0.35f ? Mathf.Clamp01(_remainingSeconds / 0.35f) : 1f;
            }

            UpdateScreenPosition();
        }

        private void UpdateScreenPosition()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null || bubbleRect == null) return;

            Vector3 screenPos = worldCamera.WorldToScreenPoint(_worldAnchor);
            bool inFront = screenPos.z > 0f;
            bubbleRect.gameObject.SetActive(inFront);
            if (inFront)
            {
                float padX = Mathf.Min(72f, Screen.width * 0.1f);
                float padY = Mathf.Min(48f, Screen.height * 0.1f);
                screenPos.x = Mathf.Clamp(screenPos.x, padX, Mathf.Max(padX, Screen.width - padX));
                screenPos.y = Mathf.Clamp(screenPos.y, padY, Mathf.Max(padY, Screen.height - padY));
                bubbleRect.position = screenPos;
            }
        }
    }
}
