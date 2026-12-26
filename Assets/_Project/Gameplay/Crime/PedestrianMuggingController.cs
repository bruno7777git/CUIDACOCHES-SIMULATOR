using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Crime
{
    /// <summary>
    /// Asalto a peatones en primera persona: exige arma equipada, aplica la reaccion del
    /// peaton y emite el crimen Mugging con el flag de mascara actual.
    /// </summary>
    public class PedestrianMuggingController : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private string neighborhoodId = "urbano";
        [SerializeField] private float mugRange = 3.2f;
        [SerializeField] private float crimeVisibilityRadius = 14f;

        private PlayerEquipmentState _equipment;
        private InventoryBag _bag;
        private WalletSystem _wallet;
        private SurvivalRuntime _survival;
        private GameBootstrap _bootstrap;
        private bool _hasExplicitNeighborhood;

        public float ReactionRollOverride { get; set; } = -1f;
        public string NeighborhoodId => neighborhoodId;

        public void Configure(
            PlayerEquipmentState equipment,
            WalletSystem wallet = null,
            InventoryBag bag = null,
            Camera cam = null,
            string neighborhood = null)
        {
            _equipment = equipment;
            if (wallet != null) _wallet = wallet;
            if (bag != null) _bag = bag;
            if (cam != null) playerCamera = cam;
            if (neighborhood != null)
            {
                neighborhoodId = neighborhood;
                _hasExplicitNeighborhood = true;
            }
        }

        public void SetNeighborhood(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            neighborhoodId = id;
            _hasExplicitNeighborhood = true;
        }

        public bool TryMugFromAim()
        {
            var cam = playerCamera != null ? playerCamera : GetComponentInChildren<Camera>();
            if (cam == null) return false;
            var equipment = ResolveEquipment();
            if (equipment == null || !equipment.HasWeaponEquipped) return false;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            if (!Physics.Raycast(ray, out RaycastHit hit, mugRange, ~0, QueryTriggerInteraction.Ignore)) return false;
            var target = hit.collider.GetComponentInParent<PedestrianAI>();
            if (target == null) return false;
            return TryMug(target);
        }

        public bool TryMug(PedestrianAI target)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return false;
            var equipment = ResolveEquipment();
            if (equipment == null || !equipment.HasWeaponEquipped) return false;

            var damageable = target.GetComponent<Damageable>();
            if (damageable != null && damageable.State.IsKnockedOut) return false;
            var brain = target.GetComponent<NpcBrain>();
            if (brain != null)
            {
                var state = brain.CurrentState;
                if (state == NpcBrainState.Flee || state == NpcBrainState.Combat || state == NpcBrainState.KnockedOut)
                {
                    return false;
                }
            }

            string zoneNeighborhood = ResolveNeighborhood(target);
            float roll = ReactionRollOverride >= 0f ? ReactionRollOverride : Random.value;
            var resolution = PedestrianMuggingResolver.Resolve(zoneNeighborhood, roll, true);
            if (!resolution.Allowed) return false;

            bool masked = equipment.IsMasked;
            string npcId = brain != null ? brain.NpcId : target.gameObject.name;
            Vector3 targetPos = target.transform.position;
            float visibility = Mathf.Max(crimeVisibilityRadius, resolution.VisibilityRadius);
            EventBus.Publish(new CrimeCommittedEvent(
                CrimeType.Mugging,
                targetPos,
                "Player",
                visibility,
                masked));
            EventBus.Publish(new DriverBarkEvent(
                transform.position + Vector3.up * 2f,
                "Barks_Strings",
                "bark_mugging_demand",
                2.2f));

            switch (resolution.Outcome)
            {
                case MuggingOutcome.Surrendered:
                {
                    var wallet = ResolveWallet();
                    if (wallet != null && resolution.CashTaken > 0)
                    {
                        wallet.AddMoney(resolution.CashTaken, TransactionSource.CombatLoot);
                    }
                    if (!string.IsNullOrEmpty(resolution.ItemId))
                    {
                        var item = ResolveCatalogItem(resolution.ItemId);
                        var bag = ResolveBag();
                        if (item != null && bag != null) bag.TryAdd(item, 1);
                    }
                    if (target != null && target.gameObject.activeInHierarchy)
                    {
                        target.ApplyReaction(NpcBrainState.ReactToPlayer, transform.position, 4f);
                    }
                    EventBus.Publish(new DriverBarkEvent(
                        targetPos + Vector3.up * 2f,
                        "Barks_Strings",
                        "bark_mugging_surrender",
                        2.4f));
                    break;
                }
                case MuggingOutcome.FoughtBack:
                    if (target != null && target.gameObject.activeInHierarchy)
                    {
                        target.ApplyReaction(NpcBrainState.Combat, transform.position, 8f);
                    }
                    EventBus.Publish(new DriverBarkEvent(
                        targetPos + Vector3.up * 2f,
                        "Barks_Strings",
                        "bark_mugging_fight",
                        2.4f));
                    break;
                case MuggingOutcome.Fled:
                    if (target != null && target.gameObject.activeInHierarchy)
                    {
                        target.ApplyReaction(NpcBrainState.Flee, transform.position, 6f);
                    }
                    EventBus.Publish(new DriverBarkEvent(
                        targetPos + Vector3.up * 2f,
                        "Barks_Strings",
                        "bark_mugging_flee",
                        2.8f));
                    break;
            }

            EventBus.Publish(new PedestrianMuggedEvent(npcId, resolution.Outcome, resolution.CashTaken));
            return true;
        }

        private string ResolveNeighborhood(PedestrianAI target)
        {
            if (_hasExplicitNeighborhood) return neighborhoodId;
            var zones = FindObjectsByType<StreetZone>();
            Vector3 origin = target != null ? target.transform.position : transform.position;
            StreetZone nearest = null;
            float best = float.MaxValue;
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i] == null || zones[i].Config == null) continue;
                float d = Vector3.Distance(origin, zones[i].transform.position);
                if (d < best)
                {
                    best = d;
                    nearest = zones[i];
                }
            }
            if (nearest != null && !string.IsNullOrEmpty(nearest.Config.NeighborhoodId)) return nearest.Config.NeighborhoodId;
            return neighborhoodId;
        }

        private PlayerEquipmentState ResolveEquipment()
        {
            if (_equipment != null) return _equipment;
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();
            if (_survival != null && _survival.Equipment != null) _equipment = _survival.Equipment;
            return _equipment;
        }

        private InventoryBag ResolveBag()
        {
            if (_bag != null) return _bag;
            if (_survival == null) _survival = GetComponent<SurvivalRuntime>();
            if (_survival != null) _bag = _survival.Inventory;
            return _bag;
        }

        private WalletSystem ResolveWallet()
        {
            if (_wallet != null) return _wallet;
            if (_bootstrap == null) _bootstrap = FindAnyObjectByType<GameBootstrap>();
            if (_bootstrap != null) _wallet = _bootstrap.Wallet;
            return _wallet;
        }

        private ItemSO ResolveCatalogItem(string itemId)
        {
            if (_bootstrap == null) _bootstrap = FindAnyObjectByType<GameBootstrap>();
            return _bootstrap != null ? _bootstrap.ResolveCatalogItem(itemId) : null;
        }
    }
}
