using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cuidacoches.Data.AI;
using Cuidacoches.Gameplay.AI;
using UnityEditor;
using UnityEngine;

namespace Cuidacoches.Editor
{
    public class NpcWardrobeWindow : EditorWindow
    {
        private const string CharactersFolder = "Assets/_Project/Art/Models/Characters";
        private const string ClothingFolder = "Assets/_Project/Art/Models/Clothing";
        private const string DefaultAnimatorPath = "Assets/_Project/Art/Animations/NPC_AnimatorController.controller";
        private const string SaveOutfitsFolder = "Assets/_Project/ScriptableObjects/Outfits";

        private static readonly string[] ClothingSlots = { "Cabeza", "Torso", "Piernas", "Pies", "Accesorios" };

        private PreviewRenderUtility _previewUtility;
        private GameObject _previewInstance;
        private readonly Dictionary<string, GameObject> _attachedClothing = new();
        private readonly Dictionary<string, int> _selectedClothingIndex = new();
        private readonly Dictionary<string, List<string>> _clothingOptions = new();

        private List<string> _baseModelPaths = new();
        private string[] _baseModelNames = Array.Empty<string>();
        private int _selectedBaseIndex;

        private readonly Dictionary<Material, Material> _globalClones = new();
        private readonly Dictionary<Material, Color> _globalColors = new();
        private readonly Dictionary<Material, bool> _globalOverrideActive = new();

        private readonly Dictionary<Renderer, Material[]> _originalMaterials = new();
        private readonly Dictionary<Renderer, Material[]> _partAssignedMaterials = new();
        private readonly Dictionary<Renderer, Color[]> _colorOverrides = new();
        private readonly Dictionary<Renderer, bool[]> _partColorActive = new();
        private readonly Dictionary<(Renderer renderer, int index), Material> _partColorClones = new();

        private RuntimeAnimatorController _animatorController;
        private bool _playAnimation;
        private bool _autoRotate = true;
        private float _yaw = 180f;
        private float _pitch = 10f;
        private float _distance = 3.2f;
        private Vector3 _pivotOffset = new(0f, 0.95f, 0f);

        private NpcOutfitSO _selectedOutfit;
        private readonly List<ClothingSlotEntry> _unmanagedClothingEntries = new();
        private string _outfitLoadWarning;
        private string _outfitName = "Outfit_Custom_01";
        private string _outfitDisplayName = "Custom 01";
        private Vector2 _scrollPos;
        private double _lastEditorTime;
        private bool _showPerPartMaterials;

        [MenuItem("Cuidacoches/Vestidor NPC", priority = 20)]
        public static void ShowWindow()
        {
            var window = GetWindow<NpcWardrobeWindow>("Vestidor NPC");
            window.minSize = new Vector2(820, 520);
            window.Show();
        }

        private void OnEnable()
        {
            EnsureClothingFolders();
            _animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(DefaultAnimatorPath);
            RefreshAssets();
            InitPreview();
            SpawnBaseModel();
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += OnEditorUpdate;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            ClearPreviewInstance();
            if (_previewUtility != null)
            {
                _previewUtility.Cleanup();
                _previewUtility = null;
            }
        }

        private void OnEditorUpdate()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.1f);
            _lastEditorTime = now;

            bool needsRepaint = false;

            if (_autoRotate)
            {
                _yaw = Mathf.Repeat(_yaw + dt * 22f, 360f);
                needsRepaint = true;
            }

            if (_playAnimation && _previewInstance != null)
            {
                var animator = _previewInstance.GetComponentInChildren<Animator>(true);
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    animator.Update(dt);
                    needsRepaint = true;
                }
            }

            if (needsRepaint)
            {
                Repaint();
            }
        }

        private void InitPreview()
        {
            _previewUtility = new PreviewRenderUtility();
            _previewUtility.cameraFieldOfView = 30f;
            _previewUtility.camera.clearFlags = CameraClearFlags.Color;
            _previewUtility.camera.backgroundColor = new Color(0.16f, 0.17f, 0.2f, 1f);
            _previewUtility.camera.nearClipPlane = 0.05f;
            _previewUtility.camera.farClipPlane = 50f;

            if (_previewUtility.lights != null && _previewUtility.lights.Length > 0)
            {
                _previewUtility.lights[0].intensity = 1.4f;
                _previewUtility.lights[0].transform.rotation = Quaternion.Euler(40f, 40f, 0f);
                if (_previewUtility.lights.Length > 1)
                {
                    _previewUtility.lights[1].intensity = 0.7f;
                    _previewUtility.lights[1].transform.rotation = Quaternion.Euler(340f, 220f, 0f);
                }
            }
        }

        private static void EnsureClothingFolders()
        {
            bool created = false;
            foreach (string slot in ClothingSlots)
            {
                string path = $"{ClothingFolder}/{slot}";
                if (!AssetDatabase.IsValidFolder(path))
                {
                    Directory.CreateDirectory(path);
                    created = true;
                }
            }

            if (created)
            {
                AssetDatabase.Refresh();
            }
        }

        private static string FriendlyName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Sin nombre";
            string s = raw.Replace(" (Instance)", "").Trim();

            string[] prefixes = { "NPC_Worker_", "NPC_", "Outfit_", "Clothing_", "Mat_", "M_", "Prop_" };
            foreach (var p in prefixes)
            {
                if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase))
                {
                    s = s.Substring(p.Length);
                    break;
                }
            }

            s = s.Replace("_", " ").Trim();

            var translations = new (string en, string es)[]
            {
                ("Basic", "Básico"),
                ("Rigged", "Con esqueleto"),
                ("Skin", "Piel"),
                ("Hair", "Pelo"),
                ("Eyebrows", "Cejas"),
                ("Eyebrow", "Cejas"),
                ("Eyes", "Ojos"),
                ("Eye", "Ojo"),
                ("Ears", "Orejas"),
                ("Ear", "Oreja"),
                ("Shirt", "Remera"),
                ("TShirt", "Remera"),
                ("Hoodie", "Buzo"),
                ("Jacket", "Campera"),
                ("Pants", "Pantalón"),
                ("Shorts", "Short"),
                ("Shoes", "Zapatillas"),
                ("Shoe", "Zapatilla"),
                ("Vest", "Chaleco"),
                ("Hat", "Sombrero"),
                ("Cap", "Gorra"),
                ("Uniform", "Uniforme"),
                ("Police", "Policía"),
                ("Default", "Base"),
                ("Dark", "Oscuro"),
                ("Light", "Claro"),
                ("Blue", "Azul"),
                ("Red", "Rojo"),
                ("Green", "Verde"),
                ("Black", "Negro"),
                ("White", "Blanco"),
                ("Grey", "Gris"),
                ("Gray", "Gris"),
                ("Brown", "Marrón"),
                ("Yellow", "Amarillo"),
                ("Orange", "Naranja"),
                ("Pink", "Rosa"),
                ("Purple", "Violeta"),
                ("Fluor", "Flúor")
            };

            var words = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                foreach (var (en, es) in translations)
                {
                    if (string.Equals(words[i], en, StringComparison.OrdinalIgnoreCase))
                    {
                        words[i] = es;
                        break;
                    }
                }
            }

            s = string.Join(" ", words);
            if (s.Length > 0)
            {
                s = char.ToUpper(s[0]) + s.Substring(1);
            }
            return s;
        }

        private void RefreshAssets()
        {
            _baseModelPaths = FindModelPaths(CharactersFolder);
            RebuildBaseModelNames();
            _selectedBaseIndex = Mathf.Clamp(_selectedBaseIndex, 0, Mathf.Max(0, _baseModelPaths.Count - 1));

            _clothingOptions.Clear();
            foreach (string slot in ClothingSlots)
            {
                var paths = FindModelPaths($"{ClothingFolder}/{slot}");
                _clothingOptions[slot] = paths;
                if (!_selectedClothingIndex.ContainsKey(slot))
                {
                    _selectedClothingIndex[slot] = 0;
                }
                else
                {
                    _selectedClothingIndex[slot] = Mathf.Clamp(_selectedClothingIndex[slot], 0, paths.Count);
                }
            }
        }

        private void RebuildBaseModelNames()
        {
            _baseModelNames = _baseModelPaths
                .Select(p => FriendlyName(Path.GetFileNameWithoutExtension(p)))
                .ToArray();
        }

        private static List<string> FindModelPaths(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return new List<string>();
            }

            return Directory.GetFiles(folder, "*.*", SearchOption.TopDirectoryOnly)
                .Where(f =>
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    return ext == ".fbx" || ext == ".glb" || ext == ".prefab";
                })
                .Select(f => f.Replace("\\", "/"))
                .OrderBy(f => f)
                .ToList();
        }

        private void DestroyAllMaterialClones()
        {
            foreach (var clone in _globalClones.Values)
            {
                if (clone != null)
                {
                    DestroyImmediate(clone);
                }
            }
            _globalClones.Clear();

            foreach (var clone in _partColorClones.Values)
            {
                if (clone != null)
                {
                    DestroyImmediate(clone);
                }
            }
            _partColorClones.Clear();
        }

        private void DestroyPartClonesForHierarchy(GameObject hierarchyRoot)
        {
            if (hierarchyRoot == null)
            {
                return;
            }

            var renderers = new HashSet<Renderer>(hierarchyRoot.GetComponentsInChildren<Renderer>(true));
            var keysToRemove = _partColorClones.Keys
                .Where(k => k.renderer == null || renderers.Contains(k.renderer))
                .ToList();

            foreach (var key in keysToRemove)
            {
                if (_partColorClones.TryGetValue(key, out Material clone) && clone != null)
                {
                    DestroyImmediate(clone);
                }
                _partColorClones.Remove(key);
            }
        }

        private void ClearPreviewInstance()
        {
            DestroyAllMaterialClones();

            _attachedClothing.Clear();
            _originalMaterials.Clear();
            _partAssignedMaterials.Clear();
            _colorOverrides.Clear();
            _partColorActive.Clear();
            _globalColors.Clear();
            _globalOverrideActive.Clear();

            if (_previewInstance != null)
            {
                DestroyImmediate(_previewInstance);
                _previewInstance = null;
            }
        }

        private void SpawnBaseModel()
        {
            ClearPreviewInstance();

            if (_baseModelPaths.Count == 0 || _selectedBaseIndex < 0 || _selectedBaseIndex >= _baseModelPaths.Count)
            {
                return;
            }

            string assetPath = _baseModelPaths[_selectedBaseIndex];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                return;
            }

            _previewInstance = Instantiate(prefab);
            _previewInstance.name = prefab.name;
            _previewInstance.hideFlags = HideFlags.HideAndDontSave;
            _previewInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ApplyAnimatorController();

            foreach (string slot in ClothingSlots)
            {
                AttachClothingSlotInstance(slot);
            }

            CacheRendererMaterials(preserveExistingOverrides: false);
            FramePreviewBounds();

            if (_previewUtility != null)
            {
                _previewUtility.AddSingleGO(_previewInstance);
            }
        }

        private void ApplyAnimatorController()
        {
            if (_previewInstance == null)
            {
                return;
            }

            var animator = _previewInstance.GetComponentInChildren<Animator>(true);
            if (_animatorController == null)
            {
                if (animator != null)
                {
                    animator.runtimeAnimatorController = null;
                }
                return;
            }

            if (animator == null)
            {
                animator = _previewInstance.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = _animatorController;
            if (animator.isActiveAndEnabled)
            {
                animator.Update(0f);
            }
        }

        private void FramePreviewBounds()
        {
            if (_previewInstance == null)
            {
                return;
            }

            var renderers = _previewInstance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                _pivotOffset = new Vector3(0f, 0.95f, 0f);
                _distance = 3.2f;
                return;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            _pivotOffset = bounds.center;
            float maxExtent = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
            _distance = Mathf.Clamp(maxExtent * 2.1f, 1.5f, 8f);
        }

        private void CacheRendererMaterials(bool preserveExistingOverrides)
        {
            if (!preserveExistingOverrides)
            {
                _originalMaterials.Clear();
                _partAssignedMaterials.Clear();
                _colorOverrides.Clear();
                _partColorActive.Clear();
                _globalColors.Clear();
                _globalOverrideActive.Clear();
            }
            else
            {
                var deadRenderers = _originalMaterials.Keys.Where(r => r == null).ToList();
                foreach (var r in deadRenderers)
                {
                    _originalMaterials.Remove(r);
                    _partAssignedMaterials.Remove(r);
                    _colorOverrides.Remove(r);
                    _partColorActive.Remove(r);
                }
            }

            if (_previewInstance == null)
            {
                return;
            }

            foreach (var r in _previewInstance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                if (!_originalMaterials.ContainsKey(r))
                {
                    _originalMaterials[r] = mats.ToArray();
                    _partAssignedMaterials[r] = new Material[mats.Length];
                    _colorOverrides[r] = mats.Select(NpcOutfitApplier.GetMaterialColor).ToArray();
                    _partColorActive[r] = new bool[mats.Length];
                }

                Material[] origMats = _originalMaterials[r];
                foreach (var m in origMats)
                {
                    if (m != null && !_globalColors.ContainsKey(m))
                    {
                        _globalColors[m] = NpcOutfitApplier.GetMaterialColor(m);
                        _globalOverrideActive[m] = false;
                    }
                }
            }

            if (preserveExistingOverrides)
            {
                foreach (var kvp in _globalOverrideActive)
                {
                    if (kvp.Value && kvp.Key != null)
                    {
                        ApplyGlobalColorOverride(kvp.Key, _globalColors[kvp.Key]);
                    }
                }
            }
        }

        private void AttachClothingSlotInstance(string slot)
        {
            if (_previewInstance == null || !_clothingOptions.TryGetValue(slot, out var options))
            {
                return;
            }

            int idx = _selectedClothingIndex.TryGetValue(slot, out int val) ? val : 0;
            if (idx <= 0 || idx > options.Count)
            {
                return;
            }

            string path = options[idx - 1];
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                return;
            }

            var instance = Instantiate(asset, _previewInstance.transform);
            instance.name = $"Clothing_{slot}_{asset.name}";
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            NpcOutfitApplier.RebindSkinnedMeshesToBase(instance, _previewInstance);
            _attachedClothing[slot] = instance;
        }

        private void ApplyClothingSlot(string slot)
        {
            if (_attachedClothing.TryGetValue(slot, out var existing) && existing != null)
            {
                DestroyPartClonesForHierarchy(existing);
                DestroyImmediate(existing);
                _attachedClothing.Remove(slot);
            }

            AttachClothingSlotInstance(slot);
            CacheRendererMaterials(preserveExistingOverrides: true);
        }

        private void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();

            DrawPreviewPane();
            DrawControlsPane();

            EditorGUILayout.EndHorizontal();
        }

        private void DrawPreviewPane()
        {
            Rect previewRect = GUILayoutUtility.GetRect(360, position.height - 8, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));

            HandlePreviewInput(previewRect);

            if (Event.current.type == EventType.Repaint && _previewUtility != null)
            {
                _previewUtility.BeginPreview(previewRect, GUIStyle.none);

                Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
                Vector3 camPos = _pivotOffset + rot * new Vector3(0f, 0f, -_distance);
                _previewUtility.camera.transform.SetPositionAndRotation(camPos, rot);
                _previewUtility.camera.transform.LookAt(_pivotOffset);
                _previewUtility.camera.Render();

                Texture tex = _previewUtility.EndPreview();
                GUI.DrawTexture(previewRect, tex, ScaleMode.StretchToFill, false);
            }
        }

        private void HandlePreviewInput(Rect rect)
        {
            Event e = Event.current;
            if (!rect.Contains(e.mousePosition))
            {
                return;
            }

            if (e.type == EventType.MouseDrag && e.button == 0)
            {
                _autoRotate = false;
                _yaw += e.delta.x * 0.7f;
                _pitch = Mathf.Clamp(_pitch + e.delta.y * 0.5f, -35f, 65f);
                e.Use();
                Repaint();
            }
            else if (e.type == EventType.ScrollWheel)
            {
                _distance = Mathf.Clamp(_distance + e.delta.y * 0.15f, 1.2f, 10f);
                e.Use();
                Repaint();
            }
        }

        private void DrawControlsPane()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Width(370));
            GUILayout.Space(6);

            EditorGUILayout.LabelField("Vestidor NPC", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Actualizar carpetas"))
            {
                RefreshAssets();
                SpawnBaseModel();
            }
            if (GUILayout.Button("Centrar cámara"))
            {
                _yaw = 180f;
                _pitch = 10f;
                FramePreviewBounds();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            _autoRotate = GUILayout.Toggle(_autoRotate, "Rotar solo", "Button");
            _playAnimation = GUILayout.Toggle(_playAnimation, "Animar", "Button");
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(10);
            EditorGUILayout.LabelField("1. Modelo Base", EditorStyles.boldLabel);
            if (_baseModelNames.Length == 0)
            {
                EditorGUILayout.HelpBox($"No se encontraron modelos en {CharactersFolder}", MessageType.Warning);
            }
            else
            {
                int newIdx = EditorGUILayout.Popup("Personaje", _selectedBaseIndex, _baseModelNames);
                if (newIdx >= 0 && newIdx != _selectedBaseIndex)
                {
                    _selectedBaseIndex = newIdx;
                    _outfitLoadWarning = null;
                    _outfitName = $"Outfit_{Path.GetFileNameWithoutExtension(_baseModelPaths[_selectedBaseIndex])}";
                    _outfitDisplayName = _baseModelNames[_selectedBaseIndex];
                    SpawnBaseModel();
                }
            }

            if (!string.IsNullOrEmpty(_outfitLoadWarning))
            {
                EditorGUILayout.HelpBox(_outfitLoadWarning, MessageType.Warning);
            }

            RuntimeAnimatorController nextAnim = (RuntimeAnimatorController)EditorGUILayout.ObjectField(
                "Animator", _animatorController, typeof(RuntimeAnimatorController), false);
            if (nextAnim != _animatorController)
            {
                _animatorController = nextAnim;
                ApplyAnimatorController();
            }

            GUILayout.Space(10);
            EditorGUILayout.LabelField("2. Ropa y Accesorios (Blender)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox($"Dejá tus FBX/GLB sueltos en {ClothingFolder}/<Categoría>/ y apretá 'Actualizar carpetas'.", MessageType.Info);

            foreach (string slot in ClothingSlots)
            {
                var paths = _clothingOptions.TryGetValue(slot, out var list) ? list : new List<string>();
                var labels = new string[paths.Count + 1];
                labels[0] = "Ninguno";
                for (int i = 0; i < paths.Count; i++)
                {
                    labels[i + 1] = FriendlyName(Path.GetFileNameWithoutExtension(paths[i]));
                }

                int current = _selectedClothingIndex.TryGetValue(slot, out int c) ? c : 0;
                int next = EditorGUILayout.Popup(slot, current, labels);
                if (next != current)
                {
                    _selectedClothingIndex[slot] = next;
                    ApplyClothingSlot(slot);
                }
            }

            GUILayout.Space(10);
            EditorGUILayout.LabelField("3. Materiales y Colores", EditorStyles.boldLabel);
            DrawMaterialOverrides();

            GUILayout.Space(12);
            DrawOutfitSection();

            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
        }

        private void DrawOutfitSection()
        {
            EditorGUILayout.LabelField("4. Outfit (ScriptableObject)", EditorStyles.boldLabel);

            EditorGUILayout.BeginHorizontal();
            _selectedOutfit = (NpcOutfitSO)EditorGUILayout.ObjectField(
                "Outfit existente", _selectedOutfit, typeof(NpcOutfitSO), false);
            using (new EditorGUI.DisabledScope(_selectedOutfit == null))
            {
                if (GUILayout.Button("Cargar Outfit", GUILayout.Width(100)))
                {
                    LoadOutfitSO(_selectedOutfit);
                }
            }
            EditorGUILayout.EndHorizontal();

            _outfitName = EditorGUILayout.TextField("Nombre archivo", _outfitName);
            _outfitDisplayName = EditorGUILayout.TextField("Nombre visible", _outfitDisplayName);

            if (_unmanagedClothingEntries.Count > 0)
            {
                string unmanagedLabels = string.Join(", ", _unmanagedClothingEntries.Select(e =>
                    string.IsNullOrWhiteSpace(e.slotName) ? "<sin slot>" : e.slotName.Trim()));
                EditorGUILayout.HelpBox(
                    $"Se preservarán {_unmanagedClothingEntries.Count} entrada(s) de ropa fuera de los 5 slots fijos o duplicadas al guardar: {unmanagedLabels}.",
                    MessageType.Warning);
            }

            using (new EditorGUI.DisabledScope(_previewInstance == null || string.IsNullOrWhiteSpace(_outfitName)))
            {
                if (GUILayout.Button("Guardar Outfit (ScriptableObject)", GUILayout.Height(30)))
                {
                    SaveCurrentAsOutfitSO();
                }
            }

            GUILayout.Space(4);
            if (GUILayout.Button("Crear/Actualizar Lienzo NPC Vacío", GUILayout.Height(24)))
            {
                GameObject canvas = NpcCanvasPrefabBuilder.CreateOrUpdateCanvasPrefab();
                if (canvas != null)
                {
                    EditorGUIUtility.PingObject(canvas);
                    EditorUtility.DisplayDialog(
                        "Vestidor NPC",
                        $"Lienzo vacío actualizado en:\n{NpcCanvasPrefabBuilder.CanvasPrefabPath}",
                        "OK");
                }
            }
        }

        private void DrawMaterialOverrides()
        {
            if (_previewInstance == null)
            {
                return;
            }

            EditorGUILayout.LabelField("Colores globales (todo el personaje)", EditorStyles.miniBoldLabel);
            foreach (var baseMat in _globalColors.Keys.ToList())
            {
                if (baseMat == null)
                {
                    continue;
                }

                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(FriendlyName(baseMat.name), GUILayout.ExpandWidth(true));
                Color current = _globalColors[baseMat];
                Color next = EditorGUILayout.ColorField(current, GUILayout.Width(55));
                if (next != current)
                {
                    _globalColors[baseMat] = next;
                    _globalOverrideActive[baseMat] = true;
                    ApplyGlobalColorOverride(baseMat, next);
                }

                if (_globalOverrideActive.TryGetValue(baseMat, out bool active) && active && GUILayout.Button("↺", GUILayout.Width(24)))
                {
                    _globalOverrideActive[baseMat] = false;
                    _globalColors[baseMat] = NpcOutfitApplier.GetMaterialColor(baseMat);
                    RestoreGlobalMaterial(baseMat);
                }
                EditorGUILayout.EndHorizontal();
            }

            GUILayout.Space(6);
            _showPerPartMaterials = EditorGUILayout.Foldout(_showPerPartMaterials, "Por parte (avanzado)", true);
            if (!_showPerPartMaterials)
            {
                return;
            }

            foreach (var kvp in _originalMaterials.ToList())
            {
                Renderer r = kvp.Key;
                if (r == null)
                {
                    continue;
                }

                Material[] origMats = kvp.Value;
                Material[] assigned = _partAssignedMaterials[r];
                Color[] colors = _colorOverrides[r];
                bool[] partColorActive = _partColorActive[r];

                EditorGUILayout.LabelField(FriendlyName(r.gameObject.name), EditorStyles.miniBoldLabel);
                EditorGUI.indentLevel++;

                for (int i = 0; i < origMats.Length; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    Material displayedMat = assigned[i] != null ? assigned[i] : origMats[i];
                    Material newMat = (Material)EditorGUILayout.ObjectField(displayedMat, typeof(Material), false);
                    if (newMat != displayedMat)
                    {
                        SetPartMaterialOverride(r, i, newMat == origMats[i] ? null : newMat);
                    }

                    Color newCol = EditorGUILayout.ColorField(colors[i], GUILayout.Width(55));
                    if (newCol != colors[i])
                    {
                        colors[i] = newCol;
                        partColorActive[i] = true;
                        ApplyPartColorOverride(r, i, newCol);
                    }

                    bool hasAnyPartOverride = assigned[i] != null || partColorActive[i];
                    if (hasAnyPartOverride && GUILayout.Button("↺", GUILayout.Width(24)))
                    {
                        ResetPartOverride(r, i);
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUI.indentLevel--;
            }
        }

        private void ApplyGlobalColorOverride(Material baseMat, Color color)
        {
            if (!_globalClones.TryGetValue(baseMat, out Material clone) || clone == null)
            {
                clone = new Material(baseMat)
                {
                    name = $"{baseMat.name}_GlobalPreview",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _globalClones[baseMat] = clone;
            }

            NpcOutfitApplier.ApplyColorToMaterial(clone, color);

            foreach (var kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null) continue;
                Material[] origMats = kvp.Value;
                Material[] assigned = _partAssignedMaterials[r];
                Material[] currentMats = r.sharedMaterials;
                Color[] colors = _colorOverrides[r];
                bool[] partColorActive = _partColorActive[r];
                bool changed = false;

                for (int i = 0; i < origMats.Length; i++)
                {
                    if (origMats[i] == baseMat && assigned[i] == null && !partColorActive[i])
                    {
                        currentMats[i] = clone;
                        colors[i] = color;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = currentMats;
                }
            }
        }

        private void RestoreGlobalMaterial(Material baseMat)
        {
            if (_globalClones.TryGetValue(baseMat, out Material clone))
            {
                if (clone != null)
                {
                    DestroyImmediate(clone);
                }
                _globalClones.Remove(baseMat);
            }

            Color origColor = NpcOutfitApplier.GetMaterialColor(baseMat);
            foreach (var kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null) continue;
                Material[] origMats = kvp.Value;
                Material[] assigned = _partAssignedMaterials[r];
                Material[] currentMats = r.sharedMaterials;
                Color[] colors = _colorOverrides[r];
                bool[] partColorActive = _partColorActive[r];
                bool changed = false;

                for (int i = 0; i < origMats.Length; i++)
                {
                    if (origMats[i] == baseMat && assigned[i] == null && !partColorActive[i])
                    {
                        currentMats[i] = baseMat;
                        colors[i] = origColor;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = currentMats;
                }
            }
        }

        private void SetPartMaterialOverride(Renderer r, int matIndex, Material overrideMat)
        {
            if (r == null || !_originalMaterials.TryGetValue(r, out Material[] origMats))
            {
                return;
            }
            if (matIndex < 0 || matIndex >= origMats.Length)
            {
                return;
            }

            var key = (r, matIndex);
            if (_partColorClones.TryGetValue(key, out Material oldClone))
            {
                if (oldClone != null)
                {
                    DestroyImmediate(oldClone);
                }
                _partColorClones.Remove(key);
            }

            _partAssignedMaterials[r][matIndex] = overrideMat;
            _partColorActive[r][matIndex] = false;

            Material targetMat = GetEffectiveBaseMaterial(r, matIndex);
            Material[] mats = r.sharedMaterials;
            mats[matIndex] = targetMat;
            r.sharedMaterials = mats;
            _colorOverrides[r][matIndex] = NpcOutfitApplier.GetMaterialColor(targetMat);
        }

        private void ApplyPartColorOverride(Renderer r, int matIndex, Color color)
        {
            if (r == null || !_originalMaterials.TryGetValue(r, out Material[] origMats))
            {
                return;
            }
            if (matIndex < 0 || matIndex >= origMats.Length)
            {
                return;
            }

            Material source = GetEffectiveBaseMaterial(r, matIndex);
            if (source == null)
            {
                return;
            }

            var key = (r, matIndex);
            if (!_partColorClones.TryGetValue(key, out Material clone) || clone == null)
            {
                clone = new Material(source)
                {
                    name = $"{source.name}_PartPreview",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _partColorClones[key] = clone;
            }
            else if (clone.shader != source.shader)
            {
                DestroyImmediate(clone);
                clone = new Material(source)
                {
                    name = $"{source.name}_PartPreview",
                    hideFlags = HideFlags.HideAndDontSave
                };
                _partColorClones[key] = clone;
            }

            NpcOutfitApplier.ApplyColorToMaterial(clone, color);

            Material[] mats = r.sharedMaterials;
            mats[matIndex] = clone;
            r.sharedMaterials = mats;
        }

        private void ResetPartOverride(Renderer r, int matIndex)
        {
            if (r == null || !_originalMaterials.TryGetValue(r, out Material[] origMats))
            {
                return;
            }
            if (matIndex < 0 || matIndex >= origMats.Length)
            {
                return;
            }

            var key = (r, matIndex);
            if (_partColorClones.TryGetValue(key, out Material clone))
            {
                if (clone != null)
                {
                    DestroyImmediate(clone);
                }
                _partColorClones.Remove(key);
            }

            _partAssignedMaterials[r][matIndex] = null;
            _partColorActive[r][matIndex] = false;

            Material fallback = GetEffectiveBaseMaterial(r, matIndex);
            Material[] mats = r.sharedMaterials;
            mats[matIndex] = fallback;
            r.sharedMaterials = mats;
            _colorOverrides[r][matIndex] = NpcOutfitApplier.GetMaterialColor(fallback);
        }

        private Material GetEffectiveBaseMaterial(Renderer r, int matIndex)
        {
            Material assigned = _partAssignedMaterials[r][matIndex];
            if (assigned != null)
            {
                return assigned;
            }

            Material orig = _originalMaterials[r][matIndex];
            if (orig != null &&
                _globalOverrideActive.TryGetValue(orig, out bool isGlobalActive) &&
                isGlobalActive &&
                _globalClones.TryGetValue(orig, out Material globalClone) &&
                globalClone != null)
            {
                return globalClone;
            }

            return orig;
        }

        private void LoadOutfitSO(NpcOutfitSO outfit)
        {
            if (outfit == null)
            {
                return;
            }

            RefreshAssets();

            _unmanagedClothingEntries.Clear();
            _outfitLoadWarning = null;
            _outfitName = outfit.name;
            _outfitDisplayName = string.IsNullOrWhiteSpace(outfit.displayName) ? FriendlyName(outfit.name) : outfit.displayName;
            _animatorController = outfit.animatorController;

            foreach (string slot in ClothingSlots)
            {
                _selectedClothingIndex[slot] = 0;
            }

            if (outfit.clothingSlots != null)
            {
                var seenManagedSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ClothingSlotEntry entry in outfit.clothingSlots)
                {
                    string matchedSlot = string.IsNullOrWhiteSpace(entry.slotName)
                        ? null
                        : ClothingSlots.FirstOrDefault(
                            s => string.Equals(s, entry.slotName.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (matchedSlot == null || !seenManagedSlots.Add(matchedSlot))
                    {
                        _unmanagedClothingEntries.Add(entry);
                        continue;
                    }

                    if (entry.clothingPrefab == null)
                    {
                        continue;
                    }

                    string clothPath = AssetDatabase.GetAssetPath(entry.clothingPrefab).Replace("\\", "/");
                    if (string.IsNullOrEmpty(clothPath))
                    {
                        _unmanagedClothingEntries.Add(entry);
                        continue;
                    }

                    List<string> options = _clothingOptions[matchedSlot];
                    int idx = options.FindIndex(p => string.Equals(p, clothPath, StringComparison.OrdinalIgnoreCase));
                    if (idx < 0)
                    {
                        options.Add(clothPath);
                        idx = options.Count - 1;
                    }
                    _selectedClothingIndex[matchedSlot] = idx + 1;
                }
            }

            if (outfit.baseModelPrefab == null)
            {
                _selectedBaseIndex = -1;
                ClearPreviewInstance();
                _outfitLoadWarning = $"El outfit '{outfit.name}' no tiene 'baseModelPrefab' asignado. Seleccioná un modelo base o verificá la referencia.";
                Debug.LogWarning($"[NpcWardrobeWindow] {_outfitLoadWarning}");
                Repaint();
                return;
            }

            string basePath = AssetDatabase.GetAssetPath(outfit.baseModelPrefab).Replace("\\", "/");
            if (string.IsNullOrEmpty(basePath))
            {
                _selectedBaseIndex = -1;
                ClearPreviewInstance();
                _outfitLoadWarning = $"El 'baseModelPrefab' del outfit '{outfit.name}' no tiene una ruta de asset válida.";
                Debug.LogWarning($"[NpcWardrobeWindow] {_outfitLoadWarning}");
                Repaint();
                return;
            }

            int baseIdx = _baseModelPaths.FindIndex(p => string.Equals(p, basePath, StringComparison.OrdinalIgnoreCase));
            if (baseIdx < 0)
            {
                _baseModelPaths.Add(basePath);
                RebuildBaseModelNames();
                baseIdx = _baseModelPaths.Count - 1;
            }
            _selectedBaseIndex = baseIdx;

            SpawnBaseModel();

            if (_previewInstance == null)
            {
                return;
            }

            if (outfit.globalColorOverrides != null)
            {
                foreach (GlobalColorOverride entry in outfit.globalColorOverrides)
                {
                    if (entry.sourceMaterial == null)
                    {
                        continue;
                    }

                    _globalColors[entry.sourceMaterial] = entry.color;
                    _globalOverrideActive[entry.sourceMaterial] = true;
                    ApplyGlobalColorOverride(entry.sourceMaterial, entry.color);
                }
            }

            if (outfit.partMaterialOverrides != null)
            {
                foreach (PartMaterialOverride entry in outfit.partMaterialOverrides)
                {
                    Transform target = NpcOutfitApplier.FindRelativePath(_previewInstance.transform, entry.rendererRelativePath);
                    if (target == null)
                    {
                        continue;
                    }

                    Renderer r = target.GetComponent<Renderer>();
                    if (r == null || !_originalMaterials.TryGetValue(r, out Material[] origMats))
                    {
                        continue;
                    }

                    if (entry.materialIndex < 0 || entry.materialIndex >= origMats.Length)
                    {
                        continue;
                    }

                    if (entry.overrideMaterial != null)
                    {
                        SetPartMaterialOverride(r, entry.materialIndex, entry.overrideMaterial);
                    }

                    if (entry.useColorOverride)
                    {
                        _colorOverrides[r][entry.materialIndex] = entry.color;
                        _partColorActive[r][entry.materialIndex] = true;
                        ApplyPartColorOverride(r, entry.materialIndex, entry.color);
                    }
                }
            }

            FramePreviewBounds();
            Repaint();
        }

        private static bool IsPersistentSavableMaterial(Material mat)
        {
            return mat != null
                   && EditorUtility.IsPersistent(mat)
                   && (mat.hideFlags & HideFlags.DontSave) == 0;
        }

        private void SaveCurrentAsOutfitSO()
        {
            if (_previewInstance == null)
            {
                return;
            }

            string safeName = SanitizeFileName(_outfitName);
            if (string.IsNullOrWhiteSpace(safeName))
            {
                EditorUtility.DisplayDialog("Vestidor NPC", "Ingresá un nombre válido para el Outfit.", "OK");
                return;
            }

            string targetPath = $"{SaveOutfitsFolder}/{safeName}.asset";
            NpcOutfitSO outfit = null;

            if (_selectedOutfit != null &&
                string.Equals(safeName, _selectedOutfit.name, StringComparison.OrdinalIgnoreCase))
            {
                string selectedPath = AssetDatabase.GetAssetPath(_selectedOutfit);
                if (!string.IsNullOrEmpty(selectedPath))
                {
                    targetPath = selectedPath;
                    outfit = _selectedOutfit;
                }
            }

            if (outfit == null)
            {
                if (!Directory.Exists(SaveOutfitsFolder))
                {
                    Directory.CreateDirectory(SaveOutfitsFolder);
                    AssetDatabase.Refresh();
                }

                outfit = AssetDatabase.LoadAssetAtPath<NpcOutfitSO>(targetPath);
            }

            if (outfit == null)
            {
                outfit = CreateInstance<NpcOutfitSO>();
                AssetDatabase.CreateAsset(outfit, targetPath);
            }
            else
            {
                Undo.RecordObject(outfit, "Guardar Outfit NPC");
            }

            outfit.outfitId = safeName;
            outfit.displayName = string.IsNullOrWhiteSpace(_outfitDisplayName) ? FriendlyName(safeName) : _outfitDisplayName.Trim();
            outfit.baseModelPrefab = (_selectedBaseIndex >= 0 && _selectedBaseIndex < _baseModelPaths.Count)
                ? AssetDatabase.LoadAssetAtPath<GameObject>(_baseModelPaths[_selectedBaseIndex])
                : null;
            outfit.animatorController = _animatorController;

            outfit.clothingSlots = new List<ClothingSlotEntry>();
            foreach (string slot in ClothingSlots)
            {
                if (!_clothingOptions.TryGetValue(slot, out var options))
                {
                    continue;
                }

                int idx = _selectedClothingIndex.TryGetValue(slot, out int val) ? val : 0;
                if (idx <= 0 || idx > options.Count)
                {
                    continue;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(options[idx - 1]);
                if (prefab != null)
                {
                    outfit.clothingSlots.Add(new ClothingSlotEntry
                    {
                        slotName = slot,
                        clothingPrefab = prefab
                    });
                }
            }

            if (_unmanagedClothingEntries.Count > 0)
            {
                outfit.clothingSlots.AddRange(_unmanagedClothingEntries);
            }

            var activeOriginalMaterials = new HashSet<Material>();
            foreach (var kvp in _originalMaterials)
            {
                if (kvp.Key == null || kvp.Value == null)
                {
                    continue;
                }

                for (int i = 0; i < kvp.Value.Length; i++)
                {
                    if (kvp.Value[i] != null)
                    {
                        activeOriginalMaterials.Add(kvp.Value[i]);
                    }
                }
            }

            outfit.globalColorOverrides = new List<GlobalColorOverride>();
            int skippedNonPersistentMats = 0;
            foreach (var kvp in _globalOverrideActive)
            {
                if (!kvp.Value || kvp.Key == null || !activeOriginalMaterials.Contains(kvp.Key))
                {
                    continue;
                }

                if (!IsPersistentSavableMaterial(kvp.Key))
                {
                    skippedNonPersistentMats++;
                    Debug.LogWarning($"[NpcWardrobeWindow] Material global no persistente omitido al guardar '{safeName}': '{kvp.Key.name}'.");
                    continue;
                }

                outfit.globalColorOverrides.Add(new GlobalColorOverride
                {
                    sourceMaterial = kvp.Key,
                    color = _globalColors[kvp.Key]
                });
            }

            outfit.partMaterialOverrides = new List<PartMaterialOverride>();
            var seenRelativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var duplicateRelativePaths = new List<string>();
            foreach (var kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null)
                {
                    continue;
                }

                string relPath = NpcOutfitApplier.GetRelativePath(_previewInstance.transform, r.transform);
                if (!seenRelativePaths.Add(relPath))
                {
                    string displayRelPath = string.IsNullOrEmpty(relPath) ? "<root>" : relPath;
                    if (!duplicateRelativePaths.Contains(displayRelPath))
                    {
                        duplicateRelativePaths.Add(displayRelPath);
                    }
                }

                Material[] origMats = kvp.Value;
                Material[] assigned = _partAssignedMaterials[r];
                Color[] colors = _colorOverrides[r];
                bool[] partColorActive = _partColorActive[r];

                for (int i = 0; i < origMats.Length; i++)
                {
                    bool hasRawMatOverride = assigned[i] != null && assigned[i] != origMats[i];
                    bool hasMatOverride = hasRawMatOverride && IsPersistentSavableMaterial(assigned[i]);
                    if (hasRawMatOverride && !hasMatOverride)
                    {
                        skippedNonPersistentMats++;
                        Debug.LogWarning($"[NpcWardrobeWindow] Material por parte no persistente omitido al guardar '{safeName}' en '{relPath}'[{i}]: '{assigned[i].name}'.");
                    }

                    bool hasColorOverride = partColorActive[i];
                    if (!hasMatOverride && !hasColorOverride)
                    {
                        continue;
                    }

                    outfit.partMaterialOverrides.Add(new PartMaterialOverride
                    {
                        rendererRelativePath = relPath,
                        materialIndex = i,
                        overrideMaterial = hasMatOverride ? assigned[i] : null,
                        useColorOverride = hasColorOverride,
                        color = hasColorOverride ? colors[i] : Color.white
                    });
                }
            }

            if (duplicateRelativePaths.Count > 0)
            {
                Debug.LogWarning(
                    $"[NpcWardrobeWindow] Rutas relativas de renderer duplicadas en '{safeName}': {string.Join(", ", duplicateRelativePaths)}. Los overrides por parte podrían aplicarse al primer renderer coincidente.");
            }

            EditorUtility.SetDirty(outfit);
            AssetDatabase.SaveAssetIfDirty(outfit);

            _selectedOutfit = outfit;
            EditorGUIUtility.PingObject(outfit);

            string summary = $"Outfit guardado en:\n{targetPath}";
            if (duplicateRelativePaths.Count > 0)
            {
                summary += $"\n\nAviso: rutas relativas duplicadas detectadas ({string.Join(", ", duplicateRelativePaths)}).";
            }
            if (skippedNonPersistentMats > 0)
            {
                summary += $"\n\nAviso: se omitieron {skippedNonPersistentMats} material(es) no persistente(s).";
            }

            EditorUtility.DisplayDialog("Vestidor NPC", summary, "OK");
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            string trimmed = raw.Trim();
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                trimmed = trimmed.Replace(invalid, '_');
            }
            return trimmed;
        }
    }
}
