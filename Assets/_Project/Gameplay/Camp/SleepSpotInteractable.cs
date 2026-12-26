using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.Camp
{
    public class SleepSpotInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool isCardboardFallback;
        [SerializeField] private TentState tentState = TentState.Pitched;

        public bool IsCardboardFallback => isCardboardFallback;
        public TentState CurrentTentState => tentState;

        public string PromptTable => "UI_Strings";
        public string PromptKey => isCardboardFallback ? "prompt_sleep_cardboard" : "prompt_sleep_tent";
        public string KeyHint => "E";
        public bool CanInteract => isCardboardFallback || tentState == TentState.Pitched;

        public void Configure(bool isCardboardFallback, TentState tentState)
        {
            this.isCardboardFallback = isCardboardFallback;
            this.tentState = tentState;
        }

        public void SetTentState(TentState state)
        {
            tentState = state;
        }

        public bool TrySleep(SurvivalRuntime runtime)
        {
            if (!CanInteract || runtime == null) return false;

            float energyTarget = isCardboardFallback ? 60f : 100f;
            runtime.Survival.Sleep(energyTarget);
            if (!isCardboardFallback)
            {
                var boot = FindAnyObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
                if (boot != null && boot.TentStash != null && boot.TentStash.HasMattress)
                {
                    runtime.Survival.ApplyDeltas(0f, 0f, 25f, 0f, 0f, 0f);
                }
            }
            runtime.Effects.FlushAftermathsOnSleep();
            runtime.CurrentDay++;

            var excretion = runtime.GetComponent<ExcretionController>();
            if (excretion != null) excretion.ClearPoopsOnNewDay();

            runtime.PublishVitals();
            EventBus.Publish(new PlayerSleptEvent(runtime.CurrentDay, energyTarget, isCardboardFallback));
            return true;
        }

        public void Interact(GameObject interactor)
        {
            var rt = interactor != null ? interactor.GetComponent<SurvivalRuntime>() : null;
            if (rt != null)
            {
                TrySleep(rt);
            }
        }
    }
}
