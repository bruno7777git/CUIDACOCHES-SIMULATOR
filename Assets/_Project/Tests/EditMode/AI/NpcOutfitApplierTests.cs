using System.Collections.Generic;
using Cuidacoches.Data.AI;
using Cuidacoches.Gameplay.AI;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;

namespace Cuidacoches.Tests.EditMode.AI
{
    public class NpcOutfitApplierTests
    {
        private readonly List<Object> _toCleanup = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = _toCleanup.Count - 1; i >= 0; i--)
            {
                if (_toCleanup[i] != null)
                {
                    Object.DestroyImmediate(_toCleanup[i]);
                }
            }
            _toCleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _toCleanup.Add(obj);
            return obj;
        }

        private Material CreateTestMaterial(string name, Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Unlit/Color")
                            ?? Shader.Find("Sprites/Default");
            Assert.IsNotNull(shader, "No test shader found.");

            var mat = Track(new Material(shader) { name = name });
            NpcOutfitApplier.ApplyColorToMaterial(mat, color);
            return mat;
        }

        private GameObject CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier)
        {
            var canvas = Track(new GameObject("NPC_Canvas_Empty_Test"));
            var vrGo = new GameObject("VisualRoot");
            vrGo.transform.SetParent(canvas.transform, false);
            visualRoot = vrGo.transform;

            applier = canvas.AddComponent<NpcOutfitApplier>();
            applier.SetVisualRoot(visualRoot);
            return canvas;
        }

        [Test]
        public void ApplyOutfit_InstantiatesBaseClothingAndAnimatorOnEmptyCanvas()
        {
            GameObject canvas = CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);
            var bridge = canvas.AddComponent<NpcAnimatorBridge>();

            var baseTemplate = Track(new GameObject("BaseModel_Template"));
            baseTemplate.SetActive(false);

            var clothTemplate = Track(new GameObject("Shirt_Template"));
            clothTemplate.SetActive(false);

            var controller = Track(new AnimatorController());
            controller.name = "Test_NPC_Controller";

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.outfitId = "test_01";
            outfit.displayName = "Test Outfit";
            outfit.baseModelPrefab = baseTemplate;
            outfit.animatorController = controller;
            outfit.clothingSlots.Add(new ClothingSlotEntry
            {
                slotName = "Torso",
                clothingPrefab = clothTemplate
            });

            applier.ApplyOutfit(outfit);

            Assert.AreEqual(1, visualRoot.childCount);
            Transform spawnedBase = visualRoot.GetChild(0);
            Assert.AreEqual("BaseModel_Template", spawnedBase.name);

            Transform spawnedCloth = spawnedBase.Find("Clothing_Torso_Shirt_Template");
            Assert.IsNotNull(spawnedCloth);

            Animator animator = spawnedBase.GetComponentInChildren<Animator>(true);
            Assert.IsNotNull(animator);
            Assert.AreSame(controller, animator.runtimeAnimatorController);
            Assert.AreSame(animator, bridge.CurrentAnimator);
        }

        [Test]
        public void RebindSkinnedMeshesToBase_RemapsBonesAndRootBoneByName()
        {
            var baseRoot = Track(new GameObject("Base"));
            var basePelvis = new GameObject("Pelvis").transform;
            basePelvis.SetParent(baseRoot.transform, false);
            var baseSpine = new GameObject("Spine").transform;
            baseSpine.SetParent(basePelvis, false);

            var clothRoot = Track(new GameObject("Clothing"));
            var clothPelvis = new GameObject("Pelvis").transform;
            clothPelvis.SetParent(clothRoot.transform, false);
            var clothSpine = new GameObject("Spine").transform;
            clothSpine.SetParent(clothPelvis, false);

            var smrGo = new GameObject("Mesh");
            smrGo.transform.SetParent(clothRoot.transform, false);
            var smr = smrGo.AddComponent<SkinnedMeshRenderer>();
            smr.bones = new[] { clothPelvis, clothSpine };
            smr.rootBone = clothPelvis;

            NpcOutfitApplier.RebindSkinnedMeshesToBase(clothRoot, baseRoot);

            Assert.AreSame(basePelvis, smr.bones[0]);
            Assert.AreSame(baseSpine, smr.bones[1]);
            Assert.AreSame(basePelvis, smr.rootBone);
        }

        [Test]
        public void ApplyOutfit_GlobalAndPartOverrides_DoNotMutateOriginalSharedMaterial()
        {
            CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);

            Color originalColor = Color.white;
            Color globalTint = Color.blue;
            Color partTint = Color.red;

            Material sharedMat = CreateTestMaterial("Mat_SharedFabric", originalColor);

            var baseTemplate = Track(new GameObject("BaseModel"));
            baseTemplate.SetActive(false);

            var bodyMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyMesh.name = "Body";
            bodyMesh.transform.SetParent(baseTemplate.transform, false);
            bodyMesh.GetComponent<Renderer>().sharedMaterial = sharedMat;

            var hatMesh = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hatMesh.name = "Hat";
            hatMesh.transform.SetParent(baseTemplate.transform, false);
            hatMesh.GetComponent<Renderer>().sharedMaterial = sharedMat;

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = baseTemplate;
            outfit.globalColorOverrides.Add(new GlobalColorOverride
            {
                sourceMaterial = sharedMat,
                color = globalTint
            });
            outfit.partMaterialOverrides.Add(new PartMaterialOverride
            {
                rendererRelativePath = "Hat",
                materialIndex = 0,
                useColorOverride = true,
                color = partTint
            });

            applier.ApplyOutfit(outfit);

            Transform spawnedBase = visualRoot.GetChild(0);
            Renderer bodyRenderer = spawnedBase.Find("Body").GetComponent<Renderer>();
            Renderer hatRenderer = spawnedBase.Find("Hat").GetComponent<Renderer>();

            Assert.AreNotSame(sharedMat, bodyRenderer.sharedMaterial);
            Assert.AreNotSame(sharedMat, hatRenderer.sharedMaterial);
            Assert.AreNotSame(bodyRenderer.sharedMaterial, hatRenderer.sharedMaterial);

            ColorAssertAreClose(originalColor, NpcOutfitApplier.GetMaterialColor(sharedMat));
            ColorAssertAreClose(globalTint, NpcOutfitApplier.GetMaterialColor(bodyRenderer.sharedMaterial));
            ColorAssertAreClose(partTint, NpcOutfitApplier.GetMaterialColor(hatRenderer.sharedMaterial));
        }

        [Test]
        public void ApplyOutfit_CalledTwice_IsIdempotentAndDoesNotLeakClones()
        {
            CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);

            Material sharedMat = CreateTestMaterial("Mat_Shirt", Color.white);
            var baseTemplate = Track(new GameObject("BaseModel"));
            baseTemplate.SetActive(false);
            var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            meshGo.name = "Body";
            meshGo.transform.SetParent(baseTemplate.transform, false);
            meshGo.GetComponent<Renderer>().sharedMaterial = sharedMat;

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = baseTemplate;
            outfit.globalColorOverrides.Add(new GlobalColorOverride
            {
                sourceMaterial = sharedMat,
                color = Color.green
            });

            applier.ApplyOutfit(outfit);
            int firstChildCount = visualRoot.childCount;
            int firstCloneCount = applier.RuntimeMaterialCloneCount;
            Material firstClone = visualRoot.GetChild(0).Find("Body").GetComponent<Renderer>().sharedMaterial;

            applier.ApplyOutfit(outfit);

            Assert.AreEqual(1, firstChildCount);
            Assert.AreEqual(firstChildCount, visualRoot.childCount);
            Assert.AreEqual(firstCloneCount, applier.RuntimeMaterialCloneCount);
            Assert.IsTrue(firstClone == null, "Previous material clone should have been destroyed on reapply.");
        }

        [Test]
        public void ClearVisuals_EmptiesVisualRootAndDestroysMaterialClones()
        {
            GameObject canvas = CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);
            var bridge = canvas.AddComponent<NpcAnimatorBridge>();

            Material sharedMat = CreateTestMaterial("Mat_ClearTest", Color.white);
            var baseTemplate = Track(new GameObject("BaseModel"));
            baseTemplate.SetActive(false);
            var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            meshGo.name = "Body";
            meshGo.transform.SetParent(baseTemplate.transform, false);
            meshGo.GetComponent<Renderer>().sharedMaterial = sharedMat;

            var controller = Track(new AnimatorController());
            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = baseTemplate;
            outfit.animatorController = controller;
            outfit.globalColorOverrides.Add(new GlobalColorOverride
            {
                sourceMaterial = sharedMat,
                color = Color.yellow
            });

            applier.ApplyOutfit(outfit);
            Assert.AreEqual(1, visualRoot.childCount);
            Assert.Greater(applier.RuntimeMaterialCloneCount, 0);
            Assert.IsNotNull(bridge.CurrentAnimator);

            applier.ClearVisuals();

            Assert.AreEqual(0, visualRoot.childCount);
            Assert.AreEqual(0, applier.RuntimeMaterialCloneCount);
            Assert.IsNull(bridge.CurrentAnimator);
        }

        [Test]
        public void GetRelativePath_ReturnsNestedPathAndEmptyForRootOrUnrelated()
        {
            var root = Track(new GameObject("Root")).transform;
            var child = new GameObject("Clothing_Torso_Shirt").transform;
            child.SetParent(root, false);
            var grandChild = new GameObject("Mesh").transform;
            grandChild.SetParent(child, false);
            var unrelated = Track(new GameObject("Unrelated")).transform;

            Assert.AreEqual(string.Empty, NpcOutfitApplier.GetRelativePath(root, root));
            Assert.AreEqual("Clothing_Torso_Shirt/Mesh", NpcOutfitApplier.GetRelativePath(root, grandChild));
            Assert.AreEqual(string.Empty, NpcOutfitApplier.GetRelativePath(root, unrelated));
        }

        private static void ColorAssertAreClose(Color expected, Color actual, float tolerance = 0.01f)
        {
            Assert.AreEqual(expected.r, actual.r, tolerance, $"Red mismatch: expected {expected}, got {actual}");
            Assert.AreEqual(expected.g, actual.g, tolerance, $"Green mismatch: expected {expected}, got {actual}");
            Assert.AreEqual(expected.b, actual.b, tolerance, $"Blue mismatch: expected {expected}, got {actual}");
            Assert.AreEqual(expected.a, actual.a, tolerance, $"Alpha mismatch: expected {expected}, got {actual}");
        }
    }
}
