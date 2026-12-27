using UnityEngine;

namespace Cuidacoches.Gameplay.Parking
{
    public class ParkingGhostPreview : MonoBehaviour
    {
        [SerializeField] private Renderer previewRenderer;
        [SerializeField] private Color legalComfortColor = new Color(0.15f, 0.85f, 0.35f, 0.45f);
        [SerializeField] private Color tightFitColor = new Color(0.95f, 0.80f, 0.15f, 0.45f);
        [SerializeField] private Color illegalOrBlockedColor = new Color(0.95f, 0.20f, 0.20f, 0.45f);

        private MaterialPropertyBlock _propBlock;
        private Color _activeBaseColor;
        private bool _hasActiveColor;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _propBlock = new MaterialPropertyBlock();
            Hide();
        }

        private void Update()
        {
            if (!_hasActiveColor || previewRenderer == null || !Application.isPlaying) return;
            float pulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 5.2f);
            Color c = _activeBaseColor;
            c.a = Mathf.Clamp01(_activeBaseColor.a * pulse);
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
            previewRenderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, c);
            _propBlock.SetColor(ColorId, c);
            previewRenderer.SetPropertyBlock(_propBlock);
        }

        public void SetRenderer(Renderer targetRenderer)
        {
            previewRenderer = targetRenderer;
            if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
        }

        public void Show(StreetZone zone, CurbSpotQueryResult query, float vehicleWidthMeters)
        {
            if (zone == null)
            {
                Hide();
                return;
            }

            gameObject.SetActive(true);
            float centerMeters = (query.StartMeters + query.EndMeters) * 0.5f;
            float lengthMeters = Mathf.Max(0.5f, query.EndMeters - query.StartMeters);

            transform.position = zone.CurbMetersToWorld(centerMeters, 0f) + Vector3.up * 0.04f;
            transform.rotation = zone.CurbOrigin.rotation;
            transform.localScale = new Vector3(vehicleWidthMeters, 0.04f, lengthMeters);

            Color chosenColor;
            if (!query.Fits || query.IsIllegalZone)
            {
                chosenColor = illegalOrBlockedColor;
            }
            else if (query.ClearanceMeters < 0.5f)
            {
                chosenColor = tightFitColor;
            }
            else
            {
                chosenColor = legalComfortColor;
            }

            _activeBaseColor = chosenColor;
            _hasActiveColor = true;
            if (previewRenderer != null)
            {
                if (_propBlock == null) _propBlock = new MaterialPropertyBlock();
                previewRenderer.GetPropertyBlock(_propBlock);
                _propBlock.SetColor(BaseColorId, chosenColor);
                _propBlock.SetColor(ColorId, chosenColor);
                previewRenderer.SetPropertyBlock(_propBlock);
            }
        }

        public void Hide()
        {
            _hasActiveColor = false;
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }
    }
}
