using UnityEngine;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    public enum CarHighlightMode
    {
        None,
        Hovered,
        Selected
    }

    /// <summary>
    /// Draws a lightweight unlit yellow wireframe bounding box around a waiting car
    /// without cloning vehicle meshes, altering car materials, or adding colliders.
    /// </summary>
    public class CarSelectionHighlight : MonoBehaviour
    {
        private static readonly Color HoverColor = new Color(1.0f, 0.90f, 0.18f, 1f);
        private static readonly Color SelectedColor = new Color(1.0f, 0.72f, 0.05f, 1f);

        private CarAIController _car;
        private GameObject _frameRoot;
        private Material _material;
        private Renderer[] _edgeRenderers;
        private CarHighlightMode _mode = CarHighlightMode.None;

        public CarHighlightMode CurrentMode => _mode;

        private void Awake()
        {
            if (_car == null) _car = GetComponent<CarAIController>();
        }

        public void SetMode(CarHighlightMode mode)
        {
            if (_car == null) _car = GetComponent<CarAIController>();
            _mode = mode;

            if (mode == CarHighlightMode.None)
            {
                if (_frameRoot != null) _frameRoot.SetActive(false);
                return;
            }

            EnsureFrame();
            if (_frameRoot != null)
            {
                _frameRoot.SetActive(true);
                UpdateColor(mode == CarHighlightMode.Selected ? SelectedColor : HoverColor);
            }
        }

        private void Update()
        {
            if (_mode != CarHighlightMode.Selected || _material == null || !Application.isPlaying) return;
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 5.0f);
            _material.color = new Color(SelectedColor.r * pulse, SelectedColor.g * pulse, SelectedColor.b * pulse, 1f);
        }

        private void UpdateColor(Color color)
        {
            if (_material != null) _material.color = color;
        }

        private void EnsureFrame()
        {
            if (_frameRoot != null) return;

            _frameRoot = new GameObject("SelectionOutlineFrame");
            _frameRoot.transform.SetParent(transform, false);

            Vector3 localCenter = new Vector3(0f, 0.8f, 0f);
            Vector3 fullSize = new Vector3(1.85f, 1.5f, 4.0f);
            if (_car != null)
            {
                VehicleHitboxUtility.GetVehicleDimensions(_car, out localCenter, out fullSize);
            }

            float pad = 0.18f;
            float sx = fullSize.x + pad * 2f;
            float sy = fullSize.y + pad * 1.2f;
            float sz = fullSize.z + pad * 2f;
            float hx = sx * 0.5f;
            float hy = sy * 0.5f;
            float hz = sz * 0.5f;
            Vector3 c = new Vector3(localCenter.x, localCenter.y + 0.04f, localCenter.z);

            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            _material = new Material(unlit) { color = HoverColor };

            float t = 0.065f;
            _edgeRenderers = new Renderer[12];
            int idx = 0;

            // 4 longitudinal edges (along Z)
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(-hx, -hy, 0f), new Vector3(t, t, sz));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(hx, -hy, 0f), new Vector3(t, t, sz));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(-hx, hy, 0f), new Vector3(t, t, sz));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(hx, hy, 0f), new Vector3(t, t, sz));

            // 4 lateral edges (along X)
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(0f, -hy, -hz), new Vector3(sx, t, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(0f, -hy, hz), new Vector3(sx, t, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(0f, hy, -hz), new Vector3(sx, t, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(0f, hy, hz), new Vector3(sx, t, t));

            // 4 vertical edges (along Y)
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(-hx, 0f, -hz), new Vector3(t, sy, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(hx, 0f, -hz), new Vector3(t, sy, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(-hx, 0f, hz), new Vector3(t, sy, t));
            _edgeRenderers[idx++] = CreateBar(c + new Vector3(hx, 0f, hz), new Vector3(t, sy, t));
        }

        private Renderer CreateBar(Vector3 localPos, Vector3 localScale)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "OutlineEdge";
            bar.transform.SetParent(_frameRoot.transform, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = localScale;

            var col = bar.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }

            var rend = bar.GetComponent<Renderer>();
            if (rend != null)
            {
                rend.sharedMaterial = _material;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
            return rend;
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                if (Application.isPlaying) Destroy(_material);
                else DestroyImmediate(_material);
                _material = null;
            }
            if (_frameRoot != null)
            {
                if (Application.isPlaying) Destroy(_frameRoot);
                else DestroyImmediate(_frameRoot);
                _frameRoot = null;
            }
        }
    }
}
