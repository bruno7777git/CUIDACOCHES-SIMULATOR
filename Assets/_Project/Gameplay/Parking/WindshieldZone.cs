using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Gameplay.Parking
{
    public class WindshieldZone : MonoBehaviour, IInteractable
    {
        [SerializeField] private string carId;
        [SerializeField] private bool atTrafficLight;
        [SerializeField] private int baseTip = 18;
        [SerializeField] private Renderer dirtOverlayRenderer;

        private WindshieldDirtGrid _grid;
        private MaterialPropertyBlock _mpb;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public string CarId => string.IsNullOrEmpty(carId) ? gameObject.name : carId;
        public bool AtTrafficLight => atTrafficLight;
        public int BaseTip => baseTip;
        public WindshieldDirtGrid Grid => _grid ?? (_grid = new WindshieldDirtGrid(8, 4, 1f));
        public bool IsCleaned => Grid.IsCleanComplete;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_clean_windshield";
        public string KeyHint => "E";
        public bool CanInteract => !IsCleaned && atTrafficLight;

        private void Awake()
        {
            _grid = new WindshieldDirtGrid(8, 4, 1f);
            _mpb = new MaterialPropertyBlock();
            UpdateVisualDirt();
        }

        public void Configure(string id, bool isAtTrafficLight, int tipAmount, Renderer dirtRenderer)
        {
            carId = id;
            atTrafficLight = isAtTrafficLight;
            baseTip = tipAmount;
            dirtOverlayRenderer = dirtRenderer;
            if (dirtOverlayRenderer != null) dirtOverlayRenderer.enabled = true;
            _grid = new WindshieldDirtGrid(8, 4, 1f);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            UpdateVisualDirt();
        }

        public void SetAtTrafficLight(bool isAtTrafficLight) => atTrafficLight = isAtTrafficLight;

        public void Interact(GameObject interactor)
        {
            // La guía manual y el estacionamiento en primera persona tienen prioridad sobre limpiar.
            var guide = FindAnyObjectByType<ParkingGuideController>();
            if (guide != null && guide.IsBusy) return;
            var externalPark = FindAnyObjectByType<ExternalFirstPersonParkController>();
            if (externalPark != null && externalPark.IsActive) return;

            var cleaner = interactor != null ? interactor.GetComponent<WindshieldCleaner>() : null;
            if (cleaner != null)
            {
                cleaner.BeginCleaning(this);
            }
        }

        public void Scrub(float u, float v, float radius = 0.22f, float strength = 0.9f)
        {
            float dirtRate = WeatherSystem.Instance != null ? WeatherSystem.Instance.WindshieldDirtRate : 0f;
            float dirtResistance = Mathf.Max(1f, dirtRate);
            Grid.CleanAt(u, v, radius, strength / dirtResistance);
            UpdateVisualDirt();
        }

        private void UpdateVisualDirt()
        {
            if (dirtOverlayRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            float alpha = Mathf.Lerp(0.62f, 0f, Grid.CleanRatio);
            dirtOverlayRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, new Color(0.42f, 0.36f, 0.25f, alpha));
            dirtOverlayRenderer.SetPropertyBlock(_mpb);
            if (Grid.IsCleanComplete) dirtOverlayRenderer.enabled = false;
        }
    }
}
