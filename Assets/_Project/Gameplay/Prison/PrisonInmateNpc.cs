using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;

namespace Cuidacoches.Gameplay.Prison
{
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
}
