using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.AI;

namespace Cuidacoches.UI
{
    /// <summary>Permite abrir el panel de supervision con [E] al hablar fisicamente con tu empleado.</summary>
    public class WorkerSupervisionInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private HiredWorkerAI worker;

        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_supervise_worker";
        public string KeyHint => "E";
        public bool CanInteract
        {
            get
            {
                var target = ResolveWorker();
                return target != null && target.Record != null;
            }
        }

        public void Configure(HiredWorkerAI workerAi)
        {
            worker = workerAi;
        }

        private HiredWorkerAI ResolveWorker()
        {
            if (worker == null) worker = GetComponent<HiredWorkerAI>();
            return worker;
        }

        public void Interact(GameObject interactor)
        {
            var target = ResolveWorker();
            if (target == null || target.Record == null) return;
            var panel = FindFirstObjectByType<WorkerSupervisionPanelUI>();
            if (panel == null) panel = WorkerSupervisionPanelUI.CreateRuntimeInstance();
            if (panel != null) panel.Open(target.Record, target);
        }
    }
}
