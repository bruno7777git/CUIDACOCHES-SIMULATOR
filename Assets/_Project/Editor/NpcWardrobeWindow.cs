using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Cuidacoches.Editor
{
    public class NpcWardrobeWindow : EditorWindow
    {
        private const string CharactersFolder = "Assets/_Project/Art/Models/Characters";
        private const string ClothingFolder = "Assets/_Project/Art/Models/Clothing";
        private const string DefaultAnimatorPath = "Assets/_Project/Art/Animations/NPC_AnimatorController.controller";
        private const string SavePrefabsFolder = "Assets/_Project/Prefabs/NPCs";

        private static readonly string[] ClothingSlots = { "Cabeza", "Torso", "Piernas", "Pies", "Accesorios" };

        private PreviewRenderUtility _previewUtility;
        private GameObject _previewInstance;
        private readonly Dictionary<string, GameObject> _attachedClothing = new();
        private readonly Dictionary<string, int> _selectedClothingIndex = new();
        private readonly Dictionary<string, List<string>> _clothingOptions = new();

        private List<string> _baseModelPaths = new();
        private string[] _baseModelNames = Array.Empty<string>();
        private int _selectedBaseIndex;

        private readonly Dictionary<Material, Material> _originalToOverride = new();
        private readonly Dictionary<Renderer, Material[]> _originalMaterials = new();
        private readonly Dictionary<Renderer, Color[]> _colorOverrides = new();
        private readonly Dictionary<Renderer, bool[]> _colorOverrideActive = new();

        private RuntimeAnimatorController _animatorController;
        private bool _playAnimation;
        private bool _autoRotate = true;
        private float _yaw = 180f;
        private float _pitch = 10f;
        private float _distance = 3.2f;
        private Vector3 _pivotOffset = new(0f, 0.95f, 0f);

        private string _prefabName = "NPC_Custom_01";
        private Vector2 _scrollPos;
        private double _lastEditorTime;
        private float _animTime;
        private bool _showPerPartMaterials;
        private readonly Dictionary<Material, Color> _globalColors = new();
        private readonly Dictionary<Material, bool> _globalOverrideActive = new();

        [MenuItem("Cuidacoches/Vestidor NPC")]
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
                var animator = _previewInstance.GetComponentInChildren<Animator>();
                if (animator != null && animator.runtimeAnimatorController != null)
                {
                    _animTime += dt;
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
            foreach (string slot in ClothingSlots)
            {
                string path = $"{ClothingFolder}/{slot}";
                if (!AssetDatabase.IsValidFolder(path))
                {
                    Directory.CreateDirectory(path);
                }
            }
            AssetDatabase.Refresh();
        }

        private static string FriendlyName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Sin nombre";
            string s = raw.Replace(" (Instance)", "").Trim();

            string[] prefixes = { "NPC_Worker_", "NPC_", "Clothing_", "Mat_", "M_", "Prop_" };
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
            _baseModelNames = _baseModelPaths
                .Select(p => FriendlyName(Path.GetFileNameWithoutExtension(p)))
                .ToArray();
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

        private void ClearPreviewInstance()
        {
            _attachedClothing.Clear();
            _originalMaterials.Clear();
            _colorOverrides.Clear();
            _colorOverrideActive.Clear();
            _originalToOverride.Clear();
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

            if (_baseModelPaths.Count == 0 || _selectedBaseIndex >= _baseModelPaths.Count)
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
            _previewInstance.name = Path.GetFileNameWithoutExtension(assetPath);
            _previewInstance.hideFlags = HideFlags.HideAndDontSave;
            _previewInstance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            ApplyAnimatorController();
            CacheRendererMaterials();
            FramePreviewBounds();

            if (_previewUtility != null)
            {
                _previewUtility.AddSingleGO(_previewInstance);
            }

            foreach (string slot in ClothingSlots)
            {
                ApplyClothingSlot(slot);
            }
        }

        private void ApplyAnimatorController()
        {
            if (_previewInstance == null || _animatorController == null)
            {
                return;
            }

            var animator = _previewInstance.GetComponentInChildren<Animator>();
            if (animator == null)
            {
                animator = _previewInstance.AddComponent<Animator>();
            }
            animator.runtimeAnimatorController = _animatorController;
            animator.Update(0f);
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

        private void CacheRendererMaterials()
        {
            _originalMaterials.Clear();
            _colorOverrides.Clear();
            _colorOverrideActive.Clear();
            _globalColors.Clear();
            _globalOverrideActive.Clear();

            if (_previewInstance == null)
            {
                return;
            }

            foreach (var r in _previewInstance.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                _originalMaterials[r] = mats.ToArray();
                _colorOverrides[r] = mats.Select(m => GetMaterialColor(m)).ToArray();
                _colorOverrideActive[r] = new bool[mats.Length];

                foreach (var m in mats)
                {
                    if (m != null && !_globalColors.ContainsKey(m))
                    {
                        _globalColors[m] = GetMaterialColor(m);
                        _globalOverrideActive[m] = false;
                    }
                }
            }
        }

        private static Color GetMaterialColor(Material m)
        {
            if (m == null) return Color.white;
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.color;
            return Color.white;
        }

        private void ApplyClothingSlot(string slot)
        {
            if (_attachedClothing.TryGetValue(slot, out var existing) && existing != null)
            {
                DestroyImmediate(existing);
                _attachedClothing.Remove(slot);
            }

            if (_previewInstance == null || !_clothingOptions.TryGetValue(slot, out var options))
            {
                return;
            }

            int idx = _selectedClothingIndex.TryGetValue(slot, out int val) ? val : 0;
            if (idx <= 0 || idx > options.Count)
            {
                CacheRendererMaterials();
                return;
            }

            string path = options[idx - 1];
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                return;
            }

            var instance = Instantiate(asset, _previewInstance.transform);
            instance.name = $"Clothing_{slot}_{Path.GetFileNameWithoutExtension(path)}";
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            RebindSkinnedMeshesToBase(instance, _previewInstance);
            _attachedClothing[slot] = instance;
            CacheRendererMaterials();
        }

        private static void RebindSkinnedMeshesToBase(GameObject clothingObj, GameObject baseObj)
        {
            var baseBones = new Dictionary<string, Transform>();
            foreach (var t in baseObj.GetComponentsInChildren<Transform>(true))
            {
                if (!baseBones.ContainsKey(t.name))
                {
                    baseBones[t.name] = t;
                }
            }

            foreach (var smr in clothingObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.bones == null || smr.bones.Length == 0)
                {
                    continue;
                }

                var newBones = new Transform[smr.bones.Length];
                bool matchedAny = false;
                for (int i = 0; i < smr.bones.Length; i++)
                {
                    var b = smr.bones[i];
                    if (b != null && baseBones.TryGetValue(b.name, out var mapped))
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
                    if (smr.rootBone != null && baseBones.TryGetValue(smr.rootBone.name, out var rootMapped))
                    {
                        smr.rootBone = rootMapped;
                    }
                }
            }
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
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos, GUILayout.Width(360));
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
                if (newIdx != _selectedBaseIndex)
                {
                    _selectedBaseIndex = newIdx;
                    _prefabName = $"{_baseModelNames[_selectedBaseIndex]}_Custom";
                    SpawnBaseModel();
                }
            }

            _animatorController = (RuntimeAnimatorController)EditorGUILayout.ObjectField(
                "Animator", _animatorController, typeof(RuntimeAnimatorController), false);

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
            EditorGUILayout.LabelField("4. Guardar como Prefab", EditorStyles.boldLabel);
            _prefabName = EditorGUILayout.TextField("Nombre", _prefabName);
            using (new EditorGUI.DisabledScope(_previewInstance == null || string.IsNullOrWhiteSpace(_prefabName)))
            {
                if (GUILayout.Button("Guardar Prefab en NPCs", GUILayout.Height(30)))
                {
                    SaveCurrentAsPrefab();
                }
            }

            GUILayout.Space(10);
            EditorGUILayout.EndScrollView();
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
                    _globalColors[baseMat] = GetMaterialColor(baseMat);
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

                var mats = r.sharedMaterials;
                var origMats = kvp.Value;
                var colors = _colorOverrides[r];
                var active = _colorOverrideActive[r];

                EditorGUILayout.LabelField(FriendlyName(r.gameObject.name), EditorStyles.miniBoldLabel);
                EditorGUI.indentLevel++;

                for (int i = 0; i < mats.Length; i++)
                {
                    EditorGUILayout.BeginHorizontal();
                    Material newMat = (Material)EditorGUILayout.ObjectField(
                        mats[i], typeof(Material), false);
                    if (newMat != mats[i])
                    {
                        mats[i] = newMat;
                        r.sharedMaterials = mats;
                    }

                    Color newCol = EditorGUILayout.ColorField(colors[i], GUILayout.Width(55));
                    if (newCol != colors[i])
                    {
                        colors[i] = newCol;
                        active[i] = true;
                        ApplyColorOverride(r, i, newCol);
                    }

                    if (active[i] && GUILayout.Button("↺", GUILayout.Width(24)))
                    {
                        active[i] = false;
                        mats[i] = origMats[i];
                        r.sharedMaterials = mats;
                    }
                    EditorGUILayout.EndHorizontal();
                }

                EditorGUI.indentLevel--;
            }
        }

        private void ApplyGlobalColorOverride(Material baseMat, Color color)
        {
            if (!_originalToOverride.TryGetValue(baseMat, out Material clone))
            {
                clone = new Material(baseMat) { hideFlags = HideFlags.HideAndDontSave };
                _originalToOverride[baseMat] = clone;
            }

            if (clone.HasProperty("_BaseColor"))
            {
                clone.SetColor("_BaseColor", color);
            }
            if (clone.HasProperty("_Color"))
            {
                clone.color = color;
            }

            foreach (var kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null) continue;
                var origMats = kvp.Value;
                var currentMats = r.sharedMaterials;
                var colors = _colorOverrides[r];
                var active = _colorOverrideActive[r];
                bool changed = false;

                for (int i = 0; i < origMats.Length; i++)
                {
                    if (origMats[i] == baseMat)
                    {
                        currentMats[i] = clone;
                        colors[i] = color;
                        active[i] = true;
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
            Color origColor = GetMaterialColor(baseMat);
            foreach (var kvp in _originalMaterials)
            {
                Renderer r = kvp.Key;
                if (r == null) continue;
                var origMats = kvp.Value;
                var currentMats = r.sharedMaterials;
                var colors = _colorOverrides[r];
                var active = _colorOverrideActive[r];
                bool changed = false;

                for (int i = 0; i < origMats.Length; i++)
                {
                    if (origMats[i] == baseMat)
                    {
                        currentMats[i] = baseMat;
                        colors[i] = origColor;
                        active[i] = false;
                        changed = true;
                    }
                }

                if (changed)
                {
                    r.sharedMaterials = currentMats;
                }
            }
        }

        private void ApplyColorOverride(Renderer r, int matIndex, Color color)
        {
            var mats = r.sharedMaterials;
            if (matIndex < 0 || matIndex >= mats.Length || mats[matIndex] == null)
            {
                return;
            }

            Material src = mats[matIndex];
            if (!_originalToOverride.TryGetValue(src, out Material clone))
            {
                clone = new Material(src) { hideFlags = HideFlags.HideAndDontSave };
                _originalToOverride[src] = clone;
            }

            if (clone.HasProperty("_BaseColor"))
            {
                clone.SetColor("_BaseColor", color);
            }
            if (clone.HasProperty("_Color"))
            {
                clone.color = color;
            }

            mats[matIndex] = clone;
            r.sharedMaterials = mats;
        }

        private void SaveCurrentAsPrefab()
        {
            if (_previewInstance == null)
            {
                return;
            }

            if (!Directory.Exists(SavePrefabsFolder))
            {
                Directory.CreateDirectory(SavePrefabsFolder);
            }

            string targetPath = $"{SavePrefabsFolder}/{_prefabName.Trim()}.prefab";
            var tempClone = Instantiate(_previewInstance);
            tempClone.hideFlags = HideFlags.None;
            tempClone.name = _prefabName.Trim();

            foreach (var t in tempClone.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.hideFlags = HideFlags.None;
            }

            PrefabUtility.SaveAsPrefabAsset(tempClone, targetPath);
            DestroyImmediate(tempClone);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("Vestidor NPC", $"Prefab guardado en:\n{targetPath}", "OK");
        }
    }
}
