using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Prison
{
    /// <summary>Actividad corta del patio: pesas (+15 XP) o trapear, descuenta condena.</summary>
    public class PrisonActivityProp : MonoBehaviour, IInteractable
    {
        [SerializeField] private string activityId = "weights";
        [SerializeField] private float reductionSeconds = 12f;
        [SerializeField] private int xpReward = 15;

        public string PromptTable => "UI_Strings";
        public string PromptKey => activityId == "mop" ? "prompt_prison_mop" : "prompt_prison_weights";
        public string KeyHint => "E";
        public bool CanInteract => PrisonSceneJailHandler.ActiveInstance != null &&
                                   PrisonSceneJailHandler.ActiveInstance.Session != null &&
                                   !PrisonSceneJailHandler.ActiveInstance.Session.IsSentenceServed &&
                                   !PrisonSceneJailHandler.ActiveInstance.Session.HasCompletedActivity(activityId);

        public void Configure(string id, float reduction, int xp)
        {
            activityId = id;
            reductionSeconds = reduction;
            xpReward = xp;
        }

        public void Interact(GameObject interactor)
        {
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null) return;
            if (!handler.Session.TryPerformActivity(activityId, reductionSeconds, xpReward, out _)) return;
            if (xpReward > 0)
            {
                var progression = FindFirstObjectByType<ProgressionRuntime>();
                if (progression != null) progression.AwardXp(xpReward);
            }
        }
    }
}
