#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Aplicador idempotente de pulido visual, iluminación, materiales, audio y rendimiento
    /// para la Primera Cuadra Jugable (cuadra_1) en Neighborhood_01.unity.
    /// Preserva todos los sistemas existentes y prefabs del usuario.
    /// </summary>
    public static class Cuadra1PolishApplier
    {
        private const string ScenePath = "Assets/_Project/Scenes/Neighborhood_01.unity";
        private const string TexDir = "Assets/_Project/Art/Textures/Cuadra1Polish";
        private const string MatDir = "Assets/_Project/Art/Materials/Cuadra1Polish";
        private const string ProfileDir = "Assets/_Project/Art/Profiles";
        private const string Hito21MatDir = "Assets/_Project/Art/Materials/Hito21";
        private const string PolishRootName = "Cuadra1_Polish_Root";

        private const float RoadTopY = 0.015f;
        private const float SidewalkTopY = 0.16f;

        [MenuItem("Cuidacoches/Debug y Capturas/Reaplicar Pulido Cuadra 1", priority = 110)]
        public static void ApplyFromMenu()
        {
            ApplyToOpenScene();
        }

        public static void ApplyFromBatch()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            string summary = ApplyToOpenScene();
            Debug.Log($"[Cuadra1PolishApplier] {summary}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static string ApplyToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";

            EnsureFolder(TexDir);
            EnsureFolder(MatDir);
            EnsureFolder(ProfileDir);

            // 1. Generar texturas procedurales estilizadas (asfalto, baldosas porteñas, cordón, pizarra, volantes, cartón, alcantarilla)
            Texture2D texAsphalt = GenerateAndLoadTexture($"{TexDir}/Tex_Asphalt_Croto.png", 256, DrawAsphaltTexture, wrapRepeat: true);
            Texture2D texSidewalk = GenerateAndLoadTexture($"{TexDir}/Tex_Sidewalk_Baldosas.png", 256, DrawSidewalkBaldosasTexture, wrapRepeat: true);
            Texture2D texCurb = GenerateAndLoadTexture($"{TexDir}/Tex_Curb_Concrete.png", 128, DrawCurbConcreteTexture, wrapRepeat: true);
            Texture2D texChalk = GenerateAndLoadTexture($"{TexDir}/Tex_Cafe_Chalkboard.png", 256, DrawCafeChalkboardTexture, wrapRepeat: false);
            Texture2D texCardboard = GenerateAndLoadTexture($"{TexDir}/Tex_Cardboard_Box.png", 128, DrawCardboardTexture, wrapRepeat: false);
            Texture2D texGrate = GenerateAndLoadTexture($"{TexDir}/Tex_Sewer_Grate.png", 128, DrawSewerGrateTexture, wrapRepeat: false);
            Texture2D texFlyer = GenerateAndLoadTexture($"{TexDir}/Tex_Street_Flyer.png", 128, DrawStreetFlyerTexture, wrapRepeat: false);
            Texture2D texOilSoft = GenerateAndLoadTexture($"{TexDir}/Tex_OilStain_Soft.png", 128, DrawSoftOilStainTexture, wrapRepeat: false);

            // 2. Enriquecer materiales existentes de calle/vereda/cordón con texturas sutiles (sin romper prefabs del usuario)
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_H21_Asphalt.mat", texAsphalt, new Vector2(8f, 8f), new Color(0.24f, 0.25f, 0.28f), 0.14f);
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_H21_Sidewalk.mat", texSidewalk, new Vector2(10f, 16f), new Color(0.76f, 0.75f, 0.72f), 0.12f);
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_H21_Curb_Gray.mat", texCurb, new Vector2(6f, 1f), new Color(0.72f, 0.71f, 0.69f), 0.12f);
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_H21_Curb_Red.mat", texCurb, new Vector2(4f, 1f), new Color(0.84f, 0.24f, 0.22f), 0.16f);
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_H21_Curb_Yellow.mat", texCurb, new Vector2(6f, 1f), new Color(0.92f, 0.74f, 0.18f), 0.16f);
            ApplyTextureToExistingMat($"{Hito21MatDir}/Mat_Param_Chalkboard.mat", texChalk, Vector2.one, Color.white, 0.08f);

            // Suavizar brillo plástico de hojas y troncos
            TuneMaterialSmoothness($"{Hito21MatDir}/Mat_H24_LeafUrbano.mat", new Color(0.23f, 0.48f, 0.24f), 0.04f);
            TuneMaterialSmoothness($"{Hito21MatDir}/Mat_H24_LeafLight.mat", new Color(0.32f, 0.56f, 0.27f), 0.04f);
            TuneMaterialSmoothness($"{Hito21MatDir}/Mat_H24_TreeTrunk.mat", new Color(0.36f, 0.25f, 0.16f), 0.05f);

            // 3. Configurar Skybox procedural propio + Volumen de Post-Procesado URP + Cámara + Sol
            SetupAtmosphereAndPostProcessing();

            // 4. Reemplazar raíz de pulido local de Cuadra 1 (100% idempotente)
            var existingPolish = GameObject.Find(PolishRootName);
            if (existingPolish != null) UnityEngine.Object.DestroyImmediate(existingPolish);
            var polishRoot = new GameObject(PolishRootName);

            // 5. Arreglar carteles flotantes/magenta en Cuadra 1 y entorno visible
            int signsFixed = FixFloatingSigns(polishRoot);

            // 6. Mejorar árboles de Cuadra 1 (copas low-poly orgánicas en vez de esferas brillantes)
            int treesUpgraded = UpgradeCuadra1Trees(polishRoot);

            // 7. Agregar faroles cálidos nocturnos en Cuadra 1 (controlados por TimeOfDaySystem)
            int lampLights = AddCuadra1StreetLampLights(polishRoot);

            // 8. Vestido urbano croto/argentino grounded en Cuadra 1 (sillas café, cajas, cajones, alcantarillas, parches, volantes)
            int dressingItems = BuildCuadra1CrotoDressing(polishRoot, texAsphalt, texCardboard, texGrate, texFlyer, texOilSoft);

            // 9. Habilitar audio procedural y ajustar CharacterController del jugador
            ConfigureAudioAndPlayer();

            // 9b. Última pasada de pulido de fachadas e integración visual local a Cuadra 1
            Cuadra1FinalPolishPass.ApplyStage1Facades();
            Cuadra1FinalPolishPass.ApplyStage2Integration();

            // 10. Marcar geometría estática de Cuadra 1 y mapa para Static Batching
            int staticMarked = MarkStaticEnvironment();

            // 11. Aplicar iluminación inicial de mañana (10:30) para que la escena guarde con atmósfera coherente
            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            if (tod != null)
            {
                var ensure = typeof(TimeOfDaySystem).GetMethod("EnsureClock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                ensure?.Invoke(tod, null);
                tod.Clock?.SetTime(1, 10.5f);
                tod.ApplyCurrentAtmosphere();
            }

            AssetDatabase.SaveAssets();
            return $"OK | signsFixed={signsFixed} | trees={treesUpgraded} | lampLights={lampLights} | dressing={dressingItems} | staticMarked={staticMarked}";
        }

        // =========================================================================
        // 1. Atmósfera, Skybox, Global Volume URP y Cámara
        // =========================================================================
        private static void SetupAtmosphereAndPostProcessing()
        {
            // Skybox procedural dedicado
            string skyPath = $"{MatDir}/Mat_UrbanSkybox.mat";
            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (skyMat == null)
            {
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    skyMat = new Material(skyShader);
                    skyMat.SetFloat("_SunSize", 0.035f);
                    skyMat.SetFloat("_SunSizeConvergence", 6f);
                    skyMat.SetFloat("_AtmosphereThickness", 1.0f);
                    skyMat.SetColor("_SkyTint", new Color(0.48f, 0.56f, 0.66f));
                    skyMat.SetColor("_GroundColor", new Color(0.32f, 0.30f, 0.28f));
                    skyMat.SetFloat("_Exposure", 1.15f);
                    AssetDatabase.CreateAsset(skyMat, skyPath);
                }
            }
            if (skyMat != null)
            {
                RenderSettings.skybox = skyMat;
            }

            // Global Volume Profile con ACES + Color Grading sutil + Bloom + SplitToning + Vignette
            string profilePath = $"{ProfileDir}/Cuadra1_VolumeProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            profile.components.Clear();

            var tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.ACES);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.postExposure.Override(0.10f);
            colorAdj.contrast.Override(8f);
            colorAdj.saturation.Override(7f);
            colorAdj.colorFilter.Override(new Color(1.0f, 0.99f, 0.96f, 1f));

            var splitToning = profile.Add<SplitToning>(true);
            splitToning.shadows.Override(new Color(0.45f, 0.49f, 0.56f, 1f));
            splitToning.highlights.Override(new Color(0.55f, 0.51f, 0.46f, 1f));
            splitToning.balance.Override(-10f);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.62f);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            vignette.smoothness.Override(0.44f);
            vignette.color.Override(new Color(0.06f, 0.07f, 0.10f, 1f));

            EditorUtility.SetDirty(profile);

            // Global Volume en escena
            var volGo = GameObject.Find("GlobalVolume_Atmosphere");
            if (volGo == null) volGo = new GameObject("GlobalVolume_Atmosphere");
            var vol = volGo.GetComponent<Volume>() ?? volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            vol.sharedProfile = profile;

            // Main Camera: habilitar Post-Processing + FXAA + FOV equilibrado
            var cam = Camera.main;
            if (cam != null)
            {
                cam.fieldOfView = 66f;
                cam.nearClipPlane = 0.12f;
                cam.farClipPlane = 420f;
                cam.allowHDR = true;
                cam.allowMSAA = true;
                var ucd = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                ucd.renderPostProcessing = true;
                ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
                EditorUtility.SetDirty(cam);
                EditorUtility.SetDirty(ucd);
            }

            // Directional Light: sombras limpias
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.78f;
                    l.shadowBias = 0.04f;
                    l.shadowNormalBias = 0.30f;
                    RenderSettings.sun = l;
                    EditorUtility.SetDirty(l);
                    break;
                }
            }
        }

        // =========================================================================
        // 2. Carteles flotantes / magenta -> carteles de chapa montados en fachada
        // =========================================================================
        private static int FixFloatingSigns(GameObject polishRoot)
        {
            int fixedCount = 0;
            Material matSignBoard = GetOrCreateSimpleMat("Mat_CrotoSignBack", new Color(0.14f, 0.15f, 0.17f), 0.20f);
            Material matSignTrim = GetOrCreateSimpleMat("Mat_CrotoSignTrim", new Color(0.45f, 0.36f, 0.24f), 0.15f);

            var allTm = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include);
            foreach (var tm in allTm)
            {
                if (tm == null) continue;
                string n = tm.gameObject.name;

                if (n == "Sign_CafeteriaUrbana")
                {
                    // Montar prolijo sobre la fachada de Cafetería Urbana (z ~ 21.4, x ~ -42.15), sin chocar con el árbol
                    tm.text = "CAFETERIA";
                    tm.characterSize = 0.055f;
                    tm.fontSize = 56;
                    tm.fontStyle = FontStyle.Bold;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.color = new Color(0.98f, 0.90f, 0.70f, 1f);
                    tm.transform.position = new Vector3(-41.92f, 3.68f, 21.40f);
                    tm.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    ApplyDepthTestedTextMaterial(tm);
                    CreateSignBacking(polishRoot, "SignBack_Cafeteria", new Vector3(-42.02f, 3.68f, 21.40f), new Vector3(0.10f, 0.62f, 3.10f), matSignBoard, matSignTrim);
                    fixedCount++;
                }
                else if (n == "Sign_Contacto")
                {
                    // Montar prolijo sobre la fachada de Contacto Esquina (z ~ 37.7, x ~ -42.0)
                    tm.text = "CONTACTO";
                    tm.characterSize = 0.052f;
                    tm.fontSize = 56;
                    tm.fontStyle = FontStyle.Bold;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.color = new Color(0.96f, 0.76f, 0.26f, 1f);
                    tm.transform.position = new Vector3(-41.92f, 3.55f, 37.70f);
                    tm.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    ApplyDepthTestedTextMaterial(tm);
                    CreateSignBacking(polishRoot, "SignBack_Contacto", new Vector3(-42.02f, 3.55f, 37.70f), new Vector3(0.10f, 0.56f, 2.85f), matSignBoard, matSignTrim);
                    fixedCount++;
                }
                else if (n == "Sign_Peligroso" || n == "Sign_Ricos" || n == "Sign_Feria" || n == "Sign_Estadio")
                {
                    // Reducir carteles gigantes magenta flotantes que arruinaban el horizonte desde Cuadra 1
                    tm.characterSize = 0.055f;
                    tm.color = new Color(0.94f, 0.90f, 0.80f, 0.90f);
                    ApplyDepthTestedTextMaterial(tm);
                    fixedCount++;
                }
            }
            return fixedCount;
        }

        private static void ApplyDepthTestedTextMaterial(TextMesh tm)
        {
            var shader = Shader.Find("Cuidacoches/WorldTextDepthTested");
            var mr = tm.GetComponent<MeshRenderer>();
            if (shader == null || mr == null || tm.font == null) return;

            string matPath = $"{MatDir}/Mat_WorldText_{tm.font.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.mainTexture = tm.font.material != null ? tm.font.material.mainTexture : null;
                mat.color = Color.white;
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
                if (tm.font.material != null) mat.mainTexture = tm.font.material.mainTexture;
                EditorUtility.SetDirty(mat);
            }
            mr.sharedMaterial = mat;
        }

        private static void CreateSignBacking(GameObject parent, string name, Vector3 pos, Vector3 size, Material bodyMat, Material trimMat)
        {
            var board = CreateBox(parent, name, pos, size, bodyMat, collider: false);
            CreateBox(board, name + "_TopTrim", pos + Vector3.up * (size.y * 0.5f + 0.03f), new Vector3(size.x + 0.04f, 0.06f, size.z + 0.08f), trimMat, collider: false);
            CreateBox(board, name + "_BotTrim", pos - Vector3.up * (size.y * 0.5f + 0.03f), new Vector3(size.x + 0.04f, 0.06f, size.z + 0.08f), trimMat, collider: false);
        }

        // =========================================================================
        // 3. Árboles low-poly orgánicos en Cuadra 1
        // =========================================================================
        private static int UpgradeCuadra1Trees(GameObject polishRoot)
        {
            int upgraded = 0;
            Material matTrunk = AssetDatabase.LoadAssetAtPath<Material>($"{Hito21MatDir}/Mat_H24_TreeTrunk.mat");
            Material matLeaf1 = AssetDatabase.LoadAssetAtPath<Material>($"{Hito21MatDir}/Mat_H24_LeafUrbano.mat");
            Material matLeaf2 = AssetDatabase.LoadAssetAtPath<Material>($"{Hito21MatDir}/Mat_H24_LeafLight.mat");
            Material matLeafDeep = GetOrCreateSimpleMat("Mat_Cuadra1_LeafDeep", new Color(0.16f, 0.36f, 0.18f), 0.04f);

            string[] targetTrees = { "Tree_UrbE_0", "Tree_UrbE_2" };
            for (int t = 0; t < targetTrees.Length; t++)
            {
                var treeGo = GameObject.Find(targetTrees[t]);
                if (treeGo == null) continue;

                // Ocultar los 2 globos/cilindros viejos manteniendo el GameObject original intacto
                var oldRends = treeGo.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < oldRends.Length; i++) oldRends[i].enabled = false;

                Vector3 basePos = new Vector3(treeGo.transform.position.x, SidewalkTopY + 0.08f, treeGo.transform.position.z);
                float seedRot = t * 57f + 18f;

                var root = new GameObject($"Cuadra1_OrganicTree_{t}");
                root.transform.SetParent(polishRoot.transform, false);
                root.transform.position = basePos;
                root.transform.rotation = Quaternion.Euler(0f, seedRot, 0f);

                // Tronco con base más ancha y ligera inclinación natural
                var trunkBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunkBase.name = "Trunk_Base";
                trunkBase.transform.SetParent(root.transform, false);
                trunkBase.transform.localPosition = new Vector3(0f, 0.85f, 0f);
                trunkBase.transform.localScale = new Vector3(0.30f, 0.90f, 0.30f);
                trunkBase.GetComponent<Renderer>().sharedMaterial = matTrunk;
                UnityEngine.Object.DestroyImmediate(trunkBase.GetComponent<Collider>());

                var trunkUpper = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                trunkUpper.name = "Trunk_Upper";
                trunkUpper.transform.SetParent(root.transform, false);
                trunkUpper.transform.localPosition = new Vector3(0.05f, 2.05f, 0.03f);
                trunkUpper.transform.localRotation = Quaternion.Euler(3f, 0f, -4f);
                trunkUpper.transform.localScale = new Vector3(0.22f, 0.85f, 0.22f);
                trunkUpper.GetComponent<Renderer>().sharedMaterial = matTrunk;
                UnityEngine.Object.DestroyImmediate(trunkUpper.GetComponent<Collider>());

                // Rama lateral pequeña
                var branch = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                branch.name = "Branch_0";
                branch.transform.SetParent(root.transform, false);
                branch.transform.localPosition = new Vector3(-0.32f, 2.45f, 0.14f);
                branch.transform.localRotation = Quaternion.Euler(14f, 0f, 38f);
                branch.transform.localScale = new Vector3(0.11f, 0.45f, 0.11f);
                branch.GetComponent<Renderer>().sharedMaterial = matTrunk;
                UnityEngine.Object.DestroyImmediate(branch.GetComponent<Collider>());

                // Copa compuesta por 6 clusters asimétricos low-poly (más natural y estilizada)
                (Vector3 offset, Vector3 scale, Material mat)[] clusters =
                {
                    (new Vector3(0.00f, 3.25f, 0.00f), new Vector3(1.55f, 1.15f, 1.50f), matLeaf1),
                    (new Vector3(-0.68f, 2.90f, 0.35f), new Vector3(1.15f, 0.90f, 1.10f), matLeafDeep),
                    (new Vector3(0.62f, 3.00f, -0.32f), new Vector3(1.18f, 0.92f, 1.12f), matLeaf2),
                    (new Vector3(0.18f, 3.85f, 0.16f), new Vector3(1.12f, 0.88f, 1.08f), matLeaf2),
                    (new Vector3(-0.28f, 3.55f, -0.45f), new Vector3(1.05f, 0.82f, 1.00f), matLeaf1),
                    (new Vector3(0.35f, 2.75f, 0.55f), new Vector3(0.95f, 0.78f, 0.92f), matLeafDeep),
                };

                for (int c = 0; c < clusters.Length; c++)
                {
                    var leaf = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    leaf.name = $"Canopy_{c}";
                    leaf.transform.SetParent(root.transform, false);
                    leaf.transform.localPosition = clusters[c].offset;
                    leaf.transform.localScale = clusters[c].scale;
                    leaf.GetComponent<Renderer>().sharedMaterial = clusters[c].mat;
                    UnityEngine.Object.DestroyImmediate(leaf.GetComponent<Collider>());
                }

                upgraded++;
            }

            return upgraded;
        }

        // =========================================================================
        // 4. Faroles cálidos de sodio en Cuadra 1
        // =========================================================================
        private static int AddCuadra1StreetLampLights(GameObject polishRoot)
        {
            var group = new GameObject("StreetLampLights_Cuadra1");
            group.transform.SetParent(polishRoot.transform, false);

            Material matBulbGlow = GetOrCreateEmissiveMat("Mat_Cuadra1_SodiumBulb", new Color(1.0f, 0.76f, 0.38f), new Color(1.0f, 0.68f, 0.25f) * 2.2f);

            // Posiciones exactas de los faroles en Cuadra 1 (z = 14, 26, 38 lado Oeste + 1 refuerzo lado Este)
            Vector3[] lampPositions =
            {
                new Vector3(-38.6f, 4.75f, 14.0f),
                new Vector3(-38.6f, 4.75f, 26.0f),
                new Vector3(-38.6f, 4.75f, 38.0f),
                new Vector3(-29.9f, 4.75f, 26.0f),
            };

            for (int i = 0; i < lampPositions.Length; i++)
            {
                var lgo = new GameObject($"Cuadra1_StreetLampLight_{i}");
                lgo.transform.SetParent(group.transform, false);
                lgo.transform.position = lampPositions[i];

                var light = lgo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(1.0f, 0.72f, 0.36f); // Luz cálida de sodio porteño
                light.intensity = 0f; // TimeOfDaySystem la enciende al atardecer/noche
                light.range = 15.5f;
                light.shadows = LightShadows.None; // Sin sombras para 0 impacto en rendimiento
                light.enabled = false;

                // Pequeño foco emisivo para que el bloom de noche se vea genial
                var bulb = CreateBox(group, $"Cuadra1_LampBulb_{i}", lampPositions[i] + Vector3.up * 0.16f, new Vector3(0.38f, 0.08f, 0.22f), matBulbGlow, collider: false);
            }

            return lampPositions.Length;
        }

        // =========================================================================
        // 5. Vestido urbano croto/argentino en Cuadra 1 (grounded, sin bloquear paso)
        // =========================================================================
        private static int BuildCuadra1CrotoDressing(
            GameObject polishRoot,
            Texture2D texAsphalt,
            Texture2D texCardboard,
            Texture2D texGrate,
            Texture2D texFlyer,
            Texture2D texOilSoft)
        {
            var grp = new GameObject("CrotoDressing_Cuadra1");
            grp.transform.SetParent(polishRoot.transform, false);
            int count = 0;

            Material matWoodDark = GetOrCreateSimpleMat("Mat_Croto_WoodDark", new Color(0.42f, 0.28f, 0.16f), 0.14f);
            Material matWoodPallet = GetOrCreateSimpleMat("Mat_Croto_Pallet", new Color(0.56f, 0.43f, 0.26f), 0.08f);
            Material matCrateGreen = GetOrCreateSimpleMat("Mat_Croto_CrateGreen", new Color(0.16f, 0.44f, 0.24f), 0.28f);
            Material matCrateRed = GetOrCreateSimpleMat("Mat_Croto_CrateRed", new Color(0.68f, 0.18f, 0.16f), 0.28f);
            Material matMetalBox = GetOrCreateSimpleMat("Mat_Croto_UtilityMetal", new Color(0.38f, 0.41f, 0.44f), 0.32f);
            Material matCup = GetOrCreateSimpleMat("Mat_Croto_Cup", new Color(0.92f, 0.90f, 0.85f), 0.40f);
            Material matAsphaltPatch = GetOrCreateTexturedMat("Mat_Croto_AsphaltPatch", texAsphalt, new Vector2(1.5f, 1.5f), new Color(0.20f, 0.21f, 0.24f), 0.12f);
            Material matOilStain = GetOrCreateTransparentMat("Mat_Croto_OilStain", texOilSoft, new Color(0.08f, 0.09f, 0.11f, 0.52f));
            Material matCardboard = GetOrCreateTexturedMat("Mat_Croto_CardboardBox", texCardboard, Vector2.one, Color.white, 0.06f);
            Material matGrate = GetOrCreateTexturedMat("Mat_Croto_SewerGrate", texGrate, Vector2.one, Color.white, 0.25f);
            Material matFlyer = GetOrCreateTexturedMat("Mat_Croto_StreetFlyer", texFlyer, Vector2.one, Color.white, 0.08f);

            // A) Sillas + pocillos de café alrededor de las 2 mesas de Cafetería Urbana (en x = -40.6, z = 21.4 ± 1.6)
            float[] tableZs = { 21.4f - 1.6f, 21.4f + 1.6f };
            for (int i = 0; i < tableZs.Length; i++)
            {
                float tz = tableZs[i];
                // Dos sillas a los costados N/S de cada mesa (pegadas, sin obstruir vereda)
                CreateCafeChair(grp, $"CafeChair_{i}_A", new Vector3(-40.60f, SidewalkTopY, tz - 0.68f), 0f, matWoodDark);
                CreateCafeChair(grp, $"CafeChair_{i}_B", new Vector3(-40.60f, SidewalkTopY, tz + 0.68f), 180f, matWoodDark);
                // Taza de café sobre la mesa
                CreateBox(grp, $"CafeCup_{i}", new Vector3(-40.52f + i * 0.12f, SidewalkTopY + 0.86f, tz - 0.12f), new Vector3(0.09f, 0.11f, 0.09f), matCup, collider: false);
                count += 3;
            }

            // B) Cajas de cartón, pallet y cajones de birra junto al Almacén Mala Fama (z ~ 10.6..12.2, pegado a fachada x = -41.55)
            CreateBox(grp, "Almacen_Pallet", new Vector3(-41.48f, SidewalkTopY + 0.06f, 10.75f), new Vector3(0.95f, 0.12f, 1.15f), matWoodPallet, collider: false);
            var box1 = CreateBox(grp, "Almacen_Cardboard_0", new Vector3(-41.52f, SidewalkTopY + 0.34f, 10.55f), new Vector3(0.54f, 0.44f, 0.50f), matCardboard, collider: false);
            box1.transform.rotation = Quaternion.Euler(0f, 6f, 0f);
            var box2 = CreateBox(grp, "Almacen_Cardboard_1", new Vector3(-41.50f, SidewalkTopY + 0.72f, 10.58f), new Vector3(0.44f, 0.34f, 0.42f), matCardboard, collider: false);
            box2.transform.rotation = Quaternion.Euler(0f, -11f, 0f);
            CreateBox(grp, "Almacen_Crate_Green", new Vector3(-41.52f, SidewalkTopY + 0.28f, 11.15f), new Vector3(0.44f, 0.32f, 0.36f), matCrateGreen, collider: false);
            CreateBox(grp, "Almacen_Crate_Red", new Vector3(-41.52f, SidewalkTopY + 0.60f, 11.15f), new Vector3(0.44f, 0.32f, 0.36f), matCrateRed, collider: false);
            count += 5;

            // C) Caja de cartón extra junto a Local Comercial / Contacto (x = -41.55, z = 34.4)
            var box3 = CreateBox(grp, "Local_Cardboard_0", new Vector3(-41.56f, SidewalkTopY + 0.22f, 34.35f), new Vector3(0.48f, 0.44f, 0.46f), matCardboard, collider: false);
            box3.transform.rotation = Quaternion.Euler(0f, 14f, 0f);
            // Caja de medidor eléctrico de chapa montada en pared
            CreateBox(grp, "UtilityBox_West", new Vector3(-41.92f, SidewalkTopY + 1.45f, 33.40f), new Vector3(0.18f, 0.58f, 0.42f), matMetalBox, collider: false);
            count += 2;

            // D) Alcantarillas / bocas de tormenta en el cordón Oeste (x = -38.18, flush sobre asfalto)
            float[] grateZs = { 11.2f, 25.0f, 38.8f };
            for (int i = 0; i < grateZs.Length; i++)
            {
                CreateBox(grp, $"SewerGrate_{i}", new Vector3(-38.16f, RoadTopY + 0.008f, grateZs[i]), new Vector3(0.55f, 0.016f, 0.95f), matGrate, collider: false);
                count++;
            }

            // E) Parches de brea sutiles y manchas orgánicas de aceite (sin tapar la línea blanca central)
            Vector3[] patchPos =
            {
                new Vector3(-36.1f, RoadTopY + 0.003f, 16.5f),
                new Vector3(-31.8f, RoadTopY + 0.003f, 29.4f),
            };
            Vector3[] patchScale =
            {
                new Vector3(1.15f, 0.005f, 1.90f),
                new Vector3(1.30f, 0.005f, 1.75f),
            };
            for (int i = 0; i < patchPos.Length; i++)
            {
                var p = CreateBox(grp, $"AsphaltPatch_{i}", patchPos[i], patchScale[i], matAsphaltPatch, collider: false);
                p.transform.rotation = Quaternion.Euler(0f, (i == 0 ? -3f : 4f), 0f);
                count++;
            }

            float[] oilZs = { 13.5f, 21.5f, 32.5f };
            for (int i = 0; i < oilZs.Length; i++)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = $"ParkingOilStain_{i}";
                quad.transform.SetParent(grp.transform, false);
                quad.transform.position = new Vector3(-37.25f, RoadTopY + 0.006f, oilZs[i]);
                quad.transform.rotation = Quaternion.Euler(90f, i * 35f, 0f);
                quad.transform.localScale = new Vector3(1.15f, 1.55f, 1f);
                quad.GetComponent<Renderer>().sharedMaterial = matOilStain;
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                count++;
            }

            // F) Volantes callejeros pegados al ras del poste de luz de Cuadra 1 (z = 14, 26)
            float[] flyerZs = { 14.0f, 26.0f };
            for (int i = 0; i < flyerZs.Length; i++)
            {
                CreateBox(grp, $"LampFlyer_{i}", new Vector3(-39.50f, SidewalkTopY + 1.50f, flyerZs[i]), new Vector3(0.02f, 0.30f, 0.21f), matFlyer, collider: false);
                count++;
            }

            // G) Refuerzo sutil en vereda Este de Cuadra 1 (U_SE, x ~ -29.0..-26.5) para balance visual
            var pfLamp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Buildings/Props/Prop_PosteLuz.prefab");
            var pfTrash = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Buildings/Props/Prop_TachoBasura.prefab");
            if (pfLamp != null)
            {
                var eastLamp = (GameObject)PrefabUtility.InstantiatePrefab(pfLamp, grp.transform);
                eastLamp.name = "Lamp_Cuadra1_East_0";
                eastLamp.transform.position = new Vector3(-28.9f, SidewalkTopY, 26.0f);
                eastLamp.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                count++;
            }
            if (pfTrash != null)
            {
                var eastTrash = (GameObject)PrefabUtility.InstantiatePrefab(pfTrash, grp.transform);
                eastTrash.name = "Trash_Cuadra1_East_0";
                eastTrash.transform.position = new Vector3(-28.9f, SidewalkTopY, 22.8f);
                eastTrash.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                count++;
            }
            CreateBox(grp, "East_Cardboard_0", new Vector3(-26.6f, SidewalkTopY + 0.22f, 29.8f), new Vector3(0.48f, 0.44f, 0.52f), matCardboard, collider: false);
            CreateBox(grp, "East_Crate_0", new Vector3(-26.6f, SidewalkTopY + 0.16f, 30.45f), new Vector3(0.42f, 0.32f, 0.38f), matCrateGreen, collider: false);
            count += 2;

            return count;
        }

        private static void CreateCafeChair(GameObject parent, string name, Vector3 groundPos, float yaw, Material woodMat)
        {
            var chair = new GameObject(name);
            chair.transform.SetParent(parent.transform, false);
            chair.transform.position = groundPos;
            chair.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Asiento
            CreateLocalBox(chair, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.42f, 0.05f, 0.42f), woodMat);
            // Respaldo
            CreateLocalBox(chair, "Back", new Vector3(0f, 0.72f, -0.18f), new Vector3(0.42f, 0.48f, 0.05f), woodMat);
            // 4 patas
            float o = 0.16f;
            CreateLocalBox(chair, "LegFL", new Vector3(-o, 0.225f, o), new Vector3(0.05f, 0.45f, 0.05f), woodMat);
            CreateLocalBox(chair, "LegFR", new Vector3(o, 0.225f, o), new Vector3(0.05f, 0.45f, 0.05f), woodMat);
            CreateLocalBox(chair, "LegBL", new Vector3(-o, 0.225f, -o), new Vector3(0.05f, 0.45f, 0.05f), woodMat);
            CreateLocalBox(chair, "LegBR", new Vector3(o, 0.225f, -o), new Vector3(0.05f, 0.45f, 0.05f), woodMat);
        }

        // =========================================================================
        // 6. Audio y CharacterController del jugador
        // =========================================================================
        private static void ConfigureAudioAndPlayer()
        {
            var audioMgr = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            if (audioMgr != null)
            {
                var so = new SerializedObject(audioMgr);
                var prop = so.FindProperty("enableProceduralAudio");
                if (prop != null)
                {
                    prop.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(audioMgr);
                }
            }

            var fps = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            if (fps != null)
            {
                var cc = fps.GetComponent<CharacterController>();
                if (cc != null)
                {
                    cc.stepOffset = 0.35f; // Sube cordones de 0.18 m sin trabarse
                    cc.slopeLimit = 48f;
                    EditorUtility.SetDirty(cc);
                }
            }
        }

        // =========================================================================
        // 7. Static Batching en entorno estático
        // =========================================================================
        private static int MarkStaticEnvironment()
        {
            int count = 0;
            string[] staticRoots = { "CityParametric_Root", PolishRootName };
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

            foreach (string rootName in staticRoots)
            {
                var root = GameObject.Find(rootName);
                if (root == null) continue;
                var rends = root.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var go = rends[i].gameObject;
                    if (go.GetComponentInParent<TrafficLightIntersection>() != null) continue;
                    if (go.GetComponentInParent<Rigidbody>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(go, flags);
                    count++;
                }
            }

            var envBld = GameObject.Find("CityWorldRoot/Environment_Buildings3D");
            if (envBld != null)
            {
                var rends = envBld.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    var go = rends[i].gameObject;
                    if (go.GetComponentInParent<Rigidbody>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(go, flags);
                    count++;
                }
            }
            return count;
        }

        // =========================================================================
        // Generadores de texturas procedurales estilizadas
        // =========================================================================
        private static Texture2D GenerateAndLoadTexture(string path, int size, Action<Texture2D> drawer, bool wrapRepeat)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            drawer(tex);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = wrapRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.mipmapEnabled = true;
                importer.anisoLevel = wrapRepeat ? 4 : 1;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Hash2D(int x, int y, int seed)
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647f;
        }

        private static void DrawAsphaltTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float coarse = Hash2D(x / 8, y / 8, 11) * 0.10f;
                    float med = Hash2D(x / 2, y / 2, 23) * 0.08f;
                    float fine = Hash2D(x, y, 37) * 0.07f;
                    // Suave desgaste longitudinal
                    float wear = Mathf.Sin((x / (float)s) * Mathf.PI * 2f) * 0.025f;
                    float v = Mathf.Clamp01(0.72f + coarse + med + fine - 0.12f + wear);
                    // Grieta fina ocasional
                    if (Mathf.Abs((x + y / 3) % s - 96) <= 0 && Hash2D(x, y, 99) > 0.25f)
                        v *= 0.62f;
                    tex.SetPixel(x, y, new Color(v * 0.96f, v * 0.97f, v * 1.02f, 1f));
                }
            }
        }

        private static void DrawSidewalkBaldosasTexture(Texture2D tex)
        {
            int s = tex.width;
            int tileSize = s / 4; // 4x4 baldosas porteñas por tile
            for (int y = 0; y < s; y++)
            {
                int ty = y / tileSize;
                int ly = y % tileSize;
                for (int x = 0; x < s; x++)
                {
                    int tx = x / tileSize;
                    int lx = x % tileSize;

                    bool isJoint = lx <= 1 || ly <= 1;
                    bool isInnerGroove = (lx == tileSize / 2 || ly == tileSize / 2) && !isJoint;

                    float tileTint = (Hash2D(tx, ty, 51) - 0.5f) * 0.09f;
                    float grain = (Hash2D(x / 2, y / 2, 73) - 0.5f) * 0.06f;
                    float v = 0.84f + tileTint + grain;

                    if (isJoint) v *= 0.64f;
                    else if (isInnerGroove) v *= 0.88f;

                    v = Mathf.Clamp01(v);
                    // Tono cemento porteño ligeramente cálido
                    tex.SetPixel(x, y, new Color(v * 1.01f, v * 1.00f, v * 0.97f, 1f));
                }
            }
        }

        private static void DrawCurbConcreteTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float g = (Hash2D(x / 2, y / 2, 101) - 0.5f) * 0.14f;
                    float dirtBottom = y < 22 ? Mathf.Lerp(0.75f, 1f, y / 22f) : 1f;
                    float seam = (x % 64 <= 1) ? 0.72f : 1f;
                    float v = Mathf.Clamp01((0.88f + g) * dirtBottom * seam);
                    tex.SetPixel(x, y, new Color(v, v, v * 0.98f, 1f));
                }
            }
        }

        private static void DrawCafeChalkboardTexture(Texture2D tex)
        {
            int s = tex.width;
            Color wood = new Color(0.40f, 0.26f, 0.14f, 1f);
            Color board = new Color(0.11f, 0.14f, 0.12f, 1f);
            Color chalk = new Color(0.92f, 0.90f, 0.82f, 1f);
            Color amber = new Color(0.95f, 0.75f, 0.25f, 1f);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool frame = x < 14 || x >= s - 14 || y < 14 || y >= s - 14;
                    if (frame)
                    {
                        float wg = (Hash2D(x / 2, y / 4, 21) - 0.5f) * 0.08f;
                        tex.SetPixel(x, y, new Color(wood.r + wg, wood.g + wg, wood.b + wg, 1f));
                    }
                    else
                    {
                        float dust = Hash2D(x / 3, y / 3, 29) * 0.04f;
                        tex.SetPixel(x, y, new Color(board.r + dust, board.g + dust, board.b + dust, 1f));
                    }
                }
            }

            // Líneas estilizadas de pizarra de café de barrio (encabezado + 3 promos + precio destacado)
            FillRect(tex, 36, 206, 220, 224, amber);
            FillRect(tex, 42, 192, 214, 196, chalk);
            FillRect(tex, 32, 154, 178, 166, chalk);
            FillRect(tex, 188, 154, 224, 166, amber);
            FillRect(tex, 32, 118, 164, 130, chalk);
            FillRect(tex, 188, 118, 224, 130, amber);
            FillRect(tex, 32, 82, 172, 94, chalk);
            FillRect(tex, 188, 82, 224, 94, amber);
            // Taza dibujada abajo con tiza
            FillRect(tex, 108, 34, 148, 60, chalk);
            FillRect(tex, 100, 28, 156, 33, amber);
        }

        private static void DrawCardboardTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float stripe = ((y / 4) % 2 == 0) ? 0.02f : -0.02f;
                    float noise = (Hash2D(x / 2, y / 2, 41) - 0.5f) * 0.06f;
                    Color c = new Color(0.58f + stripe + noise, 0.43f + stripe + noise, 0.27f + noise, 1f);
                    // Cinta de embalar marrón en el medio
                    if (x >= 56 && x <= 72)
                        c = new Color(0.46f, 0.32f, 0.18f, 1f);
                    // Borde ligeramente sombreado
                    if (x < 4 || x > s - 5 || y < 4 || y > s - 5)
                        c *= 0.80f;
                    c.a = 1f;
                    tex.SetPixel(x, y, c);
                }
            }
        }

        private static void DrawSewerGrateTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool rim = x < 10 || x >= s - 10 || y < 10 || y >= s - 10;
                    bool slot = !rim && ((x % 16) >= 4 && (x % 16) <= 11) && (y % 44 >= 6 && y % 44 <= 38);
                    float rust = Hash2D(x / 2, y / 2, 67) * 0.08f;
                    if (slot)
                        tex.SetPixel(x, y, new Color(0.05f, 0.05f, 0.06f, 1f));
                    else
                        tex.SetPixel(x, y, new Color(0.24f + rust, 0.21f + rust * 0.6f, 0.20f, 1f));
                }
            }
        }

        private static void DrawStreetFlyerTexture(Texture2D tex)
        {
            int s = tex.width;
            Color paper = new Color(0.93f, 0.90f, 0.78f, 1f);
            Color header = new Color(0.84f, 0.22f, 0.18f, 1f);
            Color ink = new Color(0.14f, 0.16f, 0.19f, 1f);
            Color tape = new Color(0.75f, 0.72f, 0.56f, 1f);

            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                    tex.SetPixel(x, y, paper);

            FillRect(tex, 10, 92, 118, 114, header);
            FillRect(tex, 14, 70, 110, 80, ink);
            FillRect(tex, 14, 52, 98, 60, ink);
            FillRect(tex, 14, 34, 112, 42, ink);
            // Cinta de papel arriba y abajo
            FillRect(tex, 42, 116, 86, 127, tape);
            FillRect(tex, 42, 0, 86, 10, tape);
        }

        private static void DrawSoftOilStainTexture(Texture2D tex)
        {
            int s = tex.width;
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float wobble = (Hash2D(x / 6, y / 6, 83) - 0.5f) * 0.22f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) + wobble;
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.25f, 0.92f, r));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
        }

        private static Material GetOrCreateTransparentMat(string name, Texture2D tex, Color tint)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void FillRect(Texture2D tex, int x0, int y0, int x1, int y1, Color col)
        {
            x0 = Mathf.Clamp(x0, 0, tex.width - 1);
            x1 = Mathf.Clamp(x1, 0, tex.width - 1);
            y0 = Mathf.Clamp(y0, 0, tex.height - 1);
            y1 = Mathf.Clamp(y1, 0, tex.height - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    tex.SetPixel(x, y, col);
        }

        // =========================================================================
        // Helpers de materiales y geometría
        // =========================================================================
        private static void ApplyTextureToExistingMat(string matPath, Texture2D tex, Vector2 tiling, Color baseColor, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null || tex == null) return;
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", tiling);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static void TuneMaterialSmoothness(string matPath, Color baseColor, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
        }

        private static Material GetOrCreateSimpleMat(string name, Color color, float smoothness)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateTexturedMat(string name, Texture2D tex, Vector2 tiling, Color tint, float smoothness)
        {
            var mat = GetOrCreateSimpleMat(name, tint, smoothness);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", tiling); }
                if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", tiling); }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMat(string name, Color baseColor, Color emissionColor)
        {
            var mat = GetOrCreateSimpleMat(name, baseColor, 0.2f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject CreateBox(GameObject parent, string name, Vector3 worldPos, Vector3 scale, Material mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static GameObject CreateLocalBox(GameObject parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            return go;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }
    }
}
#endif
