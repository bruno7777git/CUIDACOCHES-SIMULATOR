using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Tests.EditMode.Progression
{
    public class SkillTreeTests
    {
        private ProgressionConfigSO _cfg;
        private SkillNodeSO[] _nodes;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            _nodes = LoadNodes();
        }

        [TearDown]
        public void TearDown()
        {
            if (_cfg != null) Object.DestroyImmediate(_cfg);
        }

        private static SkillNodeSO[] LoadNodes()
        {
            var guids = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects/Progression" });
            return guids.Select(g => AssetDatabase.LoadAssetAtPath<SkillNodeSO>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        }

        [Test]
        public void Unlock_RejectsMissingRequirementPointsAndAlreadyOwnedWithoutMutating()
        {
            var state = new ProgressionState(_cfg);
            var tree = new SkillTreeState(state, _nodes);

            state.SetRaw(1, 0, 0);
            Assert.IsFalse(tree.TryUnlock("skill_clinical_eye"));

            state.SetRaw(2, 0, 5);
            Assert.IsFalse(tree.TryUnlock("skill_auto_park"));
            Assert.AreEqual(5, state.SkillPoints);
            Assert.IsFalse(tree.Modifiers.AutoParkUnlocked);

            state.SetRaw(3, 0, 1);
            Assert.IsFalse(tree.TryUnlock("skill_auto_park"));
            Assert.AreEqual(1, state.SkillPoints);
            Assert.IsFalse(tree.Modifiers.AutoParkUnlocked);

            state.SetRaw(3, 0, 2);
            Assert.IsTrue(tree.TryUnlock("skill_clinical_eye"));
            Assert.AreEqual(1, state.SkillPoints);
            Assert.IsTrue(tree.TryUnlock("skill_auto_park"));
            Assert.AreEqual(0, state.SkillPoints);
            Assert.IsTrue(tree.Modifiers.AutoParkUnlocked);

            Assert.IsFalse(tree.TryUnlock("skill_auto_park"));
            Assert.AreEqual(0, state.SkillPoints);
            Assert.IsFalse(tree.TryUnlock("skill_natural_tipper"));
            Assert.AreEqual(0, state.SkillPoints);
        }

        [Test]
        public void Modifiers_AggregateBonusesAcrossAllThreeBranches()
        {
            var state = new ProgressionState(_cfg);
            state.SetRaw(10, 0, 20);
            var tree = new SkillTreeState(state, _nodes);

            string[] toUnlock =
            {
                "skill_clinical_eye", "skill_auto_park", "skill_street_labia", "skill_natural_tipper",
                "skill_heavy_hand", "skill_corner_shakedown", "skill_surgeon_key", "skill_tough_to_flip",
                "skill_lead_stomach", "skill_steel_bladder", "skill_trained_liver",
                "skill_butt_hunter", "skill_light_feet", "skill_slippery_rat"
            };
            foreach (var id in toUnlock)
            {
                Assert.IsTrue(tree.TryUnlock(id), $"Should unlock {id}");
            }

            Assert.AreEqual(6, state.SkillPoints);
            Assert.AreEqual(1.25f, tree.Modifiers.TipMultiplier, 0.001f);
            Assert.AreEqual(1.25f, tree.Modifiers.MeleeDamageMultiplier, 0.001f);
            Assert.AreEqual(30f, tree.Modifiers.MaxHealthBonus, 0.001f);
            Assert.AreEqual(1.15f, tree.Modifiers.MoveSpeedMultiplier, 0.001f);
            Assert.AreEqual(0.6f, tree.Modifiers.StealthDetectionMultiplier, 0.001f);
            Assert.AreEqual(0.5f, tree.Modifiers.LossReduction, 0.001f);
            Assert.IsTrue(tree.Modifiers.AutoParkUnlocked);
            Assert.AreEqual(14, tree.UnlockedCount);
        }

        [Test]
        public void ProgressionRuntime_AutoParkUnlockEnablesDispatchAndRestoreReappliesIt()
        {
            var dispatchGo = new GameObject("Dispatch");
            var runtimeGo = new GameObject("ProgressionRuntime");
            try
            {
                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                var runtime = runtimeGo.AddComponent<ProgressionRuntime>();
                runtime.Configure(_cfg, _nodes, dispatch);
                Assert.IsFalse(dispatch.AutoParkUnlocked);

                runtime.State.SetRaw(3, 0, 2);
                Assert.IsTrue(runtime.TryUnlockSkill("skill_clinical_eye"));
                Assert.IsTrue(runtime.TryUnlockSkill("skill_auto_park"));
                Assert.IsTrue(dispatch.AutoParkUnlocked);
                Assert.IsTrue(runtime.SkillTree.Modifiers.AutoParkUnlocked);
                Assert.IsFalse(runtime.TryUnlockSkill("skill_auto_park"));

                dispatch.SetAutoParkUnlocked(false);
                runtime.RestoreProgress(3, 0, 0, new[] { "skill_clinical_eye", "skill_auto_park" });
                Assert.IsTrue(dispatch.AutoParkUnlocked);
                Assert.IsTrue(runtime.SkillTree.IsUnlocked("skill_auto_park"));
            }
            finally
            {
                Object.DestroyImmediate(runtimeGo);
                Object.DestroyImmediate(dispatchGo);
            }
        }
    }
}
