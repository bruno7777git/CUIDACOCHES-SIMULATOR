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

        private void OnEnable()
        {
            EventBus.Subscribe<DriverBarkEvent>(HandleDriverBark);
        }

        private void Start()
        {
            _locale = CoreServices.LocaleService;
            if (worldCamera == null) worldCamera = Camera.main;
            if (bubbleRect != null) bubbleRect.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DriverBarkEvent>(HandleDriverBark);
        }

        public void ConfigureForSetup(RectTransform rect, Text text, Camera cam)
        {
            bubbleRect = rect;
            barkText = text;
            worldCamera = cam;
            if (bubbleRect != null) bubbleRect.gameObject.SetActive(false);
        }

        private void HandleDriverBark(DriverBarkEvent evt)
        {
            if (bubbleRect == null || barkText == null) return;
            if (_locale == null) _locale = CoreServices.LocaleService;

            _worldAnchor = evt.WorldPosition;
            _remainingSeconds = evt.DurationSeconds;
            barkText.text = _locale != null ? _locale.GetString(evt.TableName, evt.EntryKey) : evt.EntryKey;
            bubbleRect.gameObject.SetActive(true);
            UpdateScreenPosition();
        }

        private void LateUpdate()
        {
            if (_remainingSeconds <= 0f || bubbleRect == null || !bubbleRect.gameObject.activeSelf) return;

            _remainingSeconds -= Time.deltaTime;
            if (_remainingSeconds <= 0f)
            {
                bubbleRect.gameObject.SetActive(false);
                return;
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
                bubbleRect.position = screenPos;
            }
        }
    }
}
