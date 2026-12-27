#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Última pasada de pulido técnico y artístico de Cuadra 1 (Neighborhood_01.unity).
    /// Etapa 1: Fachadas y edificios (profundidad de ventanas/puertas/escaparates, variedad comercial,
    ///          encuentro con veredas y techos, materiales locales con revoque y vidrio estilizado).
    /// Etapa 2: Integración visual (árboles low-poly facetados orgánicos, parches de asfalto orgánicos,
    ///          alineación exacta de luminarias/volantes en postes, anclaje de mobiliario y cajas).
    /// Todos los cambios son 100% locales a cuadra_1 e idempotentes.
    /// </summary>
    public static class Cuadra1FinalPolishPass
    {
        private const string TexDir = "Assets/_Project/Art/Textures/Cuadra1Polish";
        private const string MatDir = "Assets/_Project/Art/Materials/Cuadra1Polish";
        private const string MeshDir = "Assets/_Project/Art/Meshes/Cuadra1Polish";
        private const string PolishRootName = "Cuadra1_Polish_Root";
        private const string FacadesRootName = "Cuadra1_Facades_Root";
        private const string IntegrationRootName = "Cuadra1_Integration_Root";

        private const float RoadTopY = 0.015f;
        private const float SidewalkTopY = 0.16f;

        [MenuItem("Cuidacoches/Pulido Cuadra 1/Última Pasada - Completa")]
        public static void ApplyAllFromMenu()
        {
            string s1 = ApplyStage1Facades();
            string s2 = ApplyStage2Integration();
            SaveActiveScene();
            Debug.Log($"[Cuadra1FinalPolishPass] {s1} || {s2}");
        }

        // =====================================================================
        // ETAPA 1: FACHADAS Y EDIFICIOS DE CUADRA 1
        // =====================================================================
        public static string ApplyStage1Facades()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: Escena activa debe ser Neighborhood_01.";

            EnsureFolder(TexDir);
            EnsureFolder(MatDir);
            EnsureFolder(MeshDir);

            var polishRoot = GameObject.Find(PolishRootName) ?? new GameObject(PolishRootName);
            var existingFacades = polishRoot.transform.Find(FacadesRootName);
            if (existingFacades != null) UnityEngine.Object.DestroyImmediate(existingFacades.gameObject);
            var facadesRoot = new GameObject(FacadesRootName);
            facadesRoot.transform.SetParent(polishRoot.transform, false);

            // 1. Texturas arquitectónicas procedurales sutiles (low-poly estilizado, sin ruido fino)
            Texture2D texPlaster = GenerateTexture($"{TexDir}/Tex_C1_PlasterStucco.png", 256, DrawPlasterStuccoTexture, true);
            Texture2D texGlassLit = GenerateTexture($"{TexDir}/Tex_C1_ShopGlassLit.png", 256, DrawShopGlassLitTexture, false);
            Texture2D texGlassDark = GenerateTexture($"{TexDir}/Tex_C1_ShopGlassDark.png", 256, DrawShopGlassDarkTexture, false);
            Texture2D texShutter = GenerateTexture($"{TexDir}/Tex_C1_ShutterMetal.png", 128, DrawShutterMetalTexture, true);
            Texture2D texPlinth = GenerateTexture($"{TexDir}/Tex_C1_PlinthGranite.png", 128, DrawPlinthGraniteTexture, true);

            // 2. Materiales arquitectónicos locales de Cuadra 1
            Material matPlinthDark = GetOrCreateTexturedMat("Mat_C1_PlinthDark", texPlinth, new Vector2(3f, 1f), new Color(0.32f, 0.33f, 0.35f), 0.14f);
            Material matPlinthWarm = GetOrCreateTexturedMat("Mat_C1_PlinthWarm", texPlinth, new Vector2(3f, 1f), new Color(0.42f, 0.38f, 0.34f), 0.12f);
            Material matThreshold = GetOrCreateSimpleMat("Mat_C1_ThresholdStone", new Color(0.66f, 0.64f, 0.60f), 0.18f);
            Material matFrameDark = GetOrCreateSimpleMat("Mat_C1_FrameIron", new Color(0.18f, 0.20f, 0.23f), 0.28f);
            Material matFrameWood = GetOrCreateSimpleMat("Mat_C1_FrameWood", new Color(0.38f, 0.24f, 0.14f), 0.22f);
            Material matFrameCream = GetOrCreateSimpleMat("Mat_C1_FrameCream", new Color(0.82f, 0.79f, 0.72f), 0.14f);
            Material matCornice = GetOrCreateSimpleMat("Mat_C1_CorniceStone", new Color(0.78f, 0.75f, 0.69f), 0.12f);
            Material matShutter = GetOrCreateTexturedMat("Mat_C1_ShutterBox", texShutter, new Vector2(4f, 1f), new Color(0.44f, 0.46f, 0.49f), 0.26f);
            Material matShutterDark = GetOrCreateTexturedMat("Mat_C1_ShutterBoxDark", texShutter, new Vector2(4f, 1f), new Color(0.28f, 0.30f, 0.33f), 0.24f);
            Material matGlassLit = GetOrCreateGlassMat("Mat_C1_GlassLit", texGlassLit, new Color(0.95f, 0.90f, 0.76f), new Color(0.22f, 0.17f, 0.08f), 0.58f);
            Material matGlassDark = GetOrCreateGlassMat("Mat_C1_GlassDark", texGlassDark, new Color(0.30f, 0.38f, 0.46f), Color.black, 0.62f);

            // Materiales diferenciados por comercio (rompe repetición de prefabs en Cuadra 1)
            Material matPlasterOchre = GetOrCreateTexturedMat("Mat_C1_PlasterOchre", texPlaster, new Vector2(2f, 2f), new Color(0.80f, 0.61f, 0.38f), 0.08f);
            Material matPlasterCream = GetOrCreateTexturedMat("Mat_C1_PlasterCream", texPlaster, new Vector2(2f, 2f), new Color(0.86f, 0.81f, 0.71f), 0.08f);
            Material matPlasterTerracotta = GetOrCreateTexturedMat("Mat_C1_PlasterTerracotta", texPlaster, new Vector2(2f, 2f), new Color(0.78f, 0.51f, 0.42f), 0.08f);
            Material matPlasterMintSoft = GetOrCreateTexturedMat("Mat_C1_PlasterMintSoft", texPlaster, new Vector2(2f, 2f), new Color(0.51f, 0.66f, 0.59f), 0.08f);
            Material matPlasterPiedraParis = GetOrCreateTexturedMat("Mat_C1_PlasterPiedraParis", texPlaster, new Vector2(2f, 2f), new Color(0.75f, 0.72f, 0.65f), 0.08f);
            Material matPlasterDirty = GetOrCreateTexturedMat("Mat_C1_PlasterDirty", texPlaster, new Vector2(2f, 2f), new Color(0.50f, 0.48f, 0.43f), 0.07f);
            Material matPlasterGrayBase = GetOrCreateTexturedMat("Mat_C1_PlasterGrayBase", texPlaster, new Vector2(2f, 2f), new Color(0.60f, 0.60f, 0.58f), 0.09f);

            Material matAwningBurgundy = GetOrCreateSimpleMat("Mat_C1_AwningBurgundy", new Color(0.47f, 0.14f, 0.16f), 0.14f);
            Material matAwningForest = GetOrCreateSimpleMat("Mat_C1_AwningForest", new Color(0.14f, 0.36f, 0.23f), 0.14f);
            Material matAwningNavy = GetOrCreateSimpleMat("Mat_C1_AwningNavy", new Color(0.15f, 0.30f, 0.52f), 0.14f);
            Material matAwningCream = GetOrCreateSimpleMat("Mat_C1_AwningCream", new Color(0.92f, 0.89f, 0.82f), 0.12f);

            Material matSignDark = GetOrCreateSimpleMat("Mat_C1_SignBoardDark", new Color(0.13f, 0.15f, 0.18f), 0.22f);
            Material matSignBurgundy = GetOrCreateSimpleMat("Mat_C1_SignBoardBurgundy", new Color(0.36f, 0.11f, 0.13f), 0.22f);
            Material matSignGreen = GetOrCreateSimpleMat("Mat_C1_SignBoardGreen", new Color(0.12f, 0.27f, 0.19f), 0.22f);
            Material matSignNavy = GetOrCreateSimpleMat("Mat_C1_SignBoardNavy", new Color(0.12f, 0.22f, 0.36f), 0.22f);
            Material matSignTrimBrass = GetOrCreateSimpleMat("Mat_C1_SignTrimBrass", new Color(0.68f, 0.54f, 0.28f), 0.32f);
            Material matSignTrimWood = GetOrCreateSimpleMat("Mat_C1_SignTrimWood", new Color(0.44f, 0.28f, 0.16f), 0.20f);
            Material matMetalHandle = GetOrCreateSimpleMat("Mat_C1_MetalHandle", new Color(0.76f, 0.68f, 0.42f), 0.48f);

            // 3. Aplicar overrides de materiales por instancia en los 7 edificios de Cuadra 1
            int matsVaried = 0;
            // OESTE
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SC_E_0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", matPlasterOchre },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SC_E_1", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterCream", matPlasterCream },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });
            // Bld3D_U_SC_E_2 (antes clon menta/azul de Bld3D_U_SE_W_0) -> Terracota + Toldo Bordó/Crema ("KIOSCO 24HS")
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SC_E_2", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterMint", matPlasterTerracotta },
                { "Mat_Bld_AwningBlue", matAwningBurgundy },
                { "Mat_Bld_AwningWhite", matAwningCream },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SC_E_3", new Dictionary<string, Material>
            {
                { "Mat_Bld_DirtyPlaster", matPlasterDirty },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });

            // ESTE
            // Bld3D_U_SE_W_0 -> Menta porteño suavizado + Toldo Azul marino/Crema ("PANADERIA")
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SE_W_0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterMint", matPlasterMintSoft },
                { "Mat_Bld_AwningBlue", matAwningNavy },
                { "Mat_Bld_AwningWhite", matAwningCream },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });
            // Bld3D_U_SE_W_1 -> Depto ladrillo + base piedra suave
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SE_W_1", new Dictionary<string, Material>
            {
                { "Mat_Bld_Concrete", matPlasterGrayBase },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });
            // Bld3D_U_SE_W_2 (antes ocre/rojo igual al almacén) -> Piedra París + Toldo Verde Inglés/Crema ("FERRETERIA")
            matsVaried += OverrideBuildingMaterials("Bld3D_U_SE_W_2", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", matPlasterPiedraParis },
                { "Mat_Bld_AwningRed", matAwningForest },
                { "Mat_Bld_AwningWhite", matAwningCream },
                { "Mat_Bld_GlassLit", matGlassLit },
                { "Mat_Bld_GlassDark", matGlassDark },
            });

            // 4. Construir profundidad arquitectónica (marcos, alféizares, cajones de persiana, zócalos, umbrales, cornisas y carteles)
            int archPieces = 0;

            // --- Bld3D_U_SC_E_0: ALMACEN MALA FAMA (Oeste, fachada X = -42.05, dir = +1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Almacen", -42.02f, +1f, 9.68f, 16.82f, 0.46f, matPlinthDark, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Almacen_Main", -42.05f, +1f, 10.70f, 13.40f, 1.24f, 2.79f, matFrameDark, matShutterDark, matCornice, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Almacen", -42.02f, +1f, 14.48f, 15.82f, 2.66f, matFrameDark, matThreshold, matMetalHandle);
            archPieces += BuildCornice(facadesRoot, "Cornice_Almacen", -42.04f, +1f, 9.66f, 16.84f, 5.72f, matCornice);
            archPieces += BuildFacadeSign(facadesRoot, "Sign_Almacen_Facade", "ALMACEN", -42.00f, +1f, 12.20f, 3.82f, 2.55f, 0.52f, matSignBurgundy, matSignTrimBrass, new Color(0.98f, 0.92f, 0.76f));

            // --- Bld3D_U_SC_E_1: CAFETERIA URBANA (Oeste, fachada X = -42.16, dir = +1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Cafe", -42.14f, +1f, 17.68f, 25.12f, 0.44f, matPlinthWarm, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Cafe_L", -42.10f, +1f, 18.08f, 19.93f, 1.21f, 2.71f, matFrameWood, matFrameWood, matFrameWood, hasShutterBox: false);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Cafe_R", -42.10f, +1f, 20.18f, 22.03f, 1.21f, 2.71f, matFrameWood, matFrameWood, matFrameWood, hasShutterBox: false);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Cafe", -42.08f, +1f, 22.84f, 24.16f, 2.68f, matFrameWood, matThreshold, matMetalHandle);
            archPieces += BuildCornice(facadesRoot, "Cornice_Cafe", -42.14f, +1f, 17.66f, 25.14f, 4.94f, matFrameWood);

            // --- Bld3D_U_SC_E_2: KIOSCO 24HS (Oeste, fachada X = -42.24, dir = +1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Kiosco", -42.22f, +1f, 25.92f, 33.18f, 0.52f, matPlinthDark, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Kiosco_Main", -42.18f, +1f, 26.95f, 30.25f, 1.04f, 2.69f, matFrameDark, matShutterDark, matCornice, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Kiosco", -42.16f, +1f, 31.08f, 32.43f, 2.59f, matFrameDark, matThreshold, matMetalHandle);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Kiosco_L", -42.18f, +1f, 26.95f, 28.45f, 4.39f, 5.74f, matFrameCream, matCornice);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Kiosco_R", -42.18f, +1f, 30.65f, 32.15f, 4.39f, 5.74f, matFrameCream, matCornice);
            archPieces += BuildCornice(facadesRoot, "Cornice_Kiosco", -42.22f, +1f, 25.90f, 33.20f, 6.76f, matCornice);
            archPieces += BuildFacadeSign(facadesRoot, "Sign_Kiosco_Facade", "KIOSCO 24HS", -42.18f, +1f, 29.55f, 3.68f, 3.05f, 0.54f, matSignBurgundy, matSignTrimBrass, new Color(0.99f, 0.88f, 0.42f));

            // --- Bld3D_U_SC_E_3: CONTACTO ESQUINA (Oeste, fachada X = -42.15, dir = +1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Contacto", -42.14f, +1f, 35.50f, 39.96f, 0.44f, matPlinthDark, matFrameDark);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Contacto", -42.10f, +1f, 36.06f, 37.40f, 1.44f, 2.59f, matFrameDark, matShutterDark, matFrameDark, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Contacto", -42.08f, +1f, 38.12f, 39.32f, 2.58f, matFrameDark, matThreshold, matMetalHandle);
            archPieces += BuildCornice(facadesRoot, "Cornice_Contacto", -42.14f, +1f, 35.48f, 39.98f, 3.78f, matFrameDark);

            // --- Bld3D_U_SE_W_0: PANADERIA (Este Sur, fachada X = -25.76, dir = -1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Panaderia", -25.78f, -1f, 16.88f, 24.12f, 0.52f, matPlinthWarm, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Panaderia_Main", -25.82f, -1f, 19.80f, 23.10f, 1.04f, 2.69f, matFrameWood, matShutter, matCornice, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Panaderia", -25.84f, -1f, 17.63f, 18.98f, 2.59f, matFrameWood, matThreshold, matMetalHandle);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Panaderia_L", -25.82f, -1f, 17.90f, 19.40f, 4.39f, 5.74f, matFrameCream, matCornice);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Panaderia_R", -25.82f, -1f, 21.60f, 23.10f, 4.39f, 5.74f, matFrameCream, matCornice);
            archPieces += BuildCornice(facadesRoot, "Cornice_Panaderia", -25.78f, -1f, 16.86f, 24.14f, 6.76f, matCornice);
            archPieces += BuildFacadeSign(facadesRoot, "Sign_Panaderia_Facade", "PANADERIA", -25.82f, -1f, 20.50f, 3.68f, 2.95f, 0.54f, matSignNavy, matSignTrimWood, new Color(0.98f, 0.93f, 0.80f));

            // --- Bld3D_U_SE_W_1: DEPTO URBANO + ROTISERIA PB (Este Centro, fachada X = -25.78, dir = -1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Depto", -25.80f, -1f, 25.02f, 32.38f, 0.50f, matPlinthDark, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Depto_PB", -25.90f, -1f, 28.35f, 31.25f, 1.14f, 2.69f, matFrameDark, matShutterDark, matCornice, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Depto_PB", -25.92f, -1f, 25.94f, 27.26f, 2.64f, matFrameDark, matThreshold, matMetalHandle);
            archPieces += BuildCornice(facadesRoot, "Cornice_Depto_PB", -25.82f, -1f, 25.02f, 32.38f, 3.52f, matCornice);
            archPieces += BuildCornice(facadesRoot, "Cornice_Depto_Top", -25.80f, -1f, 25.00f, 32.40f, 12.14f, matCornice);

            // --- Bld3D_U_SE_W_2: FERRETERIA (Este Norte, fachada X = -25.80, dir = -1) ---
            archPieces += BuildPlinth(facadesRoot, "Plinth_Ferreteria", -25.80f, -1f, 33.22f, 40.58f, 0.52f, matPlinthDark, matCornice);
            archPieces += BuildShopWindowFrame(facadesRoot, "Win_Ferreteria_Main", -25.82f, -1f, 36.20f, 39.50f, 1.04f, 2.69f, matFrameDark, matShutter, matCornice, hasShutterBox: true);
            archPieces += BuildDoorFrame(facadesRoot, "Door_Ferreteria", -25.84f, -1f, 34.03f, 35.38f, 2.59f, matFrameDark, matThreshold, matMetalHandle);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Ferreteria_L", -25.82f, -1f, 34.30f, 35.80f, 4.39f, 5.74f, matFrameDark, matCornice);
            archPieces += BuildUpperWindowFrame(facadesRoot, "UpWin_Ferreteria_R", -25.82f, -1f, 38.00f, 39.50f, 4.39f, 5.74f, matFrameDark, matCornice);
            archPieces += BuildCornice(facadesRoot, "Cornice_Ferreteria", -25.80f, -1f, 33.20f, 40.60f, 7.68f, matCornice);
            archPieces += BuildFacadeSign(facadesRoot, "Sign_Ferreteria_Facade", "FERRETERIA", -25.82f, -1f, 36.90f, 3.68f, 3.10f, 0.54f, matSignGreen, matSignTrimBrass, new Color(0.96f, 0.92f, 0.78f));

            // 5. Marcar como estáticos para mantener Static Batching alto
            MarkBranchStatic(facadesRoot);
            AssetDatabase.SaveAssets();
            return $"Stage1 OK | matsVaried={matsVaried} | archPieces={archPieces}";
        }

        // =====================================================================
        // ETAPA 2: INTEGRACIÓN VISUAL (ÁRBOLES, PARCHES, POSTES, CONTACTO SUELO)
        // =====================================================================
        public static string ApplyStage2Integration()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: Escena activa debe ser Neighborhood_01.";

            EnsureFolder(TexDir);
            EnsureFolder(MatDir);
            EnsureFolder(MeshDir);

            var polishRoot = GameObject.Find(PolishRootName) ?? new GameObject(PolishRootName);
            var existingInt = polishRoot.transform.Find(IntegrationRootName);
            if (existingInt != null) UnityEngine.Object.DestroyImmediate(existingInt.gameObject);
            var intRoot = new GameObject(IntegrationRootName);
            intRoot.transform.SetParent(polishRoot.transform, false);

            int treesFixed = 0;
            int patchesFixed = 0;
            int lampsFixed = 0;
            int propsFixed = 0;

            // 1. ÁRBOLES LOW-POLY FACETADOS ORGÁNICOS (reemplazan las esferas globo)
            Mesh[] canopyMeshes =
            {
                GetOrCreateFacetedCanopyMesh($"{MeshDir}/Mesh_C1_Canopy_A.asset", 101, 0.16f),
                GetOrCreateFacetedCanopyMesh($"{MeshDir}/Mesh_C1_Canopy_B.asset", 207, 0.19f),
                GetOrCreateFacetedCanopyMesh($"{MeshDir}/Mesh_C1_Canopy_C.asset", 313, 0.15f),
            };
            Mesh trunkMesh = GetOrCreateTaperedTrunkMesh($"{MeshDir}/Mesh_C1_Trunk.asset");

            Material matTrunk = GetOrCreateSimpleMat("Mat_C1_TreeBark", new Color(0.34f, 0.24f, 0.16f), 0.04f);
            Material matLeafMid = GetOrCreateSimpleMat("Mat_C1_LeafMid", new Color(0.24f, 0.46f, 0.22f), 0.03f);
            Material matLeafSun = GetOrCreateSimpleMat("Mat_C1_LeafSun", new Color(0.33f, 0.55f, 0.25f), 0.03f);
            Material matLeafDeep = GetOrCreateSimpleMat("Mat_C1_LeafDeep", new Color(0.17f, 0.34f, 0.17f), 0.03f);
            Material matLeafOlive = GetOrCreateSimpleMat("Mat_C1_LeafOlive", new Color(0.29f, 0.47f, 0.20f), 0.03f);

            // Eliminar los árboles viejos de esferas del polish anterior
            for (int t = 0; t < 3; t++)
            {
                var oldTree = polishRoot.transform.Find($"Cuadra1_OrganicTree_{t}");
                if (oldTree != null) UnityEngine.Object.DestroyImmediate(oldTree.gameObject);
            }

            // Reconstruir Tree_UrbE_0 (z=17.2) y Tree_UrbE_2 (z=41.2) con siluetas distintas y base hundida en tierra del cantero
            string[] targetTrees = { "Tree_UrbE_0", "Tree_UrbE_2" };
            for (int t = 0; t < targetTrees.Length; t++)
            {
                var origTree = GameObject.Find(targetTrees[t]);
                if (origTree == null) continue;
                var oldRends = origTree.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < oldRends.Length; i++) oldRends[i].enabled = false;

                // Tierra del cantero está en y = 0.24..0.28 -> apoyamos tronco desde y = 0.20 para 0 gap
                Vector3 basePos = new Vector3(origTree.transform.position.x, 0.20f, origTree.transform.position.z);
                BuildFacetedUrbanTree(intRoot, $"Cuadra1_FacetedTree_{t}", basePos, variant: t, trunkMesh, canopyMeshes, matTrunk, matLeafMid, matLeafSun, matLeafDeep, matLeafOlive);
                treesFixed++;
            }

            // 2. PARCHES DE ASFALTO ORGÁNICOS (eliminan los cubos rectangulares duros)
            var dressing = polishRoot.transform.Find("CrotoDressing_Cuadra1");
            if (dressing != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    var oldPatch = dressing.Find($"AsphaltPatch_{i}");
                    if (oldPatch != null) UnityEngine.Object.DestroyImmediate(oldPatch.gameObject);
                }
            }

            Texture2D texOrganicPatch = GenerateTexture($"{TexDir}/Tex_C1_OrganicAsphaltPatch.png", 256, DrawOrganicAsphaltPatchTexture, false);
            Material matOrganicPatch = GetOrCreateTransparentMat("Mat_C1_OrganicAsphaltPatch", texOrganicPatch, new Color(0.14f, 0.15f, 0.18f, 0.62f));

            // Posicionados en carriles SIN cortar la línea blanca central (x = -34.0)
            (Vector3 pos, Vector3 scale, float yaw)[] organicPatches =
            {
                (new Vector3(-36.45f, RoadTopY + 0.005f, 16.8f), new Vector3(1.65f, 2.35f, 1f), 14f),
                (new Vector3(-31.65f, RoadTopY + 0.005f, 29.2f), new Vector3(1.85f, 2.10f, 1f), -22f),
                (new Vector3(-36.15f, RoadTopY + 0.005f, 35.6f), new Vector3(1.35f, 1.85f, 1f), 31f),
            };
            for (int i = 0; i < organicPatches.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"OrganicAsphaltPatch_{i}";
                q.transform.SetParent(intRoot.transform, false);
                q.transform.position = organicPatches[i].pos;
                q.transform.rotation = Quaternion.Euler(90f, organicPatches[i].yaw, 0f);
                q.transform.localScale = organicPatches[i].scale;
                q.GetComponent<Renderer>().sharedMaterial = matOrganicPatch;
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                patchesFixed++;
            }

            // 3. ALINEACIÓN EXACTA DE FOCOS Y LUCES DE FAROLES (0 focos flotando!)
            var lampGroup = polishRoot.transform.Find("StreetLampLights_Cuadra1");
            if (lampGroup != null)
            {
                string[] lampObjNames = { "Lamp_UrbE_0", "Lamp_UrbE_1", "Lamp_UrbE_2", "Lamp_Cuadra1_East_0" };
                for (int i = 0; i < lampObjNames.Length; i++)
                {
                    var lampGo = GameObject.Find(lampObjNames[i]);
                    if (lampGo == null) continue;

                    // En Prop_PosteLuz local: la luminaria está en (0, 5.15, -0.52) -> brazo saliendo hacia la calle
                    // Verificamos si local -Z apunta hacia la calle (X=-34):
                    Vector3 pNeg = lampGo.transform.TransformPoint(new Vector3(0f, 5.15f, -0.52f));
                    Vector3 pPos = lampGo.transform.TransformPoint(new Vector3(0f, 5.15f, +0.52f));
                    Vector3 headCenter = (Mathf.Abs(pNeg.x - (-34.0f)) < Mathf.Abs(pPos.x - (-34.0f))) ? pNeg : pPos;

                    var bulb = lampGroup.Find($"Cuadra1_LampBulb_{i}");
                    if (bulb != null)
                    {
                        bulb.position = headCenter + Vector3.down * 0.02f;
                        bulb.localScale = new Vector3(0.32f, 0.06f, 0.20f);
                        lampsFixed++;
                    }
                    var ptLight = lampGroup.Find($"Cuadra1_StreetLampLight_{i}");
                    if (ptLight != null)
                    {
                        ptLight.position = headCenter + Vector3.down * 0.25f;
                    }
                }
            }

            // 4. VOLANTES CALLEJEROS PEGADOS AL FUSTE DEL POSTE + ANCLAJE DE CAJA ELÉCTRICA + CAJAS VARIADAS
            if (dressing != null)
            {
                // A) Pegar LampFlyer_0 y LampFlyer_1 exactamente sobre el fuste del poste (x = -39.60, radio fuste ~ 0.085)
                string[] flyerLamps = { "Lamp_UrbE_0", "Lamp_UrbE_1" };
                for (int i = 0; i < flyerLamps.Length; i++)
                {
                    var flyer = dressing.Find($"LampFlyer_{i}");
                    var lampGo = GameObject.Find(flyerLamps[i]);
                    if (flyer != null && lampGo != null)
                    {
                        // Fuste centrado en lampGo.position.x/z; radio ~ 0.075 m -> pegado en +X (cara hacia calle)
                        flyer.position = new Vector3(lampGo.transform.position.x + 0.082f, SidewalkTopY + 1.48f + i * 0.14f, lampGo.transform.position.z);
                        flyer.rotation = Quaternion.Euler(0f, 0f, i == 0 ? -2f : 3f);
                        flyer.localScale = new Vector3(0.015f, 0.26f, 0.17f);
                        propsFixed++;
                    }
                }

                // B) Anclar UtilityBox_West contra la pared de Contacto/Kiosco con caño metálico hasta la vereda
                var ubox = dressing.Find("UtilityBox_West");
                if (ubox != null)
                {
                    ubox.position = new Vector3(-42.12f, SidewalkTopY + 1.42f, 33.05f);
                    Material matConduit = GetOrCreateSimpleMat("Mat_C1_ConduitPipe", new Color(0.30f, 0.32f, 0.35f), 0.30f);
                    CreateBox(intRoot, "UtilityBox_ConduitDown", new Vector3(-42.16f, SidewalkTopY + 0.60f, 33.05f), new Vector3(0.05f, 1.24f, 0.05f), matConduit);
                    CreateBox(intRoot, "UtilityBox_ConduitUp", new Vector3(-42.16f, SidewalkTopY + 2.35f, 33.05f), new Vector3(0.05f, 1.35f, 0.05f), matConduit);
                    propsFixed++;
                }

                // C) Romper repetición de cajas sueltas: ajustar East_Cardboard_0 / East_Crate_0 y Local_Cardboard_0
                var eastBox = dressing.Find("East_Cardboard_0");
                if (eastBox != null)
                {
                    // Mover pegado al rincón del local de Depto/Ferretería y variar escala/rotación
                    eastBox.position = new Vector3(-26.15f, SidewalkTopY + 0.19f, 32.10f);
                    eastBox.rotation = Quaternion.Euler(0f, -12f, 0f);
                    eastBox.localScale = new Vector3(0.42f, 0.38f, 0.46f);
                    propsFixed++;
                }
                var eastCrate = dressing.Find("East_Crate_0");
                if (eastCrate != null)
                {
                    eastCrate.position = new Vector3(-26.18f, SidewalkTopY + 0.16f, 31.52f);
                    eastCrate.rotation = Quaternion.Euler(0f, 7f, 0f);
                    propsFixed++;
                }
                var localBox = dressing.Find("Local_Cardboard_0");
                if (localBox != null)
                {
                    // Pegarla a la esquina de Kiosco junto a la puerta
                    localBox.position = new Vector3(-41.82f, SidewalkTopY + 0.18f, 32.72f);
                    localBox.rotation = Quaternion.Euler(0f, 9f, 0f);
                    localBox.localScale = new Vector3(0.40f, 0.36f, 0.42f);
                    propsFixed++;
                }

                // D) Agregar maceta/cantero de cemento con arbusto low-poly junto a la puerta de la Panadería (vereda Este)
                Material matPot = GetOrCreateSimpleMat("Mat_C1_PlanterConcrete", new Color(0.56f, 0.54f, 0.50f), 0.10f);
                Material matSoil = GetOrCreateSimpleMat("Mat_C1_PlanterSoil", new Color(0.24f, 0.18f, 0.12f), 0.04f);
                CreateBox(intRoot, "Panaderia_PlanterBox", new Vector3(-26.26f, SidewalkTopY + 0.22f, 19.36f), new Vector3(0.46f, 0.44f, 0.56f), matPot);
                CreateBox(intRoot, "Panaderia_PlanterSoil", new Vector3(-26.26f, SidewalkTopY + 0.42f, 19.36f), new Vector3(0.38f, 0.06f, 0.48f), matSoil);
                var bush = new GameObject("Panaderia_PlanterBush");
                bush.transform.SetParent(intRoot.transform, false);
                bush.transform.position = new Vector3(-26.26f, SidewalkTopY + 0.66f, 19.36f);
                bush.transform.localScale = new Vector3(0.42f, 0.36f, 0.46f);
                bush.AddComponent<MeshFilter>().sharedMesh = canopyMeshes[2];
                bush.AddComponent<MeshRenderer>().sharedMaterial = matLeafMid;
                propsFixed++;

                // E) Agregar collarines/bases grounded en señales verticales de Cuadra 1 (Sign_NoPark_cuadra_1_0 y Sign_P_cuadra_1)
                Material matPostBase = GetOrCreateSimpleMat("Mat_C1_PostCollar", new Color(0.25f, 0.27f, 0.30f), 0.22f);
                string[] signNames = { "Sign_NoPark_cuadra_1_0", "Sign_P_cuadra_1" };
                foreach (var sn in signNames)
                {
                    var sgo = GameObject.Find(sn);
                    if (sgo != null)
                    {
                        var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        collar.name = $"BaseCollar_{sn}";
                        collar.transform.SetParent(intRoot.transform, false);
                        collar.transform.position = new Vector3(sgo.transform.position.x, SidewalkTopY + 0.035f, sgo.transform.position.z);
                        collar.transform.localScale = new Vector3(0.22f, 0.045f, 0.22f);
                        collar.GetComponent<Renderer>().sharedMaterial = matPostBase;
                        UnityEngine.Object.DestroyImmediate(collar.GetComponent<Collider>());
                        propsFixed++;
                    }
                }
            }

            // 5. Marcar todo el nuevo contenido como estático
            MarkBranchStatic(intRoot);
            AssetDatabase.SaveAssets();
            return $"Stage2 OK | trees={treesFixed} | patches={patchesFixed} | lamps={lampsFixed} | props={propsFixed}";
        }

        // =====================================================================
        // HELPERS ARQUITECTÓNICOS (ETAPA 1)
        // =====================================================================
        private static int OverrideBuildingMaterials(string buildingName, Dictionary<string, Material> replacements)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;
            var mr = go.GetComponentInChildren<MeshRenderer>();
            if (mr == null) return 0;

            var mats = mr.sharedMaterials;
            int changed = 0;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string origName = mats[i].name;
                foreach (var kv in replacements)
                {
                    if (origName == kv.Key || origName == kv.Key + " (Instance)")
                    {
                        mats[i] = kv.Value;
                        changed++;
                        break;
                    }
                }
            }
            if (changed > 0)
            {
                mr.sharedMaterials = mats;
                EditorUtility.SetDirty(mr);
            }
            return changed;
        }

        private static int BuildPlinth(GameObject parent, string name, float facadeX, float normalX, float zMin, float zMax, float height, Material bodyMat, Material capMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float zLen = zMax - zMin;
            float depth = 0.12f;
            float cx = facadeX + normalX * (depth * 0.35f);
            // Hundido 0.02 m en la vereda para contacto 0-gap
            CreateBox(parent, name, new Vector3(cx, SidewalkTopY + height * 0.5f - 0.01f, zMid), new Vector3(depth, height + 0.02f, zLen), bodyMat);
            // Filete superior de remate
            CreateBox(parent, name + "_Cap", new Vector3(facadeX + normalX * (depth * 0.45f), SidewalkTopY + height + 0.025f, zMid), new Vector3(depth + 0.03f, 0.05f, zLen + 0.02f), capMat);
            return 2;
        }

        private static int BuildShopWindowFrame(GameObject parent, string name, float glassX, float normalX, float zMin, float zMax, float yMin, float yMax, Material frameMat, Material shutterMat, Material sillMat, bool hasShutterBox)
        {
            int c = 0;
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float yMid = (yMin + yMax) * 0.5f;
            float h = yMax - yMin;

            float frameDepth = 0.14f;
            float frameThick = 0.10f;
            float fx = glassX + normalX * (frameDepth * 0.45f);

            // Jambas izquierda y derecha
            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - frameThick * 0.35f), new Vector3(frameDepth, h + 0.12f, frameThick), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + frameThick * 0.35f), new Vector3(frameDepth, h + 0.12f, frameThick), frameMat);
            // Dintel superior
            CreateBox(parent, name + "_Header", new Vector3(fx, yMax + frameThick * 0.35f, zMid), new Vector3(frameDepth + 0.03f, frameThick, w + frameThick * 1.6f), frameMat);
            // Alféizar / repisa saliente inferior
            CreateBox(parent, name + "_Sill", new Vector3(glassX + normalX * 0.09f, yMin - 0.045f, zMid), new Vector3(0.20f, 0.09f, w + 0.24f), sillMat);
            c += 4;

            // Cajón de cortina metálica enrollada arriba del escaparate
            if (hasShutterBox)
            {
                CreateBox(parent, name + "_ShutterBox", new Vector3(glassX + normalX * 0.10f, yMax + 0.16f, zMid), new Vector3(0.20f, 0.22f, w + 0.18f), shutterMat);
                c++;
            }
            return c;
        }

        private static int BuildUpperWindowFrame(GameObject parent, string name, float glassX, float normalX, float zMin, float zMax, float yMin, float yMax, Material frameMat, Material sillMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float yMid = (yMin + yMax) * 0.5f;
            float h = yMax - yMin;

            float frameDepth = 0.12f;
            float frameThick = 0.08f;
            float fx = glassX + normalX * (frameDepth * 0.40f);

            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - 0.03f), new Vector3(frameDepth, h + 0.08f, frameThick), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + 0.03f), new Vector3(frameDepth, h + 0.08f, frameThick), frameMat);
            CreateBox(parent, name + "_Lintel", new Vector3(glassX + normalX * 0.08f, yMax + 0.05f, zMid), new Vector3(0.16f, 0.10f, w + 0.22f), sillMat);
            // Alféizar con volumen que proyecta sombra real
            CreateBox(parent, name + "_Sill", new Vector3(glassX + normalX * 0.10f, yMin - 0.05f, zMid), new Vector3(0.20f, 0.09f, w + 0.24f), sillMat);
            return 4;
        }

        private static int BuildDoorFrame(GameObject parent, string name, float doorX, float normalX, float zMin, float zMax, float yTop, Material frameMat, Material thresholdMat, Material handleMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float h = yTop - SidewalkTopY;
            float yMid = SidewalkTopY + h * 0.5f;
            float fx = doorX + normalX * 0.06f;

            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - 0.04f), new Vector3(0.14f, h, 0.09f), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + 0.04f), new Vector3(0.14f, h, 0.09f), frameMat);
            CreateBox(parent, name + "_Header", new Vector3(fx, yTop + 0.05f, zMid), new Vector3(0.16f, 0.11f, w + 0.20f), frameMat);
            // Escalón/umbral limpio contra la vereda
            CreateBox(parent, name + "_Step", new Vector3(doorX + normalX * 0.14f, SidewalkTopY + 0.045f, zMid), new Vector3(0.30f, 0.09f, w + 0.14f), thresholdMat);
            // Barra/manija vertical estilizada
            CreateBox(parent, name + "_Handle", new Vector3(doorX + normalX * 0.08f, SidewalkTopY + 1.08f, zMin + 0.20f), new Vector3(0.05f, 0.34f, 0.04f), handleMat);
            return 5;
        }

        private static int BuildCornice(GameObject parent, string name, float facadeX, float normalX, float zMin, float zMax, float yPos, Material mat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float zLen = zMax - zMin;
            // Cornisa en dos escalones porteños limpios
            CreateBox(parent, name + "_Lower", new Vector3(facadeX + normalX * 0.08f, yPos - 0.09f, zMid), new Vector3(0.18f, 0.10f, zLen + 0.08f), mat);
            CreateBox(parent, name + "_Upper", new Vector3(facadeX + normalX * 0.13f, yPos + 0.02f, zMid), new Vector3(0.28f, 0.12f, zLen + 0.16f), mat);
            return 2;
        }

        private static int BuildFacadeSign(GameObject parent, string name, string label, float facadeX, float normalX, float zCenter, float yCenter, float width, float height, Material boardMat, Material trimMat, Color textColor)
        {
            var signRoot = new GameObject(name);
            signRoot.transform.SetParent(parent.transform, false);

            float bx = facadeX + normalX * 0.10f;
            CreateBox(signRoot, name + "_Board", new Vector3(bx, yCenter, zCenter), new Vector3(0.12f, height, width), boardMat);
            CreateBox(signRoot, name + "_TrimTop", new Vector3(bx + normalX * 0.02f, yCenter + height * 0.5f + 0.03f, zCenter), new Vector3(0.16f, 0.06f, width + 0.08f), trimMat);
            CreateBox(signRoot, name + "_TrimBot", new Vector3(bx + normalX * 0.02f, yCenter - height * 0.5f - 0.03f, zCenter), new Vector3(0.16f, 0.06f, width + 0.08f), trimMat);

            var textGo = new GameObject(name + "_Text");
            textGo.transform.SetParent(signRoot.transform, false);
            textGo.transform.position = new Vector3(bx + normalX * 0.075f, yCenter, zCenter);
            textGo.transform.rotation = Quaternion.Euler(0f, normalX > 0f ? -90f : 90f, 0f);
            textGo.transform.localScale = Vector3.one;

            var tm = textGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.fontSize = 52;
            tm.characterSize = 0.044f;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = textColor;

            var shader = Shader.Find("Cuidacoches/WorldTextDepthTested");
            var mr = textGo.GetComponent<MeshRenderer>();
            if (shader != null && mr != null && tm.font != null)
            {
                string matPath = $"{MatDir}/Mat_WorldText_{tm.font.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    if (tm.font.material != null) mat.mainTexture = tm.font.material.mainTexture;
                    mat.color = Color.white;
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mr.sharedMaterial = mat;
            }
            return 4;
        }

        // =====================================================================
        // HELPERS DE INTEGRACIÓN VISUAL (ETAPA 2: ÁRBOLES LOW-POLY FACETADOS)
        // =====================================================================
        private static void BuildFacetedUrbanTree(
            GameObject parent, string name, Vector3 basePos, int variant,
            Mesh trunkMesh, Mesh[] canopyMeshes,
            Material matTrunk, Material matLeafMid, Material matLeafSun, Material matLeafDeep, Material matLeafOlive)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = basePos;
            root.transform.rotation = Quaternion.Euler(0f, variant == 0 ? 16f : 128f, 0f);

            // Tronco cónico low-poly facetado (más ancho en la base, hundido en tierra)
            var trunk = new GameObject("Trunk_Main");
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = Vector3.zero;
            trunk.transform.localRotation = Quaternion.Euler(variant == 0 ? 2f : -2.5f, 0f, variant == 0 ? -2f : 3f);
            trunk.transform.localScale = variant == 0 ? new Vector3(1.0f, 1.0f, 1.0f) : new Vector3(0.92f, 1.08f, 0.92f);
            trunk.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
            trunk.AddComponent<MeshRenderer>().sharedMaterial = matTrunk;

            // Dos ramas estructurales visibles
            CreateBranch(root, "Branch_A", new Vector3(-0.08f, 2.05f, 0.04f), new Vector3(16f, 0f, 34f), new Vector3(0.42f, 0.42f, 0.42f), trunkMesh, matTrunk);
            CreateBranch(root, "Branch_B", new Vector3(0.08f, 2.25f, -0.06f), new Vector3(-18f, 30f, -32f), new Vector3(0.36f, 0.38f, 0.36f), trunkMesh, matTrunk);

            // Clusters de copa facetada low-poly con silueta asimétrica distinta por árbol
            (Vector3 pos, Vector3 scale, Vector3 rot, int meshIdx, Material mat)[] clusters = variant == 0
                ? new[]
                {
                    (new Vector3( 0.00f, 3.25f,  0.00f), new Vector3(1.18f, 0.86f, 1.12f), new Vector3( 5f,  15f, -4f), 0, matLeafMid),
                    (new Vector3(-0.68f, 2.95f,  0.34f), new Vector3(0.84f, 0.68f, 0.80f), new Vector3(-8f,  60f, 12f), 1, matLeafDeep),
                    (new Vector3( 0.64f, 3.05f, -0.28f), new Vector3(0.88f, 0.72f, 0.82f), new Vector3(10f, 130f, -8f), 2, matLeafSun),
                    (new Vector3( 0.14f, 3.82f,  0.14f), new Vector3(0.82f, 0.64f, 0.78f), new Vector3(-4f, 210f,  6f), 1, matLeafSun),
                    (new Vector3(-0.24f, 3.45f, -0.52f), new Vector3(0.76f, 0.60f, 0.74f), new Vector3( 6f, 290f,-10f), 2, matLeafOlive),
                    (new Vector3( 0.34f, 2.82f,  0.52f), new Vector3(0.70f, 0.56f, 0.68f), new Vector3(-9f,  95f,  5f), 0, matLeafDeep),
                }
                : new[]
                {
                    (new Vector3( 0.05f, 3.45f, -0.05f), new Vector3(1.06f, 0.92f, 1.02f), new Vector3(-6f,  42f,  5f), 1, matLeafOlive),
                    (new Vector3(-0.56f, 3.10f, -0.35f), new Vector3(0.82f, 0.68f, 0.78f), new Vector3(12f, 115f, -9f), 2, matLeafDeep),
                    (new Vector3( 0.62f, 3.18f,  0.30f), new Vector3(0.80f, 0.66f, 0.84f), new Vector3(-7f, 195f, 11f), 0, matLeafMid),
                    (new Vector3(-0.12f, 4.02f,  0.10f), new Vector3(0.76f, 0.68f, 0.72f), new Vector3( 4f, 260f, -6f), 0, matLeafSun),
                    (new Vector3( 0.25f, 3.62f, -0.48f), new Vector3(0.72f, 0.58f, 0.70f), new Vector3(-5f, 320f,  8f), 1, matLeafSun),
                };

            for (int c = 0; c < clusters.Length; c++)
            {
                var leaf = new GameObject($"CanopyFaceted_{c}");
                leaf.transform.SetParent(root.transform, false);
                leaf.transform.localPosition = clusters[c].pos;
                leaf.transform.localRotation = Quaternion.Euler(clusters[c].rot);
                leaf.transform.localScale = clusters[c].scale;
                leaf.AddComponent<MeshFilter>().sharedMesh = canopyMeshes[clusters[c].meshIdx];
                leaf.AddComponent<MeshRenderer>().sharedMaterial = clusters[c].mat;
            }
        }

        private static void CreateBranch(GameObject parent, string name, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Mesh trunkMesh, Material mat)
        {
            var b = new GameObject(name);
            b.transform.SetParent(parent.transform, false);
            b.transform.localPosition = localPos;
            b.transform.localRotation = Quaternion.Euler(localEuler);
            b.transform.localScale = localScale;
            b.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
            b.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Mesh GetOrCreateFacetedCanopyMesh(string assetPath, int seed, float jitterAmount)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;

            // Icosaedro subdividido 1 vez (80 triángulos), deformado orgánicamente y flat-shaded (vértices desindexados)
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var baseVerts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized,
            };
            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
                1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
                4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };

            // Subdividir 1 vez
            var midCache = new Dictionary<long, int>();
            int GetMid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midCache.TryGetValue(key, out int idx)) return idx;
                Vector3 m = ((baseVerts[a] + baseVerts[b]) * 0.5f).normalized;
                idx = baseVerts.Count;
                baseVerts.Add(m);
                midCache[key] = idx;
                return idx;
            }
            var subTris = new List<int>(tris.Count * 4);
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = GetMid(a, b), bc = GetMid(b, c), ca = GetMid(c, a);
                subTris.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }

            // Deformación orgánica determinista por vértice
            for (int i = 0; i < baseVerts.Count; i++)
            {
                Vector3 v = baseVerts[i];
                float h = Hash3D(Mathf.RoundToInt(v.x * 100), Mathf.RoundToInt(v.y * 100), Mathf.RoundToInt(v.z * 100), seed);
                float r = 1f + (h - 0.5f) * 2f * jitterAmount;
                // Achatar sutilmente la base para que no sea bola perfecta
                if (v.y < -0.25f) r *= 0.90f;
                baseVerts[i] = v * r;
            }

            // Desindexar para flat shading nítido (look low-poly estilizado)
            var flatVerts = new Vector3[subTris.Count];
            var flatTris = new int[subTris.Count];
            for (int i = 0; i < subTris.Count; i++)
            {
                flatVerts[i] = baseVerts[subTris[i]];
                flatTris[i] = i;
            }

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(assetPath) };
            mesh.vertices = flatVerts;
            mesh.triangles = flatTris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        private static Mesh GetOrCreateTaperedTrunkMesh(string assetPath)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null) return existing;

            // Tronco low-poly de 7 lados con base ensanchada (raíz), cintura y copa
            int sides = 7;
            float[] heights = { 0.0f, 0.38f, 1.55f, 2.75f };
            float[] radii = { 0.24f, 0.16f, 0.13f, 0.09f };
            Vector2[] offsets = { Vector2.zero, new Vector2(0.01f, 0f), new Vector2(0.03f, 0.02f), new Vector2(0.05f, 0.03f) };

            var flatVerts = new List<Vector3>();
            var flatTris = new List<int>();

            Vector3 RingPt(int r, int s)
            {
                float ang = (s % sides) * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(ang) * radii[r] + offsets[r].x, heights[r], Mathf.Sin(ang) * radii[r] + offsets[r].y);
            }

            for (int r = 0; r < heights.Length - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = RingPt(r, s);
                    Vector3 b = RingPt(r, s + 1);
                    Vector3 c = RingPt(r + 1, s + 1);
                    Vector3 d = RingPt(r + 1, s);
                    int idx = flatVerts.Count;
                    flatVerts.AddRange(new[] { a, c, b, a, d, c });
                    for (int k = 0; k < 6; k++) flatTris.Add(idx + k);
                }
            }

            var mesh = new Mesh { name = "Mesh_C1_Trunk" };
            mesh.vertices = flatVerts.ToArray();
            mesh.triangles = flatTris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, assetPath);
            return mesh;
        }

        // =====================================================================
        // TEXTURAS PROCEDURALES (ETAPAS 1 y 2)
        // =====================================================================
        private static void DrawPlasterStuccoTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                float vGrad = Mathf.Lerp(0.92f, 1.02f, y / (float)s); // Sutil humedad/sombra abajo
                for (int x = 0; x < s; x++)
                {
                    float broad = (Hash2D(x / 16, y / 16, 17) - 0.5f) * 0.06f;
                    float fine = (Hash2D(x / 4, y / 4, 43) - 0.5f) * 0.04f;
                    float v = Mathf.Clamp01(vGrad + broad + fine);
                    tex.SetPixel(x, y, new Color(v, v, v * 0.99f, 1f));
                }
            }
        }

        private static void DrawShopGlassLitTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                float ny = y / (float)s;
                // Arriba más frío/oscuro (reflejo cielo/techo interior), abajo más cálido (interior local)
                Color baseCol = Color.Lerp(new Color(0.84f, 0.72f, 0.48f, 1f), new Color(0.46f, 0.50f, 0.52f, 1f), Mathf.SmoothStep(0.15f, 0.95f, ny));
                for (int x = 0; x < s; x++)
                {
                    float nx = x / (float)s;
                    // Dos bandas diagonales sutiles de brillo estilizado
                    float diag = nx * 0.75f + ny * 0.55f;
                    float gloss = (Mathf.Abs(diag - 0.58f) < 0.055f || Mathf.Abs(diag - 0.72f) < 0.025f) ? 0.14f : 0f;
                    // Marco interior sombreado (sensación de profundidad)
                    float edge = (x < 10 || x > s - 11 || y < 10 || y > s - 11) ? 0.76f : 1f;
                    Color c = new Color(
                        Mathf.Clamp01((baseCol.r + gloss) * edge),
                        Mathf.Clamp01((baseCol.g + gloss) * edge),
                        Mathf.Clamp01((baseCol.b + gloss * 1.1f) * edge),
                        1f);
                    tex.SetPixel(x, y, c);
                }
            }
        }

        private static void DrawShopGlassDarkTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                float ny = y / (float)s;
                Color baseCol = Color.Lerp(new Color(0.24f, 0.30f, 0.36f, 1f), new Color(0.42f, 0.52f, 0.62f, 1f), ny);
                for (int x = 0; x < s; x++)
                {
                    float nx = x / (float)s;
                    float diag = nx * 0.75f + ny * 0.55f;
                    float gloss = (Mathf.Abs(diag - 0.62f) < 0.05f) ? 0.16f : 0f;
                    float edge = (x < 10 || x > s - 11 || y < 10 || y > s - 11) ? 0.72f : 1f;
                    tex.SetPixel(x, y, new Color(
                        Mathf.Clamp01((baseCol.r + gloss) * edge),
                        Mathf.Clamp01((baseCol.g + gloss) * edge),
                        Mathf.Clamp01((baseCol.b + gloss) * edge),
                        1f));
                }
            }
        }

        private static void DrawShutterMetalTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                float slat = ((y % 12) < 2) ? 0.68f : (((y % 12) < 5) ? 1.06f : 0.92f);
                for (int x = 0; x < s; x++)
                {
                    float g = (Hash2D(x / 3, y / 3, 61) - 0.5f) * 0.06f;
                    float v = Mathf.Clamp01(slat + g);
                    tex.SetPixel(x, y, new Color(v, v, v * 1.02f, 1f));
                }
            }
        }

        private static void DrawPlinthGraniteTexture(Texture2D tex)
        {
            int s = tex.width;
            for (int y = 0; y < s; y++)
            {
                float dirt = y < 20 ? Mathf.Lerp(0.76f, 1f, y / 20f) : 1f;
                for (int x = 0; x < s; x++)
                {
                    float speckle = (Hash2D(x / 2, y / 2, 79) - 0.5f) * 0.14f;
                    float seam = (x % 64 <= 1) ? 0.74f : 1f;
                    float v = Mathf.Clamp01((0.88f + speckle) * dirt * seam);
                    tex.SetPixel(x, y, new Color(v, v, v, 1f));
                }
            }
        }

        private static void DrawOrganicAsphaltPatchTexture(Texture2D tex)
        {
            int s = tex.width;
            float half = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float ang = Mathf.Atan2(dy, dx);
                    // Contorno orgánico irregular de bache reparado (nunca rectángulo)
                    float edgeWarp = Mathf.Sin(ang * 3f + 0.7f) * 0.12f
                                   + Mathf.Cos(ang * 5f - 1.1f) * 0.07f
                                   + (Hash2D(x / 10, y / 10, 91) - 0.5f) * 0.14f;
                    float dist = Mathf.Sqrt(dx * dx * 1.15f + dy * dy * 0.92f) + edgeWarp;
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.56f, 0.88f, dist));
                    float grain = 0.78f + (Hash2D(x / 3, y / 3, 107) - 0.5f) * 0.18f;
                    // Borde de brea levemente más oscuro
                    if (dist > 0.48f && dist < 0.74f) grain *= 0.86f;
                    tex.SetPixel(x, y, new Color(grain, grain, grain * 1.03f, alpha));
                }
            }
        }

        // =====================================================================
        // UTILIDADES COMUNES
        // =====================================================================
        private static Texture2D GenerateTexture(string path, int size, Action<Texture2D> drawer, bool wrapRepeat)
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

        private static Material GetOrCreateGlassMat(string name, Texture2D tex, Color tint, Color emission, float smoothness)
        {
            var mat = GetOrCreateTexturedMat(name, tex, Vector2.one, tint, smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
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
            mat.SetFloat("_Surface", 1f);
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

        private static GameObject CreateBox(GameObject parent, string name, Vector3 worldPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            return go;
        }

        private static void MarkBranchStatic(GameObject root)
        {
            if (root == null) return;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            var rends = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < rends.Length; i++)
                GameObjectUtility.SetStaticEditorFlags(rends[i].gameObject, flags);
        }

        private static void SaveActiveScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        private static float Hash2D(int x, int y, int seed)
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647f;
        }

        private static float Hash3D(int x, int y, int z, int seed)
        {
            int n = x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0x7FFFFFFF) / 2147483647f;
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
