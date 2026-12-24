using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Empire;

namespace Cuidacoches.Tests.EditMode.Hito9
{
    public class HomelessRecruitmentTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Recruitment_RefusalRoll_ReturnsRefusedBarkAndSetsCooldown()
        {
            var evaluator = new HomelessRecruitmentEvaluator();

            var refused = evaluator.EvaluateOffer("homeless_01", 0.2f, 10f);

            Assert.IsFalse(refused.Accepted);
            Assert.IsNull(refused.Worker);
            Assert.IsFalse(string.IsNullOrEmpty(refused.BarkKey));
            Assert.IsTrue(refused.BarkKey.StartsWith("bark_homeless_refuse"));
            Assert.Greater(refused.CooldownUntil, 10f);

            var retry = evaluator.EvaluateOffer("homeless_01", 0.9f, 10.5f);
            Assert.IsFalse(retry.Accepted);
            Assert.IsTrue(evaluator.IsOnCooldown("homeless_01", 10.5f));

            var afterCooldown = evaluator.EvaluateOffer("homeless_01", 0.9f, refused.CooldownUntil + 0.1f);
            Assert.IsTrue(afterCooldown.Accepted);
            Assert.IsFalse(evaluator.IsOnCooldown("homeless_01", refused.CooldownUntil + 0.1f));
        }

        [Test]
        public void Recruitment_AcceptRoll_CreatesWorkerRecordWithPersonalityAndCut()
        {
            var evaluator = new HomelessRecruitmentEvaluator();

            var accepted = evaluator.EvaluateOffer("homeless_02", 0.75f, 10f);

            Assert.IsTrue(accepted.Accepted);
            Assert.IsNotNull(accepted.Worker);
            Assert.AreEqual("homeless_02", accepted.Worker.WorkerId);
            Assert.AreEqual(0.35f, accepted.Worker.CommissionCut, 0.0001f);
            Assert.AreEqual(0.65f, accepted.Worker.PlayerShare, 0.0001f);
            Assert.IsTrue(System.Enum.IsDefined(typeof(WorkerPersonality), accepted.Worker.Personality));
            Assert.AreEqual("bark_homeless_accept", accepted.BarkKey);
        }

        [Test]
        public void HomelessRecruitAI_ImplementsInteractableContractSoRaycasterCanTargetIt()
        {
            var go = new GameObject("HomelessInteractableTest");
            try
            {
                go.AddComponent<NpcBrain>();
                go.AddComponent<Damageable>();
                var recruit = go.AddComponent<HomelessRecruitAI>();

                Assert.IsInstanceOf<IInteractable>(recruit);
                Assert.IsTrue(recruit.CanInteract);
                Assert.AreEqual("UI_Strings", recruit.PromptTable);
                Assert.AreEqual("prompt_offer_job", recruit.PromptKey);
                Assert.AreEqual("E", recruit.KeyHint);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
