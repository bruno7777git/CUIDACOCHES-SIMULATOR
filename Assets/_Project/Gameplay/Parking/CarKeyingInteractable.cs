using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    public class CarKeyingInteractable : MonoBehaviour
    {
        [SerializeField] private CarAIController targetCar;
        [SerializeField] private GameObject scratchDecalObject;
        [SerializeField] private float requiredHoldSeconds = 2.5f;

        private CarKeyingProgress _progress;
        private bool _scratchedLocal;

        public bool IsScratched => _scratchedLocal || (targetCar != null && targetCar.IsScratched);
        public float Progress01 => _progress != null ? _progress.Progress01 : 0f;

        private void Awake()
        {
            if (targetCar == null) targetCar = GetComponent<CarAIController>();
            _progress = new CarKeyingProgress(requiredHoldSeconds);
            _scratchedLocal = false;
            if (scratchDecalObject != null) scratchDecalObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (!IsScratched && _progress != null)
            {
                _progress.Tick(false, 0f);
            }
        }

        public void Configure(CarAIController car, GameObject decal)
        {
            targetCar = car;
            scratchDecalObject = decal;
            _progress = new CarKeyingProgress(requiredHoldSeconds);
            _scratchedLocal = false;
            if (scratchDecalObject != null) scratchDecalObject.SetActive(false);
        }

        public void TickHold(bool held, float deltaTime)
        {
            if (IsScratched) return;
            if (_progress == null) _progress = new CarKeyingProgress(requiredHoldSeconds);

            if (_progress.Tick(held, deltaTime))
            {
                ApplyScratch();
            }
        }

        private void ApplyScratch()
        {
            _scratchedLocal = true;
            if (targetCar != null)
            {
                targetCar.MarkScratched();
            }
            if (scratchDecalObject != null)
            {
                scratchDecalObject.SetActive(true);
            }

            string id = targetCar != null ? targetCar.CarId : gameObject.name;
            EventBus.Publish(new CarScratchedEvent(id, transform.position));
            EventBus.Publish(new CrimeCommittedEvent(CrimeType.Vandalism, transform.position, "Player", 12f, CrimeMaskUtility.IsPlayerMasked()));
        }
    }
}
