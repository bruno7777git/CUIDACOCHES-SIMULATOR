using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.Gameplay.Prison
{
    /// <summary>Rejilla de fuga: reutiliza el minijuego de ganzua de Hito 10.</summary>
    public class PrisonEscapeVent : MonoBehaviour, IInteractable
    {
        [SerializeField] private InputActionAsset inputActions;
        private SimpleLockpickMinigame _minigame;

        public string PromptTable => "UI_Strings";
        public string PromptKey => HasTool ? "prompt_prison_escape" : "prompt_prison_escape_locked";
        public string KeyHint => "E";
        public bool CanInteract => PrisonSceneJailHandler.ActiveInstance != null &&
                                   PrisonSceneJailHandler.ActiveInstance.Session != null;
        public SimpleLockpickMinigame Minigame => _minigame;

        private static bool HasTool =>
            PrisonSceneJailHandler.ActiveInstance != null &&
            PrisonSceneJailHandler.ActiveInstance.Session != null &&
            PrisonSceneJailHandler.ActiveInstance.Session.HasEscapeTool;

        public void Configure(InputActionAsset actions)
        {
            inputActions = actions;
        }

        public void Interact(GameObject interactor)
        {
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null) return;
            if (!handler.Session.HasEscapeTool)
            {
                EventBus.Publish(new DriverBarkEvent(
                    transform.position + Vector3.up * 2f,
                    "Barks_Strings",
                    "bark_prison_no_tool",
                    2.2f));
                return;
            }

            if (_minigame == null) _minigame = GetComponent<SimpleLockpickMinigame>();
            if (_minigame == null) _minigame = gameObject.AddComponent<SimpleLockpickMinigame>();
            if (inputActions != null) _minigame.Configure(inputActions);
            _minigame.SetNeighborhood("urbano");
            _minigame.StartLockpick(
                "prison_escape_vent",
                () => handler.TryEscape(true),
                () =>
                {
                    handler.OnEscapeAttemptCaught();
                    EventBus.Publish(new DriverBarkEvent(
                        transform.position + Vector3.up * 2f,
                        "Barks_Strings",
                        "bark_prison_escape_caught",
                        2.4f));
                });
        }
    }
}
