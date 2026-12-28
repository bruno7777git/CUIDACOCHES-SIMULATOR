using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Parking
{
    /// <summary>
    /// Allows the player to start guiding a parked car out into traffic ("dale, dale")
    /// once its owner has returned and boarded.
    /// </summary>
    public class CarExitInteractable : MonoBehaviour, IInteractable
    {
        private CarAIController _car;
        private BoxCollider _triggerCollider;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_guide_exit";
        public string KeyHint => "E";
        public bool CanInteract => _car != null
                                   && _car.State == CarState.WaitingForExitGuide
                                   && !_car.IsRunningAutonomousExit;

        public void Initialize(CarAIController car)
        {
            _car = car;
            EnsureCollider();
            SyncColliderEnabled();
        }

        private void Awake()
        {
            if (_car == null) _car = GetComponentInParent<CarAIController>();
            EnsureCollider();
        }

        private void Update()
        {
            SyncColliderEnabled();
        }

        private void EnsureCollider()
        {
            if (_triggerCollider == null) _triggerCollider = GetComponent<BoxCollider>();
            if (_triggerCollider == null) _triggerCollider = gameObject.AddComponent<BoxCollider>();
            _triggerCollider.isTrigger = true;
            _triggerCollider.size = new Vector3(2.2f, 1.5f, 4.2f);
            _triggerCollider.center = new Vector3(0f, 0.9f, 0f);
        }

        private void SyncColliderEnabled()
        {
            if (_triggerCollider != null)
            {
                _triggerCollider.enabled = CanInteract;
            }
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            var guide = interactor != null ? interactor.GetComponent<CarExitGuideController>() : null;
            if (guide == null) guide = FindAnyObjectByType<CarExitGuideController>();
            if (guide != null)
            {
                guide.BeginGuidingExit(_car);
            }
        }
    }
}
