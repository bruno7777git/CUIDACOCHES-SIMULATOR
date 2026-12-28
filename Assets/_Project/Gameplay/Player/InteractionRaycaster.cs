using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Player
{
    public class InteractionRaycaster : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private float maxDistance = 4.5f;
        [SerializeField] private LayerMask interactMask = ~0;

        private InputAction _interactAction;
        private FirstPersonController _fps;
        private ParkingGuideController _guide;
        private CarExitGuideController _exitGuide;
        private bool _promptVisible;
        private string _lastTable;
        private string _lastKey;
        private string _lastHint;

        public IInteractable CurrentTarget { get; private set; }

        private void Awake()
        {
            _fps = GetComponent<FirstPersonController>();
            BindInput();
        }

        private void OnEnable()
        {
            _interactAction?.Enable();
        }

        private void OnDisable()
        {
            _interactAction?.Disable();
            EvaluateTarget(null);
        }

        public void ConfigureForSetup(Camera cam, InputActionAsset actions)
        {
            targetCamera = cam;
            inputActions = actions;
            BindInput();
        }

        private void BindInput()
        {
            if (inputActions == null) return;
            var map = inputActions.FindActionMap("OnFoot", false) ?? inputActions.FindActionMap("Player", false);
            _interactAction = map?.FindAction("Interact", false);
        }

        public bool ShouldYieldToExitGuide()
        {
            if (_exitGuide == null) _exitGuide = GetComponent<CarExitGuideController>() ?? FindAnyObjectByType<CarExitGuideController>();
            return _exitGuide != null && _exitGuide.IsGuiding;
        }

        private void Update()
        {
            if (ShouldYieldToExitGuide())
            {
                // La guía de salida maneja su propio prompt ("LMB") mientras mantiene bloqueado
                // el movimiento del jugador: no pisamos ese prompt con EvaluateTarget(null).
                ClearTargetSilently();
                return;
            }

            if (_fps == null) _fps = GetComponent<FirstPersonController>();
            if (_fps != null && _fps.IsMovementLocked)
            {
                // EvaluateTarget(null) publica el ocultamiento. Limpiar el estado a mano dejaba el
                // último prompt dibujado sobre el inventario, el celular o la pausa.
                EvaluateTarget(null);
                return;
            }

            if (_guide == null) _guide = FindAnyObjectByType<ParkingGuideController>();
            if (_guide != null && _guide.IsBusy)
            {
                // La guía manual maneja su propio prompt y su propia tecla E: no ejecutamos
                // interacción del mundo ni publicamos un ocultamiento que pise ese prompt.
                ClearTargetSilently();
                return;
            }

            RefreshTargetNow();
            if (CurrentTarget != null && _interactAction != null && _interactAction.WasPressedThisFrame())
            {
                TryInteractCurrent();
            }
        }

        /// <summary>
        /// Recalcula el objetivo bajo la mira en el acto. Lo usan los controladores de
        /// estacionamiento para cederle prioridad al interactuable apuntado sin depender del orden de Update.
        /// </summary>
        public void RefreshTargetNow()
        {
            if (targetCamera == null) return;
            Ray ray = targetCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            IInteractable hitInteractable = null;
            var hits = Physics.RaycastAll(ray, maxDistance, interactMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;

                var candidate = col.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract)
                {
                    hitInteractable = candidate;
                    break;
                }
                if (!col.isTrigger)
                {
                    // Solid obstacle occludes anything behind it
                    break;
                }
            }
            EvaluateTarget(hitInteractable);
        }

        public void EvaluateTarget(IInteractable hitTarget)
        {
            bool valid = hitTarget != null &&
                         !(hitTarget is UnityEngine.Object unityObj && unityObj == null) &&
                         hitTarget.CanInteract;

            if (!valid)
            {
                CurrentTarget = null;
                if (_promptVisible)
                {
                    _promptVisible = false;
                    _lastTable = null;
                    _lastKey = null;
                    _lastHint = null;
                    EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
                }
                return;
            }

            CurrentTarget = hitTarget;
            if (!_promptVisible ||
                _lastTable != hitTarget.PromptTable ||
                _lastKey != hitTarget.PromptKey ||
                _lastHint != hitTarget.KeyHint)
            {
                _promptVisible = true;
                _lastTable = hitTarget.PromptTable;
                _lastKey = hitTarget.PromptKey;
                _lastHint = hitTarget.KeyHint;
                EventBus.Publish(new InteractionPromptEvent(true, _lastTable, _lastKey, _lastHint));
            }
        }

        private void ClearTargetSilently()
        {
            CurrentTarget = null;
            _promptVisible = false;
            _lastTable = null;
            _lastKey = null;
            _lastHint = null;
        }

        /// <summary>
        /// Fuerza a republicar el prompt del objetivo actual aunque el estado cacheado coincida.
        /// Lo usa ZoneBrokerInteractable para restaurar su prompt tras un error temporal sin pisar
        /// el objetivo que el jugador esté mirando en ese momento.
        /// </summary>
        public void RepublishCurrentPrompt()
        {
            if (CurrentTarget == null ||
                (CurrentTarget is UnityEngine.Object unityObj && unityObj == null) ||
                !CurrentTarget.CanInteract)
            {
                EvaluateTarget(null);
                return;
            }

            _promptVisible = false;
            _lastTable = null;
            _lastKey = null;
            _lastHint = null;
            EvaluateTarget(CurrentTarget);
        }

        public bool TryInteractCurrent()
        {
            if (CurrentTarget == null || (CurrentTarget is UnityEngine.Object uo && uo == null) || !CurrentTarget.CanInteract)
            {
                EvaluateTarget(null);
                return false;
            }

            CurrentTarget.Interact(gameObject);
            return true;
        }
    }
}
