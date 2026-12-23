using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;

namespace Cuidacoches.Gameplay.World
{
    public class StoreRobberyLoot : MonoBehaviour, IInteractable
    {
        public System.Action OnGrabbed;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_pick_scavenge";
        public string KeyHint => "E";
        public bool CanInteract => OnGrabbed != null;

        public void Interact(GameObject interactor)
        {
            OnGrabbed?.Invoke();
        }
    }

    public class StoreRobberyEventController : MonoBehaviour
    {
        [SerializeField] private CityEventSystem cityEventSystem;
        [SerializeField] private Vector3 robberyPosition = new Vector3(-4f, 1f, 12f);
        [SerializeField] private int lootCash = 25;
        [SerializeField] private float robberSpeed = 3.2f;
        [SerializeField] private float robberEscapeDistance = 25f;

        private GameObject _robber;
        private GameObject _loot;
        private Vector3 _robberDir = Vector3.forward;
        private bool _active;
        private bool _subscribed;

        public bool IsActive => _active;
        public GameObject Robber => _robber;
        public GameObject Loot => _loot;
        public int LootCash => lootCash;

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<CityEventStartedEvent>(HandleStarted);
            EventBus.Subscribe<CityEventEndedEvent>(HandleEnded);
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<CityEventStartedEvent>(HandleStarted);
            EventBus.Unsubscribe<CityEventEndedEvent>(HandleEnded);
        }

        public void Configure(CityEventSystem events, Vector3 position, int cash = 25)
        {
            cityEventSystem = events;
            robberyPosition = position;
            lootCash = cash;
            Subscribe();
        }

        private void HandleStarted(CityEventStartedEvent evt)
        {
            if (evt.EventId == "event_store_robbery") StartRobbery();
        }

        private void HandleEnded(CityEventEndedEvent evt)
        {
            if (evt.EventId == "event_store_robbery" && _active) ResolveIgnored();
        }

        public void StartRobbery()
        {
            if (_active) return;
            _active = true;
            _robberDir = new Vector3(0.4f, 0f, 1f).normalized;

            _robber = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            _robber.name = "Robber_Store";
            _robber.transform.position = robberyPosition;
            _robber.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
            var damageable = _robber.AddComponent<Damageable>();
            damageable.Configure("robber_store", NpcRole.Pedestrian, 30f);
            damageable.OnKnockedOut += _ => StopRobber();

            _loot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _loot.name = "Robbery_Loot";
            _loot.transform.position = robberyPosition + new Vector3(-0.8f, -0.6f, 0.4f);
            _loot.transform.localScale = new Vector3(0.35f, 0.35f, 0.35f);
            var loot = _loot.AddComponent<StoreRobberyLoot>();
            loot.OnGrabbed = GrabLoot;
        }

        private void Update()
        {
            if (!_active || _robber == null) return;
            _robber.transform.position += _robberDir * (robberSpeed * Time.deltaTime);
            if (Vector3.Distance(_robber.transform.position, robberyPosition) >= robberEscapeDistance)
            {
                ResolveIgnored();
            }
        }

        public void StopRobber()
        {
            if (!_active) return;
            Resolve(StoreRobberyAction.RobberStopped, false);
        }

        public void GrabLoot()
        {
            if (!_active) return;
            Resolve(StoreRobberyAction.LootGrabbed, HasPoliceWitness());
        }

        private void ResolveIgnored()
        {
            if (_active) Resolve(StoreRobberyAction.Ignored, false);
        }

        private void Resolve(StoreRobberyAction action, bool policeWitness)
        {
            _active = false;
            if (cityEventSystem == null) cityEventSystem = FindFirstObjectByType<CityEventSystem>();
            if (cityEventSystem != null) cityEventSystem.ResolveStoreRobbery(action, policeWitness, lootCash);
            Cleanup();
        }

        private bool HasPoliceWitness()
        {
            Vector3 anchor = transform.position;
            var player = GameObject.FindWithTag("Player");
            if (player != null) anchor = player.transform.position;
            var police = FindObjectsByType<PoliceAI>(FindObjectsSortMode.None);
            for (int i = 0; i < police.Length; i++)
            {
                if (police[i] == null || !police[i].enabled) continue;
                if (Vector3.Distance(police[i].transform.position, anchor) <= 18f) return true;
            }
            return false;
        }

        private void Cleanup()
        {
            DestroyRuntimeObject(_robber);
            DestroyRuntimeObject(_loot);
            _robber = null;
            _loot = null;
        }

        private static void DestroyRuntimeObject(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
