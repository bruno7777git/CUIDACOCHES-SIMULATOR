using UnityEngine;
using UnityEngine.InputSystem;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Gameplay.Prison
{
    /// <summary>Escritorio del guardia: pagar fianza o hacer arreglo/botonear.</summary>
    public class PrisonGuardDesk : MonoBehaviour, IInteractable
    {
        [SerializeField] private bool snitchMode;

        public string PromptTable => "UI_Strings";
        public string PromptKey => snitchMode ? "prompt_prison_snitch" : "prompt_prison_bail";
        public string KeyHint => "E";
        public bool CanInteract => PrisonSceneJailHandler.ActiveInstance != null &&
                                   PrisonSceneJailHandler.ActiveInstance.Session != null;

        public void Configure(bool snitch)
        {
            snitchMode = snitch;
        }

        public void Interact(GameObject interactor)
        {
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null) return;
            if (snitchMode) handler.TrySnitch();
            else handler.TryBail();
        }
    }

    /// <summary>Cucheta de la celda: dormir la condena y salir gratis al instante.</summary>
    public class PrisonBunkBed : MonoBehaviour, IInteractable
    {
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_prison_bunk";
        public string KeyHint => "E";
        public bool CanInteract => PrisonSceneJailHandler.ActiveInstance != null &&
                                   PrisonSceneJailHandler.ActiveInstance.Session != null;

        public void Interact(GameObject interactor)
        {
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null) return;
            handler.SleepOnBunkAndExit();
        }
    }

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
                                   !PrisonSceneJailHandler.ActiveInstance.Session.IsSentenceServed;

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
            handler.Session.PerformActivity(reductionSeconds, xpReward);
            if (xpReward > 0)
            {
                var progression = FindFirstObjectByType<ProgressionRuntime>();
                if (progression != null) progression.AwardXp(xpReward);
            }
        }
    }

    /// <summary>Preso charlatan que te da el alambre para intentar la fuga.</summary>
    public class PrisonInmateNpc : MonoBehaviour, IInteractable
    {
        private bool _given;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_prison_get_wire";
        public string KeyHint => "E";
        public bool CanInteract => !_given &&
                                   PrisonSceneJailHandler.ActiveInstance != null &&
                                   PrisonSceneJailHandler.ActiveInstance.Session != null &&
                                   !PrisonSceneJailHandler.ActiveInstance.Session.HasEscapeTool;

        public void Interact(GameObject interactor)
        {
            var handler = PrisonSceneJailHandler.ActiveInstance;
            if (handler == null || handler.Session == null) return;
            handler.Session.GrantEscapeTool();
            _given = true;
            EventBus.Publish(new DriverBarkEvent(
                transform.position + Vector3.up * 2f,
                "Barks_Strings",
                "bark_prison_wire",
                2.4f));
        }
    }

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
