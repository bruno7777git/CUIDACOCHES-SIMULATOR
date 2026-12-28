using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Gameplay.Survival
{
    public class ExcretionController : MonoBehaviour
    {
        [SerializeField] private float poopHoldSeconds = 4.0f;
        [SerializeField] private float publicDetectionRadius = 11f;
        [SerializeField] private GameObject poopPropPrefab;

        private SurvivalState _survival;
        private FirstPersonController _fps;
        private ValetDriveController _valet;
        private WindshieldCleaner _cleaner;
        private CarExitGuideController _exitGuide;
        private InputAction _peeAction;
        private InputAction _poopAction;
        private float _poopElapsed;
        private bool _blocked;
        private readonly List<GameObject> _spawnedPoops = new List<GameObject>();

        public int SpawnedPoopCount => _spawnedPoops.Count;
        public float PoopProgress01 => Mathf.Clamp01(_poopElapsed / Mathf.Max(0.5f, poopHoldSeconds));

        [SerializeField] private UnityEngine.InputSystem.InputActionAsset inputActions;

        private void Start()
        {
            if (_survival == null)
            {
                var rt = GetComponent<SurvivalRuntime>();
                if (rt != null) _survival = rt.Survival;
            }
            if (_fps == null) _fps = GetComponent<FirstPersonController>();
            if (_valet == null) _valet = GetComponent<ValetDriveController>();
            if (_cleaner == null) _cleaner = GetComponent<WindshieldCleaner>();
            if (_exitGuide == null) _exitGuide = GetComponent<CarExitGuideController>();
            if (_peeAction == null && inputActions != null)
            {
                var map = inputActions.FindActionMap("OnFoot", false);
                _peeAction = map?.FindAction("Pee", false);
                _poopAction = map?.FindAction("Poop", false);
            }
        }

        public void ConfigureRuntime(
            SurvivalState survival,
            FirstPersonController fps,
            ValetDriveController valet,
            WindshieldCleaner cleaner,
            InputActionAsset actions,
            GameObject poopPrefab)
        {
            _survival = survival;
            _fps = fps;
            _valet = valet;
            _cleaner = cleaner;
            if (actions != null) inputActions = actions;
            poopPropPrefab = poopPrefab;
            if (actions != null)
            {
                var map = actions.FindActionMap("OnFoot", false);
                _peeAction = map?.FindAction("Pee", false);
                _poopAction = map?.FindAction("Poop", false);
            }
        }

        public void SetBlocked(bool blocked) => _blocked = blocked;

        private bool IsActionBlocked()
        {
            return _blocked ||
                   (_fps != null && _fps.IsMovementLocked) ||
                   (_valet != null && _valet.IsDriving) ||
                   (_cleaner != null && _cleaner.IsCleaning) ||
                   (_exitGuide != null && _exitGuide.IsGuiding);
        }

        private void Update()
        {
            if (_survival == null) return;
            if (IsActionBlocked())
            {
                _poopElapsed = 0f;
                return;
            }

            if (_peeAction != null && _peeAction.WasPressedThisFrame())
            {
                PerformPee(IsInPublicView());
            }

            bool holdingPoop = _poopAction != null && _poopAction.IsPressed();
            TickPoopHold(holdingPoop, Time.deltaTime, IsInPublicView());
        }

        public bool PerformPee(bool inPublicView)
        {
            if (IsActionBlocked() || _survival == null) return false;
            _survival.Bladder = 0f;
            EmitExcretion(isPoop: false, inPublicView: inPublicView);
            return true;
        }

        public void TickPoopHold(bool held, float deltaTime, bool inPublicView)
        {
            if (IsActionBlocked() || _survival == null)
            {
                _poopElapsed = 0f;
                return;
            }

            if (!held)
            {
                _poopElapsed = 0f;
                return;
            }

            _poopElapsed += Mathf.Max(0f, deltaTime);
            if (_poopElapsed >= poopHoldSeconds)
            {
                _poopElapsed = 0f;
                _survival.Bowel = 0f;
                SpawnPoopProp();
                EmitExcretion(isPoop: true, inPublicView: inPublicView);
            }
        }

        private void EmitExcretion(bool isPoop, bool inPublicView)
        {
            EventBus.Publish(new ExcretionPerformedEvent(isPoop, transform.position, inPublicView));
            if (inPublicView)
            {
                EventBus.Publish(new CrimeCommittedEvent(CrimeType.PublicIndecency, transform.position, "Player", publicDetectionRadius * ProgressionRuntime.GlobalStealthDetectionMultiplier, Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
            }
        }

        private void SpawnPoopProp()
        {
            Vector3 origin = transform.position + transform.forward * -0.4f + Vector3.up * 0.8f;
            float groundY = 0.15f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundY = hit.point.y;
            }
            Vector3 dropPos = new Vector3(origin.x, groundY + 0.08f, origin.z);
            GameObject prop = poopPropPrefab != null
                ? Instantiate(poopPropPrefab, dropPos, Quaternion.identity)
                : GameObject.CreatePrimitive(PrimitiveType.Sphere);

            prop.name = "StreetPoopProp";
            prop.transform.position = dropPos;
            prop.transform.localScale = new Vector3(0.26f, 0.16f, 0.26f);
            var col = prop.GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
            _spawnedPoops.Add(prop);
        }

        public void ClearPoopsOnNewDay()
        {
            ClearPoops();
        }

        public void ClearPoopsOnRain()
        {
            ClearPoops();
        }

        private void ClearPoops()
        {
            for (int i = _spawnedPoops.Count - 1; i >= 0; i--)
            {
                if (_spawnedPoops[i] == null) continue;
                if (Application.isPlaying) Destroy(_spawnedPoops[i]);
                else DestroyImmediate(_spawnedPoops[i]);
            }
            _spawnedPoops.Clear();
        }

        private bool IsInPublicView()
        {
            var witnessSystem = FindAnyObjectByType<Cuidacoches.Gameplay.Crime.CrimeWitnessSystem>();
            if (witnessSystem != null && witnessSystem.Router != null)
            {
                return witnessSystem.Router.AnyWitnessCanSee(transform.position, publicDetectionRadius);
            }
            return transform.position.x > -6.2f;
        }
    }
}
