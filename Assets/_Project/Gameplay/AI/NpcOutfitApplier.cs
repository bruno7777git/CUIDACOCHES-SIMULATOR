using System;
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
            if (outfit.animatorController == null)
            {
                if (resolvedAnimator != null)
                {
                    resolvedAnimator.runtimeAnimatorController = null;
                }
            }
            else
            {
                if (resolvedAnimator == null)
                {
                    if (baseInstance != null)
                    {
                        resolvedAnimator = baseInstance.AddComponent<Animator>();
                    }
                    else
                    {
                        Debug.LogWarning($"[NpcOutfitApplier] Outfit '{outfit.name}' tiene animatorController pero no tiene baseModelPrefab ni Animator en hijos; no se agrega Animator a '{root.name}'.");
                    }
                }

                if (resolvedAnimator != null)
                {
                    resolvedAnimator.runtimeAnimatorController = outfit.animatorController;
                    if (resolvedAnimator.isActiveAndEnabled)
                    {
                        resolvedAnimator.Update(0f);
                    }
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

        public static string NormalizeBoneName(string boneName)
        {
            if (string.IsNullOrEmpty(boneName))
            {
                return string.Empty;
            }

            int colonIdx = boneName.LastIndexOf(':');
            if (colonIdx >= 0 && colonIdx < boneName.Length - 1)
            {
                return boneName.Substring(colonIdx + 1);
            }

            return boneName;
        }

        public static void RebindSkinnedMeshesToBase(GameObject clothingObj, GameObject baseObj)
        {
            if (clothingObj == null || baseObj == null)
            {
                return;
            }

            Transform baseTransform = baseObj.transform;
            var realBoneLookup = new BoneLookup(baseTransform);
            var fallbackTransformLookup = new BoneLookup(baseTransform);
            Transform basePrimaryRootBone = null;

            foreach (SkinnedMeshRenderer baseSmr in baseObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (baseSmr == null)
                {
                    continue;
                }

                if (baseSmr.rootBone != null && baseSmr.rootBone.IsChildOf(baseTransform))
                {
                    realBoneLookup.Add(baseSmr.rootBone);
                    if (basePrimaryRootBone == null)
                    {
                        basePrimaryRootBone = baseSmr.rootBone;
                    }
                }

                Transform[] baseSmrBones = baseSmr.bones;
                if (baseSmrBones == null)
                {
                    continue;
                }

                for (int i = 0; i < baseSmrBones.Length; i++)
                {
                    Transform bone = baseSmrBones[i];
                    if (bone != null && bone.IsChildOf(baseTransform))
                    {
                        realBoneLookup.Add(bone);
                    }
                }
            }

            foreach (Transform t in baseObj.GetComponentsInChildren<Transform>(true))
            {
                if (t != null)
                {
                    fallbackTransformLookup.Add(t);
                }
            }

            Transform ResolveBone(Transform sourceBone)
            {
                if (sourceBone == null)
                {
                    return null;
                }

                if (realBoneLookup.TryResolve(sourceBone, out Transform realMatch))
                {
                    return realMatch;
                }

                if (fallbackTransformLookup.TryResolve(sourceBone, out Transform fallbackMatch))
                {
                    return fallbackMatch;
                }

                return null;
            }

            foreach (SkinnedMeshRenderer smr in clothingObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.bones == null || smr.bones.Length == 0)
                {
                    continue;
                }

                var newBones = new Transform[smr.bones.Length];
                bool matchedAny = false;
                Transform firstMappedBone = null;
                int unmappedCount = 0;
                List<string> unmappedSample = null;

                for (int i = 0; i < smr.bones.Length; i++)
                {
                    Transform b = smr.bones[i];
                    Transform mapped = ResolveBone(b);
                    if (mapped != null)
                    {
                        newBones[i] = mapped;
                        matchedAny = true;
                        if (firstMappedBone == null && mapped.IsChildOf(baseTransform))
                        {
                            firstMappedBone = mapped;
                        }
                    }
                    else
                    {
                        newBones[i] = b;
                        unmappedCount++;
                        unmappedSample ??= new List<string>(5);
                        if (unmappedSample.Count < 5)
                        {
                            unmappedSample.Add(b != null ? b.name : "<null>");
                        }
                    }
                }

                if (matchedAny)
                {
                    smr.bones = newBones;

                    Transform mappedRoot = ResolveBone(smr.rootBone);
                    if (mappedRoot != null && mappedRoot.IsChildOf(baseTransform))
                    {
                        smr.rootBone = mappedRoot;
                    }
                    else if (basePrimaryRootBone != null)
                    {
                        smr.rootBone = basePrimaryRootBone;
                    }
                    else if (firstMappedBone != null)
                    {
                        smr.rootBone = firstMappedBone;
                    }

                    if (unmappedCount > 0)
                    {
                        Debug.LogWarning(
                            $"[NpcOutfitApplier] '{smr.name}' en '{clothingObj.name}' dejó {unmappedCount}/{smr.bones.Length} hueso(s) sin mapear sobre '{baseObj.name}': {string.Join(", ", unmappedSample)}.");
                    }
                }
                else
                {
                    Debug.LogWarning(
                        $"[NpcOutfitApplier] '{smr.name}' en '{clothingObj.name}' no coincidió ningún hueso al rebindear sobre '{baseObj.name}'.");
                }
            }
        }

        public static Transform FindRelativePath(Transform root, string relativePath)
        {
            if (root == null)
            {
                return null;
            }

            if (string.IsNullOrEmpty(relativePath))
            {
                return root;
            }

            Transform exact = root.Find(relativePath);
            if (exact != null)
            {
                return exact;
            }

            string[] segments = relativePath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            Transform current = root;
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (segment == ".")
                {
                    continue;
                }

                if (segment == "..")
                {
                    current = current.parent;
                    if (current == null)
                    {
                        return null;
                    }
                    continue;
                }

                Transform matchedChild = null;
                for (int c = 0; c < current.childCount; c++)
                {
                    Transform child = current.GetChild(c);
                    if (string.Equals(child.name, segment, StringComparison.OrdinalIgnoreCase))
                    {
                        matchedChild = child;
                        break;
                    }
                }

                if (matchedChild == null)
                {
                    return null;
                }

                current = matchedChild;
            }

            return current;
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

                if (globalClones.TryGetValue(entry.sourceMaterial, out Material existingClone))
                {
                    ApplyColorToMaterial(existingClone, entry.color);
                    continue;
                }

                Material clone = null;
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
                            if (clone == null)
                            {
                                clone = CreateMaterialClone(entry.sourceMaterial);
                                ApplyColorToMaterial(clone, entry.color);
                                globalClones[entry.sourceMaterial] = clone;
                            }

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

            var partClones = new Dictionary<(Renderer renderer, int index), Material>();

            for (int i = 0; i < overrides.Count; i++)
            {
                PartMaterialOverride entry = overrides[i];
                Transform target = FindRelativePath(searchRoot, entry.rendererRelativePath);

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

                var key = (r, entry.materialIndex);
                bool changed = false;
                if (entry.overrideMaterial != null)
                {
                    if (partClones.TryGetValue(key, out Material oldClone))
                    {
                        DestroySingleMaterialClone(oldClone);
                        partClones.Remove(key);
                    }

                    mats[entry.materialIndex] = entry.overrideMaterial;
                    changed = true;
                }

                if (entry.useColorOverride && mats[entry.materialIndex] != null)
                {
                    if (partClones.TryGetValue(key, out Material existingClone) && existingClone != null)
                    {
                        ApplyColorToMaterial(existingClone, entry.color);
                        mats[entry.materialIndex] = existingClone;
                    }
                    else
                    {
                        // Always clone so per-part tint never mutates shared assets or global clones.
                        Material partClone = CreateMaterialClone(mats[entry.materialIndex]);
                        ApplyColorToMaterial(partClone, entry.color);
                        partClones[key] = partClone;
                        mats[entry.materialIndex] = partClone;
                    }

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

        private void DestroySingleMaterialClone(Material clone)
        {
            if (clone == null)
            {
                return;
            }

            _runtimeMaterialClones.Remove(clone);
            if (Application.isPlaying)
            {
                Destroy(clone);
            }
            else
            {
                DestroyImmediate(clone);
            }
        }

        private sealed class BoneLookup
        {
            private readonly Transform _root;
            private readonly Dictionary<string, List<Transform>> _exact = new(StringComparer.Ordinal);
            private readonly Dictionary<string, List<Transform>> _normalizedExact = new(StringComparer.Ordinal);
            private readonly Dictionary<string, List<Transform>> _normalizedIgnoreCase = new(StringComparer.OrdinalIgnoreCase);
            private readonly HashSet<Transform> _seen = new();

            public BoneLookup(Transform root)
            {
                _root = root;
            }

            public void Add(Transform bone)
            {
                if (bone == null || !_seen.Add(bone))
                {
                    return;
                }

                AddToMap(_exact, bone.name, bone);

                string normalized = NormalizeBoneName(bone.name);
                AddToMap(_normalizedExact, normalized, bone);
                AddToMap(_normalizedIgnoreCase, normalized, bone);
            }

            public bool TryResolve(Transform sourceBone, out Transform resolved)
            {
                resolved = null;
                if (sourceBone == null)
                {
                    return false;
                }

                if (_exact.TryGetValue(sourceBone.name, out List<Transform> candidates))
                {
                    resolved = DisambiguateByAncestors(sourceBone, candidates);
                    return resolved != null;
                }

                string normalized = NormalizeBoneName(sourceBone.name);
                if (_normalizedExact.TryGetValue(normalized, out candidates))
                {
                    resolved = DisambiguateByAncestors(sourceBone, candidates);
                    return resolved != null;
                }

                if (_normalizedIgnoreCase.TryGetValue(normalized, out candidates))
                {
                    resolved = DisambiguateByAncestors(sourceBone, candidates);
                    return resolved != null;
                }

                return false;
            }

            private static void AddToMap(Dictionary<string, List<Transform>> map, string key, Transform bone)
            {
                if (!map.TryGetValue(key, out List<Transform> list))
                {
                    list = new List<Transform>(1);
                    map[key] = list;
                }
                list.Add(bone);
            }

            private Transform DisambiguateByAncestors(Transform sourceBone, List<Transform> candidates)
            {
                if (candidates == null || candidates.Count == 0)
                {
                    return null;
                }

                if (candidates.Count == 1)
                {
                    return candidates[0];
                }

                Transform best = candidates[0];
                int bestNormMatches = -1;
                int bestExactMatches = -1;
                int bestDepth = int.MaxValue;

                for (int i = 0; i < candidates.Count; i++)
                {
                    Transform candidate = candidates[i];
                    int normMatches = 0;
                    int exactMatches = 0;

                    Transform srcParent = sourceBone.parent;
                    Transform candParent = candidate.parent;
                    while (srcParent != null && candParent != null)
                    {
                        string srcNorm = NormalizeBoneName(srcParent.name);
                        string candNorm = NormalizeBoneName(candParent.name);
                        if (!string.Equals(srcNorm, candNorm, StringComparison.OrdinalIgnoreCase))
                        {
                            break;
                        }

                        normMatches++;
                        if (string.Equals(srcParent.name, candParent.name, StringComparison.Ordinal))
                        {
                            exactMatches++;
                        }

                        srcParent = srcParent.parent;
                        candParent = candParent.parent;
                    }

                    int depth = GetDepthFromRoot(candidate);
                    bool isBetter = normMatches > bestNormMatches
                                    || (normMatches == bestNormMatches && exactMatches > bestExactMatches)
                                    || (normMatches == bestNormMatches && exactMatches == bestExactMatches && depth < bestDepth);

                    if (isBetter)
                    {
                        best = candidate;
                        bestNormMatches = normMatches;
                        bestExactMatches = exactMatches;
                        bestDepth = depth;
                    }
                }

                return best;
            }

            private int GetDepthFromRoot(Transform t)
            {
                int depth = 0;
                Transform cur = t;
                while (cur != null && cur != _root)
                {
                    depth++;
                    cur = cur.parent;
                }
                return depth;
            }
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
