using UnityEngine;
using Cuidacoches.Core;
using Cuidacoches.Core.Localization;

namespace Cuidacoches.Gameplay.Vehicles
{
    /// <summary>
    /// Floating billboard shown above cars that are approaching or waiting for a parking spot.
    /// Hides itself at traffic lights, hides past max visible distance, and bobs gently in place.
    /// </summary>
    public class CarParkingIndicator : MonoBehaviour
    {
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private TextMesh label;
        [SerializeField] private float maxVisibleDistance = 28f;
        [SerializeField] private float bobAmplitude = 0.12f;
        [SerializeField] private float bobSpeed = 2.2f;

        private CarAIController _car;
        private Vector3 _baseLocalPosition;
        private bool _hasBasePosition;
        private float _bobTimer;
        private bool _visible;
        private string _lastLabelKey;

        private void Awake()
        {
            EnsureVisual();
            if (visualRoot != null)
            {
                _baseLocalPosition = visualRoot.transform.localPosition;
                _hasBasePosition = true;
            }
            SetVisible(false);
        }

        private void OnEnable()
        {
            EnsureCar();
            if (CoreServices.LocaleService != null) CoreServices.LocaleService.OnLocaleChanged += HandleLocaleChanged;
        }

        private void OnDisable()
        {
            if (CoreServices.LocaleService != null) CoreServices.LocaleService.OnLocaleChanged -= HandleLocaleChanged;
        }

        private void HandleLocaleChanged(string _)
        {
            _lastLabelKey = null;
        }

        public bool ShouldShow(CarState state, bool atTrafficLight)
        {
            if (atTrafficLight) return false;
            return state == CarState.Approaching || state == CarState.WaitingForSpot;
        }

        public string ResolveLabelKey(bool isValetOffered)
        {
            return isValetOffered ? "indicator_park_valet" : "indicator_park";
        }

        private void Update()
        {
            EnsureCar();
            if (_car == null)
            {
                SetVisible(false);
                return;
            }

            bool show = ShouldShow(_car.State, _car.AtTrafficLight);
            if (show)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    float dist = Vector3.Distance(cam.transform.position, transform.position);
                    if (dist > maxVisibleDistance) show = false;
                }
            }

            SetVisible(show);
            if (!show) return;

            RefreshBillboard();
            AnimateBob();
        }

        /// <summary>Applies rotation, bobbing and localized label; called every frame while visible.</summary>
        private void RefreshBillboard()
        {
            if (visualRoot == null) return;

            var cam = Camera.main;
            if (cam != null)
            {
                Vector3 dir = visualRoot.transform.position - cam.transform.position;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    visualRoot.transform.rotation = Quaternion.LookRotation(dir);
                }
            }

            bool isValet = _car != null && _car.IsValetOffered;
            string key = ResolveLabelKey(isValet);
            if (label == null || key == _lastLabelKey) return;
            _lastLabelKey = key;
            string fallback = isValet ? "VALET" : "ESTACIONAR";
            var locale = CoreServices.LocaleService;
            if (locale != null)
            {
                string localized = locale.GetString("UI_Strings", key);
                label.text = (string.IsNullOrEmpty(localized) || localized.StartsWith("[")) ? fallback : localized;
            }
            else
            {
                label.text = fallback;
            }
        }

        private void AnimateBob()
        {
            if (visualRoot == null || !_hasBasePosition) return;
            _bobTimer += Time.deltaTime * bobSpeed;
            Vector3 pos = _baseLocalPosition;
            pos.y += Mathf.Sin(_bobTimer) * bobAmplitude;
            visualRoot.transform.localPosition = pos;
        }

        private void EnsureCar()
        {
            if (_car == null) _car = GetComponent<CarAIController>();
        }

        private void EnsureVisual()
        {
            if (visualRoot == null)
            {
                var child = new GameObject("ParkingIndicatorVisual");
                child.transform.SetParent(transform, false);
                child.transform.localPosition = new Vector3(0f, 2.1f, 0f);
                child.SetActive(false);
                visualRoot = child;
            }
            if (label == null)
            {
                label = visualRoot.GetComponent<TextMesh>();
                if (label == null) label = visualRoot.AddComponent<TextMesh>();
                label.anchor = TextAnchor.MiddleCenter;
                label.alignment = TextAlignment.Center;
                label.characterSize = 0.055f;
                label.fontSize = 48;
                label.fontStyle = FontStyle.Bold;
                label.color = new Color(1f, 0.86f, 0.24f, 1f);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null)
                {
                    label.font = font;
                    var renderer = label.GetComponent<MeshRenderer>();
                    if (renderer != null)
                    {
                        var depthShader = Shader.Find("Cuidacoches/WorldTextDepthTested");
                        if (depthShader != null && font.material != null)
                        {
                            var mat = new Material(depthShader);
                            mat.mainTexture = font.material.mainTexture;
                            mat.color = Color.white;
                            renderer.sharedMaterial = mat;
                        }
                        else
                        {
                            renderer.sharedMaterial = font.material;
                        }
                    }
                }
                label.text = "ESTACIONAR";
            }
            if (!_hasBasePosition && visualRoot != null)
            {
                _baseLocalPosition = visualRoot.transform.localPosition;
                _hasBasePosition = true;
            }
        }

        private void SetVisible(bool visible)
        {
            if (_visible == visible) return;
            _visible = visible;
            if (visualRoot != null) visualRoot.SetActive(visible);
        }
    }
}
