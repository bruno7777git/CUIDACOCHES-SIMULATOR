using UnityEngine;
using Cuidacoches.Core.Interfaces;

namespace Cuidacoches.Gameplay.Prison
{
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
}
