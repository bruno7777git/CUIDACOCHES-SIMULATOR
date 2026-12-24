using UnityEngine;
using Cuidacoches.Core.Interfaces;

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
}
