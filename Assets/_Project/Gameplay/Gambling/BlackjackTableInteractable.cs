using UnityEngine;
using Cuidacoches.Core.Interfaces;

namespace Cuidacoches.Gameplay.Gambling
{
    /// <summary>Mesa fisica del garito: [E] Jugar Blackjack.</summary>
    public class BlackjackTableInteractable : MonoBehaviour, IInteractable
    {
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_play_blackjack";
        public string KeyHint => "E";
        public bool CanInteract => GamblingPanelRegistry.BlackjackHost != null;

        public void Interact(GameObject interactor)
        {
            GamblingPanelRegistry.BlackjackHost?.OpenBlackjack();
        }
    }
}
