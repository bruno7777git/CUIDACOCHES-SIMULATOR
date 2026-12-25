using System;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Gambling
{
    /// <summary>
    /// Chance baja de mini-redada policial en el garito, con ventana de escape de 8 s
    /// por la puerta trasera. Si te quedas adentro, aplica cacheo/arresto si llevas
    /// contrabando o estrellas de Marcado.
    /// </summary>
    public class GaritoRaidController : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private Transform backDoorEscapePoint;
        [SerializeField] private float backDoorRadius = 1.5f;

        public Action OnRaidCaught { get; set; }
        public event Action RaidStarted;
        public event Action<bool> RaidResolved;
        public Func<int> WantedStarsProvider { get; set; }

        public bool IsRaidActive { get; private set; }
        public bool PlayerEscaped { get; private set; }
        public bool RaidConsequenceTriggered { get; private set; }
        public float RemainingEscapeSeconds { get; private set; }
        public int ConsecutiveRounds { get; private set; }

        public void Configure(Transform playerTransform, Transform backDoorPoint)
        {
            player = playerTransform;
            if (backDoorPoint != null) backDoorEscapePoint = backDoorPoint;
        }

        public bool EvaluateRoundRaidChance(int wantedStars, int consecutiveRounds, float roll01)
        {
            float chance = 0.01f;
            if (wantedStars > 0) chance += 0.04f;
            if (consecutiveRounds >= 8) chance += 0.02f;
            chance = Mathf.Min(0.08f, chance);
            return Mathf.Clamp01(roll01) < chance;
        }

        public void NotifyRoundPlayed()
        {
            ConsecutiveRounds++;
            if (IsRaidActive) return;
            int stars = ResolveWantedStars();
            if (EvaluateRoundRaidChance(stars, ConsecutiveRounds, UnityEngine.Random.value))
            {
                TriggerRaid();
            }
        }

        public void TriggerRaid(float escapeWindowSeconds = 8f)
        {
            IsRaidActive = true;
            PlayerEscaped = false;
            RaidConsequenceTriggered = false;
            RemainingEscapeSeconds = Mathf.Max(0.1f, escapeWindowSeconds);
            EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_garito_raid", "!"));
            RaidStarted?.Invoke();
        }

        public void NotifyPlayerExitedBackDoor()
        {
            if (!IsRaidActive) return;
            IsRaidActive = false;
            PlayerEscaped = true;
            RaidConsequenceTriggered = false;
            RemainingEscapeSeconds = 0f;
            ConsecutiveRounds = 0;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            RaidResolved?.Invoke(true);
        }

        public void TickRaid(float deltaTime)
        {
            if (!IsRaidActive) return;
            RemainingEscapeSeconds -= Mathf.Max(0f, deltaTime);
            if (RemainingEscapeSeconds > 0f) return;

            RemainingEscapeSeconds = 0f;
            IsRaidActive = false;
            PlayerEscaped = false;
            RaidConsequenceTriggered = true;
            ConsecutiveRounds = 0;
            EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
            if (OnRaidCaught != null) OnRaidCaught();
            else DefaultConsequence();
            RaidResolved?.Invoke(false);
        }

        private void Update()
        {
            if (player == null)
            {
                var playerObject = GameObject.FindWithTag("Player");
                if (playerObject != null) player = playerObject.transform;
            }
            if (!IsRaidActive) return;

            if (player != null && backDoorEscapePoint != null &&
                Vector3.Distance(player.position, backDoorEscapePoint.position) <= backDoorRadius)
            {
                NotifyPlayerExitedBackDoor();
                return;
            }
            TickRaid(Time.deltaTime);
        }

        private int ResolveWantedStars()
        {
            if (WantedStarsProvider != null) return WantedStarsProvider();
            var witnessSystem = FindFirstObjectByType<CrimeWitnessSystem>();
            return witnessSystem != null && witnessSystem.Router != null
                ? witnessSystem.Router.RecognitionState.WantedStars
                : 0;
        }

        private void DefaultConsequence()
        {
            if (player == null) return;
            var survival = player.GetComponent<SurvivalRuntime>();
            bool hasContraband = survival != null && survival.Inventory != null &&
                                 survival.Inventory.CountIllegalItems() > 0;
            int stars = ResolveWantedStars();
            if (!hasContraband && stars <= 0) return;
            var ko = player.GetComponent<PlayerKoHandler>();
            if (ko != null) ko.ApplyIncomingDamage(999f, fromPolice: true, "garito_raid");
        }
    }
}
