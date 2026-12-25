using UnityEngine;
using Cuidacoches.Core.Interfaces;

namespace Cuidacoches.Gameplay.Gambling
{
    /// <summary>Maquina fisica del garito: [E] Tirar palanca.</summary>
    public class SlotMachineInteractable : MonoBehaviour, IInteractable
    {
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_play_slots";
        public string KeyHint => "E";
        public bool CanInteract => GamblingPanelRegistry.SlotsHost != null;

        public void Interact(GameObject interactor)
        {
            GamblingPanelRegistry.SlotsHost?.OpenSlots();
        }
    }
}
