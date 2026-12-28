using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Tests.EditMode.Player
{
    public class InteractionRaycasterTests
    {
        private sealed class FakeInteractable : IInteractable
        {
            public string PromptTable => "UI_Strings";
            public string PromptKey => "prompt_call_car";
            public string KeyHint => "E";
            public bool CanInteract { get; set; } = true;
            public int InteractCalls { get; private set; }
            public void Interact(GameObject interactor) => InteractCalls++;
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void EvaluateTarget_PublishesPromptOnValidTarget_AndClearsOnInvalidOrNull()
        {
            var go = new GameObject("RaycasterTest");
            try
            {
                var raycaster = go.AddComponent<InteractionRaycaster>();
                var target = new FakeInteractable { CanInteract = true };

                InteractionPromptEvent lastEvt = default;
                int eventCount = 0;
                EventBus.Subscribe<InteractionPromptEvent>(e => { lastEvt = e; eventCount++; });

                raycaster.EvaluateTarget(target);
                Assert.AreSame(target, raycaster.CurrentTarget);
                Assert.AreEqual(1, eventCount);
                Assert.IsTrue(lastEvt.Visible);
                Assert.AreEqual("prompt_call_car", lastEvt.EntryKey);

                // Evaluating same valid target again must not spam redundant events
                raycaster.EvaluateTarget(target);
                Assert.AreEqual(1, eventCount);

                // Target becomes non-interactable -> clears prompt immediately
                target.CanInteract = false;
                raycaster.EvaluateTarget(target);
                Assert.IsNull(raycaster.CurrentTarget);
                Assert.AreEqual(2, eventCount);
                Assert.IsFalse(lastEvt.Visible);

                // Re-enable and then pass null (destroyed/out of range) -> clears prompt
                target.CanInteract = true;
                raycaster.EvaluateTarget(target);
                raycaster.EvaluateTarget(null);
                Assert.IsNull(raycaster.CurrentTarget);
                Assert.IsFalse(lastEvt.Visible);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Update_WhenMovementLocked_PublishesPromptHidden_AndClearsTarget()
        {
            var go = new GameObject("RaycasterLockedTest");
            try
            {
                var fps = go.AddComponent<FirstPersonController>();
                var raycaster = go.AddComponent<InteractionRaycaster>();
                var target = new FakeInteractable { CanInteract = true };

                InteractionPromptEvent lastEvt = default;
                EventBus.Subscribe<InteractionPromptEvent>(e => lastEvt = e);

                raycaster.EvaluateTarget(target);
                Assert.IsTrue(lastEvt.Visible);

                fps.SetMovementLocked(true);
                typeof(InteractionRaycaster)
                    .GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(raycaster, null);

                Assert.IsNull(raycaster.CurrentTarget);
                Assert.IsFalse(lastEvt.Visible, "A locked panel must hide the world prompt instead of leaving it on screen.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
