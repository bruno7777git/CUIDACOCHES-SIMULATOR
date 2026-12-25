using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Survival
{
    public class ScavengingItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private ItemSO item;
        private bool _picked;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_pick_scavenge";
        public string KeyHint => "E";
        public bool CanInteract => !_picked && item != null;

        public void Configure(ItemSO itemToGive)
        {
            item = itemToGive;
            _picked = false;
            gameObject.SetActive(true);
        }

        public bool TryPickup(InventoryBag bag)
        {
            if (_picked || item == null || bag == null) return false;
            if (!bag.TryAdd(item, 1)) return false;

            _picked = true;
            gameObject.SetActive(false);
            return true;
        }

        public void Interact(GameObject interactor)
        {
            var runtime = interactor != null ? interactor.GetComponent<SurvivalRuntime>() : null;
            if (runtime != null)
            {
                TryPickup(runtime.Inventory);
            }
        }
    }
}
