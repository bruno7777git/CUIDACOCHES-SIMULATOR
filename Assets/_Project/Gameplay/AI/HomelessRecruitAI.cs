using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Indigente reclutable en plazas y esquinas: [E] Ofrecer laburo decide rechazo con
    /// cooldown o aceptacion, y en ese caso lo suma a la plantilla y lo asigna a una cuadra libre.
    /// </summary>
    [RequireComponent(typeof(NpcBrain))]
    public class HomelessRecruitAI : MonoBehaviour, IInteractable
    {
        private NpcBrain _brain;
        private Damageable _damageable;
        private HomelessRecruitmentEvaluator _evaluator;
        private EmpireRuntime _runtime;

        public bool HasBeenRecruited { get; private set; }
        public float LastRoll01 { get; private set; }
        public string LastBarkKey { get; private set; }
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_offer_job";
        public string KeyHint => "E";
        public bool CanInteract => !HasBeenRecruited && (_damageable == null || !_damageable.State.IsKnockedOut);

        public string RecruitId
        {
            get
            {
                EnsureReferences();
                return _brain != null ? _brain.NpcId : gameObject.name;
            }
        }

        public void Configure(HomelessRecruitmentEvaluator evaluator = null, EmpireRuntime runtime = null)
        {
            if (evaluator != null) _evaluator = evaluator;
            if (runtime != null) _runtime = runtime;
        }

        private void Awake()
        {
            EnsureReferences();
        }

        private void EnsureReferences()
        {
            if (_brain == null) _brain = GetComponent<NpcBrain>();
            if (_damageable == null) _damageable = GetComponent<Damageable>();
        }

        private EmpireRuntime ResolveRuntime()
        {
            if (_runtime != null) return _runtime;
            _runtime = EmpireRuntime.Instance != null ? EmpireRuntime.Instance : FindFirstObjectByType<EmpireRuntime>();
            return _runtime;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract) return;
            EnsureReferences();
            var runtime = ResolveRuntime();
            var evaluator = _evaluator != null ? _evaluator : runtime != null ? runtime.Recruitment : null;
            if (evaluator == null)
            {
                evaluator = new HomelessRecruitmentEvaluator();
                _evaluator = evaluator;
            }

            float gameTime = runtime != null ? runtime.CurrentGameTimeHours : Time.time;
            float roll = Random.value;
            LastRoll01 = roll;
            var result = evaluator.EvaluateOffer(RecruitId, roll, gameTime);
            LastBarkKey = result.BarkKey;
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", result.BarkKey, 2.6f));
            if (!result.Accepted || result.Worker == null) return;
            if (runtime == null) return;

            var zone = FindAssignableZone();
            bool hired = zone != null
                ? runtime.Roster.TryHireAndAssign(result.Worker, zone)
                : runtime.Roster.TryAddWorker(result.Worker);
            if (!hired && zone != null) hired = runtime.Roster.TryAddWorker(result.Worker);
            if (!hired) return;

            HasBeenRecruited = true;
            if (_brain != null) _brain.SetState(NpcBrainState.Idle);
            var marker = transform.Find("RecruitMarker");
            if (marker != null) marker.gameObject.SetActive(false);
        }

        private StreetZone FindAssignableZone()
        {
            var zones = FindObjectsByType<StreetZone>(FindObjectsSortMode.None);
            StreetZone best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < zones.Length; i++)
            {
                var zone = zones[i];
                if (zone == null || zone.OwnerId != "Player" || zone.AssignedWorkerIds.Count > 0) continue;
                float distance = Vector3.Distance(transform.position, zone.transform.position);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = zone;
                }
            }
            return best;
        }
    }
}
