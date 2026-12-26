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
                if (_toCleanup[i] is GameObject go && go != null)
                {
                    foreach (NpcOutfitApplier applier in go.GetComponentsInChildren<NpcOutfitApplier>(true))
                    {
                        applier.ClearVisuals();
                    }
                }
            }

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

        [Test]
        public void ApplyOutfit_PartMaterialOverride_OnNestedClothingMeshWithDistinctOverrideMaterial_DoesNotMutateSharedAssets()
        {
            CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);

            Color originalShirtColor = Color.white;
            Color originalOverrideColor = Color.green;
            Color tintedColor = Color.magenta;

            Material sharedShirtMat = CreateTestMaterial("Mat_ShirtOrig", originalShirtColor);
            Material overrideMat = CreateTestMaterial("Mat_ShirtOverride", originalOverrideColor);

            var baseTemplate = Track(new GameObject("BaseModel"));
            baseTemplate.SetActive(false);

            var shirtTemplate = Track(new GameObject("Shirt"));
            shirtTemplate.SetActive(false);
            var meshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            meshGo.name = "Mesh";
            meshGo.transform.SetParent(shirtTemplate.transform, false);
            meshGo.GetComponent<Renderer>().sharedMaterial = sharedShirtMat;

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = baseTemplate;
            outfit.clothingSlots.Add(new ClothingSlotEntry
            {
                slotName = "Torso",
                clothingPrefab = shirtTemplate
            });
            outfit.partMaterialOverrides.Add(new PartMaterialOverride
            {
                rendererRelativePath = "clothing_torso_shirt/mesh",
                materialIndex = 0,
                overrideMaterial = overrideMat,
                useColorOverride = true,
                color = tintedColor
            });

            applier.ApplyOutfit(outfit);

            Transform spawnedBase = visualRoot.GetChild(0);
            Renderer meshRenderer = spawnedBase.Find("Clothing_Torso_Shirt/Mesh").GetComponent<Renderer>();

            Assert.AreNotSame(sharedShirtMat, meshRenderer.sharedMaterial);
            Assert.AreNotSame(overrideMat, meshRenderer.sharedMaterial);
            ColorAssertAreClose(originalShirtColor, NpcOutfitApplier.GetMaterialColor(sharedShirtMat));
            ColorAssertAreClose(originalOverrideColor, NpcOutfitApplier.GetMaterialColor(overrideMat));
            ColorAssertAreClose(tintedColor, NpcOutfitApplier.GetMaterialColor(meshRenderer.sharedMaterial));
        }

        [Test]
        public void RebindSkinnedMeshesToBase_DuplicateNames_DisambiguatesByAncestorTailAndPrioritizesRealBones()
        {
            var baseRoot = Track(new GameObject("Base"));

            // Decoy transform placed earlier in hierarchy with the same name as a real bone.
            var decoyParent = new GameObject("Arm_R").transform;
            decoyParent.SetParent(baseRoot.transform, false);
            var decoyTwist = new GameObject("Twist").transform;
            decoyTwist.SetParent(decoyParent, false);

            var realRig = new GameObject("Rig").transform;
            realRig.SetParent(baseRoot.transform, false);
            var baseArmL = new GameObject("Arm_L").transform;
            baseArmL.SetParent(realRig, false);
            var baseArmLTwist = new GameObject("Twist").transform;
            baseArmLTwist.SetParent(baseArmL, false);

            var baseArmR = new GameObject("Arm_R").transform;
            baseArmR.SetParent(realRig, false);
            var baseArmRTwist = new GameObject("Twist").transform;
            baseArmRTwist.SetParent(baseArmR, false);

            var baseMeshGo = new GameObject("BaseMesh");
            baseMeshGo.transform.SetParent(baseRoot.transform, false);
            var baseSmr = baseMeshGo.AddComponent<SkinnedMeshRenderer>();
            baseSmr.bones = new[] { baseArmLTwist, baseArmRTwist };
            baseSmr.rootBone = baseArmLTwist;

            var clothRoot = Track(new GameObject("Clothing"));
            var clothArmR = new GameObject("Arm_R").transform;
            clothArmR.SetParent(clothRoot.transform, false);
            var clothArmRTwist = new GameObject("Twist").transform;
            clothArmRTwist.SetParent(clothArmR, false);

            var clothArmL = new GameObject("Arm_L").transform;
            clothArmL.SetParent(clothRoot.transform, false);
            var clothArmLTwist = new GameObject("Twist").transform;
            clothArmLTwist.SetParent(clothArmL, false);

            var clothMeshGo = new GameObject("ClothMesh");
            clothMeshGo.transform.SetParent(clothRoot.transform, false);
            var clothSmr = clothMeshGo.AddComponent<SkinnedMeshRenderer>();
            clothSmr.bones = new[] { clothArmRTwist, clothArmLTwist };
            clothSmr.rootBone = clothArmRTwist;

            NpcOutfitApplier.RebindSkinnedMeshesToBase(clothRoot, baseRoot);

            Assert.AreNotSame(decoyTwist, clothSmr.bones[0]);
            Assert.AreSame(baseArmRTwist, clothSmr.bones[0]);
            Assert.AreSame(baseArmLTwist, clothSmr.bones[1]);
            Assert.AreSame(baseArmRTwist, clothSmr.rootBone);
        }

        [Test]
        public void RebindSkinnedMeshesToBase_MixamorigPrefixAndNullRootBone_MapsBonesAndFallsBackToBasePrimaryRoot()
        {
            var baseRoot = Track(new GameObject("Base"));
            var baseHips = new GameObject("Hips").transform;
            baseHips.SetParent(baseRoot.transform, false);
            var baseSpine = new GameObject("Spine").transform;
            baseSpine.SetParent(baseHips, false);

            var baseMeshGo = new GameObject("BaseMesh");
            baseMeshGo.transform.SetParent(baseRoot.transform, false);
            var baseSmr = baseMeshGo.AddComponent<SkinnedMeshRenderer>();
            baseSmr.bones = new[] { baseHips, baseSpine };
            baseSmr.rootBone = baseHips;

            var clothRoot = Track(new GameObject("Clothing"));
            var clothHips = new GameObject("mixamorig:Hips").transform;
            clothHips.SetParent(clothRoot.transform, false);
            var clothSpine = new GameObject("mixamorig:spine").transform;
            clothSpine.SetParent(clothHips, false);

            var clothMeshGo = new GameObject("ClothMesh");
            clothMeshGo.transform.SetParent(clothRoot.transform, false);
            var clothSmr = clothMeshGo.AddComponent<SkinnedMeshRenderer>();
            clothSmr.bones = new[] { clothHips, clothSpine };
            clothSmr.rootBone = null;

            NpcOutfitApplier.RebindSkinnedMeshesToBase(clothRoot, baseRoot);

            Assert.AreEqual("Hips", NpcOutfitApplier.NormalizeBoneName("mixamorig:Hips"));
            Assert.AreSame(baseHips, clothSmr.bones[0]);
            Assert.AreSame(baseSpine, clothSmr.bones[1]);
            Assert.AreSame(baseHips, clothSmr.rootBone);
        }

        [Test]
        public void ApplyOutfit_UnusedGlobalOverrideAndRepeatedPartOverride_DoNotCreateOrphanClones()
        {
            CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);

            Material usedMat = CreateTestMaterial("Mat_Used", Color.white);
            Material unusedMat = CreateTestMaterial("Mat_Unused", Color.gray);

            var baseTemplate = Track(new GameObject("BaseModel"));
            baseTemplate.SetActive(false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(baseTemplate.transform, false);
            body.GetComponent<Renderer>().sharedMaterial = usedMat;

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = baseTemplate;
            outfit.globalColorOverrides.Add(new GlobalColorOverride
            {
                sourceMaterial = unusedMat,
                color = Color.cyan
            });
            outfit.partMaterialOverrides.Add(new PartMaterialOverride
            {
                rendererRelativePath = "Body",
                materialIndex = 0,
                useColorOverride = true,
                color = Color.red
            });
            outfit.partMaterialOverrides.Add(new PartMaterialOverride
            {
                rendererRelativePath = "Body",
                materialIndex = 0,
                useColorOverride = true,
                color = Color.green
            });

            applier.ApplyOutfit(outfit);

            Renderer bodyRenderer = visualRoot.GetChild(0).Find("Body").GetComponent<Renderer>();
            Assert.AreEqual(1, applier.RuntimeMaterialCloneCount);
            ColorAssertAreClose(Color.green, NpcOutfitApplier.GetMaterialColor(bodyRenderer.sharedMaterial));
            ColorAssertAreClose(Color.gray, NpcOutfitApplier.GetMaterialColor(unusedMat));
            ColorAssertAreClose(Color.white, NpcOutfitApplier.GetMaterialColor(usedMat));
        }

        [Test]
        public void ApplyOutfit_WithoutBaseModel_DoesNotAddOrphanAnimatorToVisualRoot()
        {
            CreateCanvas(out Transform visualRoot, out NpcOutfitApplier applier);
            var controller = Track(new AnimatorController());

            var outfit = Track(ScriptableObject.CreateInstance<NpcOutfitSO>());
            outfit.baseModelPrefab = null;
            outfit.animatorController = controller;

            applier.ApplyOutfit(outfit);

            Assert.IsNull(visualRoot.GetComponent<Animator>());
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
