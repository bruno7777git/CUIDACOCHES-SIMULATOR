using System.Collections.Generic;
using Cuidacoches.Data.AI;
using UnityEngine;

namespace Cuidacoches.Gameplay.AI
{
    /// <summary>
    /// Applies a NpcOutfitSO onto an empty NPC canvas prefab (base model, clothing slots,
    /// material/color overrides using tracked clones, animator controller, and NpcAnimatorBridge binding).
    /// </summary>
    public class NpcOutfitApplier : MonoBehaviour
    {
        private const string DefaultVisualRootName = "VisualRoot";

        [SerializeField] private NpcOutfitSO outfit;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private bool applyOnAwake = true;

        private readonly List<Material> _runtimeMaterialClones = new();

        public NpcOutfitSO Outfit => outfit;
        public Transform VisualRoot => visualRoot;
        public int RuntimeMaterialCloneCount => _runtimeMaterialClones.Count;

        private void Awake()
        {
            if (applyOnAwake && outfit != null)
            {
                ApplyOutfit(outfit);
            }
        }

        private void OnDestroy()
        {
            DestroyMaterialClones();
        }

        public void SetVisualRoot(Transform root)
        {
            visualRoot = root;
        }

        [ContextMenu("Aplicar Outfit")]
        private void ContextApplyOutfit()
        {
            ApplyOutfit(outfit);
        }

        [ContextMenu("Limpiar Visuales")]
        private void ContextClearVisuals()
        {
            ClearVisuals();
        }

        public void ApplyOutfit(NpcOutfitSO targetOutfit = null)
        {
            if (targetOutfit != null)
            {
                outfit = targetOutfit;
            }

            ClearVisuals();

            if (outfit == null)
            {
                return;
            }

            Transform root = EnsureVisualRoot();

            GameObject baseInstance = null;
            if (outfit.baseModelPrefab != null)
            {
                baseInstance = Instantiate(outfit.baseModelPrefab, root);
                baseInstance.name = outfit.baseModelPrefab.name;
                baseInstance.transform.localPosition = Vector3.zero;
                baseInstance.transform.localRotation = Quaternion.identity;
                baseInstance.transform.localScale = Vector3.one;
            }

            Transform searchRoot = baseInstance != null ? baseInstance.transform : root;

            if (outfit.clothingSlots != null)
            {
                for (int i = 0; i < outfit.clothingSlots.Count; i++)
                {
                    ClothingSlotEntry entry = outfit.clothingSlots[i];
                    if (entry.clothingPrefab == null)
                    {
                        continue;
                    }

                    GameObject piece = Instantiate(entry.clothingPrefab, searchRoot);
                    string slotLabel = string.IsNullOrWhiteSpace(entry.slotName) ? "Slot" : entry.slotName.Trim();
                    piece.name = $"Clothing_{slotLabel}_{entry.clothingPrefab.name}";
                    piece.transform.localPosition = Vector3.zero;
                    piece.transform.localRotation = Quaternion.identity;
                    piece.transform.localScale = Vector3.one;

                    if (baseInstance != null)
                    {
                        RebindSkinnedMeshesToBase(piece, baseInstance);
                    }
                }
            }

            ApplyGlobalColorOverrides(searchRoot, outfit.globalColorOverrides);
            ApplyPartMaterialOverrides(searchRoot, outfit.partMaterialOverrides);

            Animator resolvedAnimator = searchRoot.GetComponentInChildren<Animator>(true);
            if (outfit.animatorController != null)
            {
                if (resolvedAnimator == null)
                {
                    resolvedAnimator = searchRoot.gameObject.AddComponent<Animator>();
                }

                resolvedAnimator.runtimeAnimatorController = outfit.animatorController;
                if (resolvedAnimator.isActiveAndEnabled)
                {
                    resolvedAnimator.Update(0f);
                }
            }

            NpcAnimatorBridge bridge = GetComponent<NpcAnimatorBridge>();
            if (bridge != null)
            {
                bridge.SetAnimator(resolvedAnimator);
            }
        }

        public void ClearVisuals()
        {
            DestroyMaterialClones();

            Transform targetRoot = visualRoot != null ? visualRoot : transform.Find(DefaultVisualRootName);
            if (targetRoot != null)
            {
                for (int i = targetRoot.childCount - 1; i >= 0; i--)
                {
                    Transform child = targetRoot.GetChild(i);
                    if (child == null)
                    {
                        continue;
                    }

                    if (Application.isPlaying)
                    {
                        child.SetParent(null, false);
                        Destroy(child.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(child.gameObject);
                    }
                }
            }

            NpcAnimatorBridge bridge = GetComponent<NpcAnimatorBridge>();
            if (bridge != null)
            {
                bridge.SetAnimator(null);
            }
        }

        public static void RebindSkinnedMeshesToBase(GameObject clothingObj, GameObject baseObj)
        {
            if (clothingObj == null || baseObj == null)
            {
                return;
            }

            var baseBones = new Dictionary<string, Transform>();
            foreach (Transform t in baseObj.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && !baseBones.ContainsKey(t.name))
                {
                    baseBones[t.name] = t;
                }
            }

            foreach (SkinnedMeshRenderer smr in clothingObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.bones == null || smr.bones.Length == 0)
                {
                    continue;
                }

                var newBones = new Transform[smr.bones.Length];
                bool matchedAny = false;
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    Transform b = smr.bones[i];
                    if (b != null && baseBones.TryGetValue(b.name, out Transform mapped))
                    {
                        newBones[i] = mapped;
                        matchedAny = true;
                    }
                    else
                    {
                        newBones[i] = b;
                    }
                }

                if (matchedAny)
                {
                    smr.bones = newBones;
                    if (smr.rootBone != null && baseBones.TryGetValue(smr.rootBone.name, out Transform rootMapped))
                    {
                        smr.rootBone = rootMapped;
                    }
                }
            }
        }

        public static string GetRelativePath(Transform root, Transform target)
        {
            if (target == null || root == null || target == root)
            {
                return string.Empty;
            }

            var segments = new Stack<string>();
            Transform current = target;
            while (current != null && current != root)
            {
                segments.Push(current.name);
                current = current.parent;
            }

            if (current != root)
            {
                return string.Empty;
            }

            return string.Join("/", segments);
        }

        public static Color GetMaterialColor(Material material)
        {
            if (material == null) return Color.white;
            if (material.HasProperty("_BaseColor")) return material.GetColor("_BaseColor");
            if (material.HasProperty("_Color")) return material.color;
            return Color.white;
        }

        public static void ApplyColorToMaterial(Material material, Color color)
        {
            if (material == null) return;
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            if (material.HasProperty("_Color"))
            {
                material.color = color;
            }
        }

        private Transform EnsureVisualRoot()
        {
            if (visualRoot != null)
            {
                return visualRoot;
            }

            Transform existing = transform.Find(DefaultVisualRootName);
            if (existing != null)
            {
                visualRoot = existing;
                return visualRoot;
            }

            var rootGo = new GameObject(DefaultVisualRootName);
            rootGo.transform.SetParent(transform, false);
            rootGo.transform.localPosition = Vector3.zero;
            rootGo.transform.localRotation = Quaternion.identity;
            rootGo.transform.localScale = Vector3.one;
            visualRoot = rootGo.transform;
            return visualRoot;
        }

        private void ApplyGlobalColorOverrides(Transform searchRoot, List<GlobalColorOverride> overrides)
        {
            if (overrides == null || overrides.Count == 0)
            {
                return;
            }

            var globalClones = new Dictionary<Material, Material>();
            Renderer[] renderers = searchRoot.GetComponentsInChildren<Renderer>(true);

            for (int o = 0; o < overrides.Count; o++)
            {
                GlobalColorOverride entry = overrides[o];
                if (entry.sourceMaterial == null)
                {
                    continue;
                }

                if (!globalClones.TryGetValue(entry.sourceMaterial, out Material clone))
                {
                    clone = CreateMaterialClone(entry.sourceMaterial);
                    globalClones[entry.sourceMaterial] = clone;
                }

                ApplyColorToMaterial(clone, entry.color);

                for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
                {
                    Renderer r = renderers[rIdx];
                    if (r == null)
                    {
                        continue;
                    }

                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                    {
                        if (mats[mIdx] == entry.sourceMaterial)
                        {
                            mats[mIdx] = clone;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        r.sharedMaterials = mats;
                    }
                }
            }
        }

        private void ApplyPartMaterialOverrides(Transform searchRoot, List<PartMaterialOverride> overrides)
        {
            if (overrides == null || overrides.Count == 0)
            {
                return;
            }

            for (int i = 0; i < overrides.Count; i++)
            {
                PartMaterialOverride entry = overrides[i];
                Transform target = string.IsNullOrEmpty(entry.rendererRelativePath)
                    ? searchRoot
                    : searchRoot.Find(entry.rendererRelativePath);

                if (target == null)
                {
                    continue;
                }

                Renderer r = target.GetComponent<Renderer>();
                if (r == null)
                {
                    continue;
                }

                Material[] mats = r.sharedMaterials;
                if (entry.materialIndex < 0 || entry.materialIndex >= mats.Length)
                {
                    continue;
                }

                bool changed = false;
                if (entry.overrideMaterial != null)
                {
                    mats[entry.materialIndex] = entry.overrideMaterial;
                    changed = true;
                }

                if (entry.useColorOverride && mats[entry.materialIndex] != null)
                {
                    // Always clone so per-part tint never mutates shared assets or global clones.
                    Material partClone = CreateMaterialClone(mats[entry.materialIndex]);
                    ApplyColorToMaterial(partClone, entry.color);
                    mats[entry.materialIndex] = partClone;
                    changed = true;
                }

                if (changed)
                {
                    r.sharedMaterials = mats;
                }
            }
        }

        private Material CreateMaterialClone(Material source)
        {
            var clone = new Material(source)
            {
                name = $"{source.name}_OutfitClone",
                hideFlags = HideFlags.DontSave
            };
            _runtimeMaterialClones.Add(clone);
            return clone;
        }

        private void DestroyMaterialClones()
        {
            for (int i = _runtimeMaterialClones.Count - 1; i >= 0; i--)
            {
                Material clone = _runtimeMaterialClones[i];
                if (clone == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(clone);
                }
                else
                {
                    DestroyImmediate(clone);
                }
            }

            _runtimeMaterialClones.Clear();
        }
    }
}
