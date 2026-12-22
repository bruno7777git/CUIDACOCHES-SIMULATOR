using UnityEngine;

namespace Cuidacoches.Core.Interfaces
{
    public interface IInteractable
    {
        string PromptTable { get; }
        string PromptKey { get; }
        string KeyHint { get; }
        bool CanInteract { get; }
        void Interact(GameObject interactor);
    }
}
