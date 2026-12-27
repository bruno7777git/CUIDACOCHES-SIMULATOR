#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Aplicador idempotente del cierre visual y técnico del Barrio Urbano (cuadra_2 y cuadra_3)
    /// en Neighborhood_01.unity. Construye toda la geometría bajo BarrioUrbano_Polish_Root
    /// (Cuadra2_Root + Cuadra3_Root) reutilizando CityPolishToolkit y sin tocar cuadra_1.
    /// </summary>
    public static class BarrioUrbanoPolishApplier
    {
        public const string RootName = "BarrioUrbano_Polish_Root";
        private const string DistrictMatDir = CityPolishToolkit.DistrictMatRoot + "/Urbano";
        private static readonly Color UrbanSodiumColor = StreetLampProfile.DefaultSodiumColor;

        [MenuItem("Cuidacoches/Pulido Barrio Urbano/Aplicar Pulido Completo (cuadra_2 y cuadra_3)")]
        public static void ApplyFromMenu()
        {
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            Debug.Log($"[BarrioUrbanoPolishApplier] {summary}");
        }

        [MenuItem("Cuidacoches/Fixes Rapidos/Aplicar Fixes (Comisaria + Plaza Neon)")]
        public static void ApplyQuickSceneFixesFromMenu()
        {
            int cleaned = DisableFloatingPlazaArtifacts();
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            Debug.Log($"[BarrioUrbanoPolishApplier] QuickFixes OK | plazaCleaned={cleaned} | {summary}");
        }

        public static string ApplyToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";

            CityPolishToolkit.EnsureFolder(DistrictMatDir);

            // Reemplazar contenedor raíz de Barrio Urbano (100% idempotente, sin tocar Cuadra1_Polish_Root)
            var existing = GameObject.Find(RootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var root = new GameObject(RootName);

            var c2Root = new GameObject("Cuadra2_Root");
            c2Root.transform.SetParent(root.transform, false);

            var c3Root = new GameObject("Cuadra3_Root");
            c3Root.transform.SetParent(root.transform, false);

            var shared = LoadSharedMaterials();
            var mats = CreateDistrictMaterials(shared);

            string s2 = ApplyCuadra2(c2Root, shared, mats);
            string s3 = ApplyCuadra3(c3Root, shared, mats);
            int plazaCleaned = DisableFloatingPlazaArtifacts();

            int staticMarked = CityPolishToolkit.MarkBranchStatic(root);
            // Marcar también los edificios y dressing de cuadra_2 y cuadra_3 ya existentes como estáticos si faltara alguno
            staticMarked += MarkExistingBlockEnvironmentStatic();

            AssetDatabase.SaveAssets();
            return $"{s2} || {s3} || plazaCleaned={plazaCleaned} || staticMarked={staticMarked}";
        }

        // =====================================================================
        // CUADRA 2 — CALLE COMERCIAL POPULAR (Urb_NS_West tramo Sur)
        // =====================================================================
        private static string ApplyCuadra2(GameObject c2Root, SharedPalette s, DistrictPalette m)
        {
            var facadesRoot = new GameObject("Cuadra2_Facades_Root");
            facadesRoot.transform.SetParent(c2Root.transform, false);
            var intRoot = new GameObject("Cuadra2_Integration_Root");
            intRoot.transform.SetParent(c2Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Cuadra2");
            lampsRoot.transform.SetParent(c2Root.transform, false);

            int matsVaried = 0;
            int archPieces = 0;

            // --- VEREDA ESTE (Bld3D_U_SC_W_0..3, Sur a Norte) ---
            // 0: DeptoA — revoque arena cálido + base piedra cálida
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SC_W_0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterCream", m.PlasterSandWarm },
                { "Mat_Bld_Concrete", m.BaseStoneWarm },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_SC_W_0", "C2_DeptoE0", 'A',
                s.PlinthDark, s.FrameDark, s.ShutterDark, s.Cornice, s.Threshold, s.Handle);

            // 1: LocalA — VERDULERÍA (revoque verde oliva claro + toldo verde/crema)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SC_W_1", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterMint", m.PlasterOliveLight },
                { "Mat_Bld_AwningBlue", m.AwningGreen },
                { "Mat_Bld_AwningWhite", m.AwningCream },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_SC_W_1", "C2_Verduleria", "VERDULERIA", false,
                s.PlinthWarm, s.FrameWood, s.FrameCream, s.Shutter, s.Cornice, s.Threshold, s.Handle,
                s.SignGreen, s.SignTrimWood, new Color(0.98f, 0.94f, 0.80f), hasShutterBox: true, signWidth: 3.15f);

            // 2: DeptoB — edificio ladrillo/piedra gris
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SC_W_2", new Dictionary<string, Material>
            {
                { "Mat_Bld_BrickWarm", m.PlasterBrickGray },
                { "Mat_Bld_Concrete", m.BaseConcreteGray },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_SC_W_2", "C2_DeptoE2", 'B',
                s.PlinthDark, s.FrameDark, s.ShutterDark, s.Cornice, s.Threshold, s.Handle);

            // 3: LocalB — ROTISERÍA (revoque mostaza suave + toldo bordó/crema)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SC_W_3", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", m.PlasterMustardSoft },
                { "Mat_Bld_AwningRed", m.AwningBurgundy },
                { "Mat_Bld_AwningWhite", m.AwningCream },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_SC_W_3", "C2_Rotiseria", "ROTISERIA", true,
                s.PlinthDark, s.FrameDark, s.FrameCream, s.ShutterDark, s.Cornice, s.Threshold, s.Handle,
                s.SignBurgundy, s.SignTrimBrass, new Color(0.99f, 0.91f, 0.72f), hasShutterBox: true, signWidth: 3.05f);

            // --- VEREDA OESTE (Bld3D_U_SW_E_0..3, Sur a Norte) ---
            // 0: LocalB — LAVADERO (revoque celeste grisáceo porteño + toldo azul/blanco)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SW_E_0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", m.PlasterSkySlate },
                { "Mat_Bld_AwningRed", m.AwningCobalt },
                { "Mat_Bld_AwningWhite", m.AwningWhiteClean },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_SW_E_0", "C2_Lavadero", "LAVADERO", true,
                s.PlinthDark, s.FrameDark, s.FrameCream, s.Shutter, s.Cornice, s.Threshold, s.Handle,
                s.SignNavy, s.SignTrimBrass, new Color(0.94f, 0.97f, 1.00f), hasShutterBox: true, signWidth: 2.95f);

            // 1: DeptoC — revoque gris piedra París con molduras crema
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SW_E_1", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterSalmon", m.PlasterPiedraGris },
                { "Mat_Bld_Concrete", m.BaseStoneDark },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_SW_E_1", "C2_DeptoW1", 'C',
                s.PlinthDark, s.FrameCream, s.Shutter, s.Cornice, s.Threshold, s.Handle);

            // 2: DeptoA — revoque salmón/terracota apagado con marcos oscuros
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SW_E_2", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterCream", m.PlasterSalmonMuted },
                { "Mat_Bld_Concrete", m.BaseStoneWarm },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_SW_E_2", "C2_DeptoW2", 'A',
                s.PlinthDark, s.FrameDark, s.ShutterDark, s.Cornice, s.Threshold, s.Handle);

            // 3: LocalA — PELUQUERÍA (revoque crema cálido + toldo rojo/blanco)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_SW_E_3", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterMint", m.PlasterCreamWarm },
                { "Mat_Bld_AwningBlue", m.AwningCrimson },
                { "Mat_Bld_AwningWhite", m.AwningWhiteClean },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_SW_E_3", "C2_Peluqueria", "PELUQUERIA", false,
                s.PlinthWarm, s.FrameDark, s.FrameCream, s.Shutter, s.Cornice, s.Threshold, s.Handle,
                s.SignDark, s.SignTrimBrass, new Color(0.98f, 0.90f, 0.72f), hasShutterBox: true, signWidth: 3.15f);

            // --- INTEGRACIÓN AMBIENTAL DE CUADRA 2 ---
            int trees = 0;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_UrbW_1", "Cuadra2_FacetedTree_0", 0,
                s.TreeBark, s.LeafMid, s.LeafSun, s.LeafDeep, s.LeafOlive)) trees++;

            // Árbol de balance con cantero en vereda Oeste (despejado de entradas y cordón)
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Cuadra2_FacetedTree_1", new Vector3(-72.10f, 0.20f, 19.20f), 1,
                s.TreeBark, s.LeafMid, s.LeafSun, s.LeafDeep, s.LeafOlive,
                createPlanter: true, matRim: s.PlanterConcrete, matSoil: s.PlanterSoil);
            trees++;

            // Luminarias: 3 existentes en vereda Este + 1 de balance en vereda Oeste (máximo 4)
            int lamps = 0;
            string[] c2Lamps = { "Lamp_UrbW_0", "Lamp_UrbW_1", "Lamp_UrbW_2" };
            for (int i = 0; i < c2Lamps.Length; i++)
            {
                if (CityPolishToolkit.AlignLampLightAndBulb(
                    lampsRoot, c2Lamps[i], -66.5f,
                    $"Cuadra2_LampBulb_{i}", $"Cuadra2_StreetLampLight_{i}",
                    s.SodiumBulb, 9.5f, UrbanSodiumColor, 88f))
                    lamps++;
            }
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Cuadra2_West_0", new Vector3(-72.10f, CityPolishToolkit.SidewalkTopY, 26.0f), 270f, -66.5f,
                "Cuadra2_LampBulb_3", "Cuadra2_StreetLampLight_3",
                s.SodiumBulb, 9.5f, UrbanSodiumColor, 88f) != null)
                lamps++;

            // Parches orgánicos de asfalto sin cortar línea central (-66.5) ni línea de estacionamiento (-64.4)
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C2_AsphaltPatch_0", new Vector3(-68.65f, 0f, 15.8f), new Vector3(1.60f, 2.25f, 1f), 16f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C2_AsphaltPatch_1", new Vector3(-65.45f, 0f, 28.6f), new Vector3(1.40f, 2.05f, 1f), -19f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C2_AsphaltPatch_2", new Vector3(-68.40f, 0f, 36.4f), new Vector3(1.55f, 1.95f, 1f), 27f);

            // Alcantarillas en cordón Este (x = -62.32, flush sobre asfalto)
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C2_SewerGrate_0", new Vector3(-62.32f, 0f, 12.0f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C2_SewerGrate_1", new Vector3(-62.32f, 0f, 24.5f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C2_SewerGrate_2", new Vector3(-62.32f, 0f, 39.2f));

            // Volantes al ras del fuste en 2 postes (cara -X mirando hacia la calle)
            CityPolishToolkit.PlaceLampFlyer(intRoot, "C2_LampFlyer_0", "Lamp_UrbW_0", -1f, 1.48f, -2f);
            CityPolishToolkit.PlaceLampFlyer(intRoot, "C2_LampFlyer_1", "Lamp_UrbW_1", -1f, 1.60f, 3f);

            // Collarines en señales verticales
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_cuadra_2", s.PostCollar);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_cuadra_2_0", s.PostCollar);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Urb_NS_West", s.PostCollar);

            // Caja eléctrica con caño en fachada Este (entre DeptoB y Rotisería)
            CityPolishToolkit.PlaceUtilityBoxWithConduit(intRoot, "C2_UtilityBox_East", -58.30f, -1f, 33.45f, s.UtilityMetal, s.ConduitPipe);

            // Cajones de verdura / madera pegados a la Verdulería (sin invadir pasillo peatonal)
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Verduleria_Pallet", new Vector3(-58.78f, CityPolishToolkit.SidewalkTopY, 23.65f), new Vector3(0.68f, 0.10f, 1.05f), 0f, s.Pallet);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Verduleria_CrateA", new Vector3(-58.76f, CityPolishToolkit.SidewalkTopY + 0.10f, 23.40f), new Vector3(0.46f, 0.30f, 0.40f), 4f, s.CrateGreen);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Verduleria_CrateB", new Vector3(-58.76f, CityPolishToolkit.SidewalkTopY + 0.10f, 23.88f), new Vector3(0.46f, 0.30f, 0.40f), -6f, s.CrateRed);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Verduleria_CrateTop", new Vector3(-58.76f, CityPolishToolkit.SidewalkTopY + 0.40f, 23.62f), new Vector3(0.44f, 0.28f, 0.38f), 8f, s.CrateGreen);

            // Cajas junto a Rotisería (x = -58.78, z = 34.45)
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Rotiseria_Box0", new Vector3(-58.78f, CityPolishToolkit.SidewalkTopY, 34.35f), new Vector3(0.44f, 0.38f, 0.46f), -9f, s.Cardboard);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C2_Rotiseria_Box1", new Vector3(-58.78f, CityPolishToolkit.SidewalkTopY, 34.86f), new Vector3(0.38f, 0.30f, 0.38f), 11f, s.CrateRed);

            // Macetón junto a entrada de Peluquería (vereda Oeste) + tacho de balance
            CityPolishToolkit.PlacePlanterWithBush(intRoot, "C2_Peluqueria_Planter", new Vector3(-74.18f, CityPolishToolkit.SidewalkTopY, 38.75f), s.PlanterConcrete, s.PlanterSoil, s.LeafMid, 2);
            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Cuadra2_West_0", new Vector3(-72.10f, CityPolishToolkit.SidewalkTopY, 31.2f), 270f);

            // Cartel Sign_Feria con WorldTextDepthTested + respaldo de chapa
            CityPolishToolkit.UpgradeExistingWorldSign(intRoot, "Sign_Feria", s.SignGreen, s.SignTrimWood, 2.30f, 0.65f, 0.055f);

            return $"Cuadra2 OK(mats={matsVaried}, arch={archPieces}, trees={trees}, lamps={lamps})";
        }

        // =====================================================================
        // CUADRA 3 — TRAMO NORTE RESIDENCIAL E INSTITUCIONAL (Urb_NS_East Norte)
        // =====================================================================
        private static string ApplyCuadra3(GameObject c3Root, SharedPalette s, DistrictPalette m)
        {
            var facadesRoot = new GameObject("Cuadra3_Facades_Root");
            facadesRoot.transform.SetParent(c3Root.transform, false);
            var comisariaWallRoot = new GameObject("Cuadra3_ComisariaPerimeter_Root");
            comisariaWallRoot.transform.SetParent(c3Root.transform, false);
            var intRoot = new GameObject("Cuadra3_Integration_Root");
            intRoot.transform.SetParent(c3Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Cuadra3");
            lampsRoot.transform.SetParent(c3Root.transform, false);

            int matsVaried = 0;
            int archPieces = 0;

            // --- VEREDA OESTE (Bld3D_U_NC_E_0..3, Sur a Norte) ---
            // 0: LocalA — FARMACIA (revoque blanco roto + toldo verde esmeralda/blanco)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_NC_E_0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterMint", m.PlasterOffWhite },
                { "Mat_Bld_AwningBlue", m.AwningEmerald },
                { "Mat_Bld_AwningWhite", m.AwningWhiteClean },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_NC_E_0", "C3_Farmacia", "FARMACIA", false,
                s.PlinthDark, s.FrameDark, s.FrameCream, s.Shutter, s.Cornice, s.Threshold, s.Handle,
                m.SignEmerald, s.SignTrimBrass, new Color(0.96f, 0.99f, 0.96f), hasShutterBox: true, signWidth: 2.95f);

            // 1: DeptoB — revoque gris cálido con zócalo granito y cornisas marcadas
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_NC_E_1", new Dictionary<string, Material>
            {
                { "Mat_Bld_BrickWarm", m.PlasterWarmGray },
                { "Mat_Bld_Concrete", m.BaseStoneDark },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_NC_E_1", "C3_DeptoW1", 'B',
                s.PlinthDark, s.FrameDark, s.ShutterDark, s.Cornice, s.Threshold, s.Handle);

            // 2: LocalB — LIBRERÍA (revoque azul pizarra suave + toldo azul marino/crema)
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_NC_E_2", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", m.PlasterSlateBlue },
                { "Mat_Bld_AwningRed", m.AwningNavy },
                { "Mat_Bld_AwningWhite", m.AwningCream },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_NC_E_2", "C3_Libreria", "LIBRERIA", true,
                s.PlinthWarm, s.FrameWood, s.FrameCream, s.ShutterDark, s.Cornice, s.Threshold, s.Handle,
                s.SignNavy, s.SignTrimWood, new Color(0.98f, 0.94f, 0.82f), hasShutterBox: true, signWidth: 2.85f);

            // 3: DeptoC — ladrillo gastado / ocre pálido con marcos oscuros
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_NC_E_3", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterSalmon", m.PlasterPaleOchre },
                { "Mat_Bld_Concrete", m.BaseStoneWarm },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildDeptoUrbanoFacade(
                facadesRoot, "Bld3D_U_NC_E_3", "C3_DeptoW3", 'C',
                s.PlinthDark, s.FrameDark, s.ShutterDark, s.Cornice, s.Threshold, s.Handle);

            // --- VEREDA ESTE: Bld3D_U_NE_W0 (GESTORÍA / BAR DE ESQUINA) ---
            matsVaried += CityPolishToolkit.OverrideBuildingMaterials("Bld3D_U_NE_W0", new Dictionary<string, Material>
            {
                { "Mat_Bld_PlasterOchre", m.PlasterPiedraParisC3 },
                { "Mat_Bld_AwningRed", m.AwningForestDark },
                { "Mat_Bld_AwningWhite", m.AwningCream },
                { "Mat_Bld_GlassLit", s.GlassLit },
                { "Mat_Bld_GlassDark", s.GlassDark },
            });
            archPieces += CityPolishToolkit.BuildLocalComercialFacade(
                facadesRoot, "Bld3D_U_NE_W0", "C3_BarEsquina", "GESTORIA - BAR", true,
                s.PlinthDark, s.FrameWood, s.FrameDark, s.Shutter, s.Cornice, s.Threshold, s.Handle,
                s.SignGreen, s.SignTrimBrass, new Color(0.98f, 0.93f, 0.78f), hasShutterBox: true, signWidth: 3.45f);

            // --- VEREDA ESTE: REMATE COHERENTE DE COMISARÍA (z = 57.5 .. 77.6, x = -25.80) ---
            archPieces += BuildComisariaPerimeterWall(comisariaWallRoot, s, m);

            // --- INTEGRACIÓN AMBIENTAL DE CUADRA 3 ---
            int trees = 0;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_UrbE_4", "Cuadra3_FacetedTree_0", 1,
                s.TreeBark, s.LeafMid, s.LeafSun, s.LeafDeep, s.LeafOlive)) trees++;

            // Árbol facetado con cantero en vereda Este (continuidad visual desde cuadra_1 hacia cuadra_3)
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Cuadra3_FacetedTree_1", new Vector3(-28.45f, 0.20f, 60.50f), 0,
                s.TreeBark, s.LeafMid, s.LeafSun, s.LeafDeep, s.LeafOlive,
                createPlanter: true, matRim: s.PlanterConcrete, matSoil: s.PlanterSoil);
            trees++;

            // Luminarias: 3 existentes en vereda Oeste + 1 de balance en vereda Este (máximo 4)
            int lamps = 0;
            string[] c3Lamps = { "Lamp_UrbE_3", "Lamp_UrbE_4", "Lamp_UrbE_5" };
            for (int i = 0; i < c3Lamps.Length; i++)
            {
                if (CityPolishToolkit.AlignLampLightAndBulb(
                    lampsRoot, c3Lamps[i], -34.0f,
                    $"Cuadra3_LampBulb_{i}", $"Cuadra3_StreetLampLight_{i}",
                    s.SodiumBulb, 9.5f, UrbanSodiumColor, 88f))
                    lamps++;
            }
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Cuadra3_East_0", new Vector3(-28.55f, CityPolishToolkit.SidewalkTopY, 68.0f), 90f, -34.0f,
                "Cuadra3_LampBulb_3", "Cuadra3_StreetLampLight_3",
                s.SodiumBulb, 9.5f, UrbanSodiumColor, 88f) != null)
                lamps++;

            // Parches orgánicos de asfalto sin cortar línea central (-34.0) ni línea de estacionamiento (-36.1)
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C3_AsphaltPatch_0", new Vector3(-31.75f, 0f, 61.5f), new Vector3(1.55f, 2.20f, 1f), -14f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C3_AsphaltPatch_1", new Vector3(-37.25f, 0f, 69.5f), new Vector3(1.45f, 2.00f, 1f), 22f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "C3_AsphaltPatch_2", new Vector3(-31.60f, 0f, 80.5f), new Vector3(1.65f, 1.95f, 1f), -26f);

            // Alcantarillas en cordón Oeste (x = -38.16)
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C3_SewerGrate_0", new Vector3(-38.16f, 0f, 59.8f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C3_SewerGrate_1", new Vector3(-38.16f, 0f, 72.0f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "C3_SewerGrate_2", new Vector3(-38.16f, 0f, 84.8f));

            // Volantes al ras del fuste en 2 postes (cara +X hacia la calle)
            CityPolishToolkit.PlaceLampFlyer(intRoot, "C3_LampFlyer_0", "Lamp_UrbE_3", +1f, 1.50f, -2f);
            CityPolishToolkit.PlaceLampFlyer(intRoot, "C3_LampFlyer_1", "Lamp_UrbE_5", +1f, 1.58f, 3f);

            // Collarines en señales verticales
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_cuadra_3", s.PostCollar);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_cuadra_3_0", s.PostCollar);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Urb_NS_East", s.PostCollar);

            // Caja eléctrica con caño en fachada Oeste (entre DeptoB y Librería)
            CityPolishToolkit.PlaceUtilityBoxWithConduit(intRoot, "C3_UtilityBox_West", -42.20f, +1f, 73.50f, s.UtilityMetal, s.ConduitPipe);

            // Props sobrios: tacho en vereda Este, cajas junto a Librería
            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Cuadra3_East_0", new Vector3(-28.55f, CityPolishToolkit.SidewalkTopY, 75.0f), 90f);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C3_Libreria_Box0", new Vector3(-41.72f, CityPolishToolkit.SidewalkTopY, 74.15f), new Vector3(0.42f, 0.36f, 0.44f), 8f, s.Cardboard);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "C3_Libreria_Box1", new Vector3(-41.74f, CityPolishToolkit.SidewalkTopY + 0.36f, 74.18f), new Vector3(0.34f, 0.26f, 0.36f), -12f, s.Cardboard);

            // Arreglar Sign_Comisaria (montar al ras del parapeto azul superior Este de Bld3D_U_NE_Comisaria, sin flotar sobre vereda ni tapar ventanas)
            var signComGo = GameObject.Find("Sign_Comisaria");
            if (signComGo != null)
            {
                signComGo.transform.position = new Vector3(-9.65f, 7.00f, 66.00f);
                signComGo.transform.rotation = Quaternion.Euler(0f, 270f, 0f);
                EditorUtility.SetDirty(signComGo);
            }
            CityPolishToolkit.UpgradeExistingWorldSign(intRoot, "Sign_Comisaria", m.ComisariaGateBlue, s.SignTrimBrass, 3.60f, 0.72f, 0.062f);

            return $"Cuadra3 OK(mats={matsVaried}, arch={archPieces}, trees={trees}, lamps={lamps})";
        }

        // =====================================================================
        // REMATE PERIMETRAL COMPLETO DE COMISARÍA (4 LADOS CERRADOS EN U_NE)
        // =====================================================================
        private static int BuildComisariaPerimeterWall(GameObject parent, SharedPalette s, DistrictPalette m)
        {
            int count = 0;
            const float westX = -25.80f;  // Alineado a la línea municipal de Bld3D_U_NE_W0 (deja 3.7m de vereda libre)
            const float eastX = -9.50f;   // Alineado al frente Este de Bld3D_U_NE_Comisaria y Bld3D_U_NE_N0
            const float southZ = 57.60f;  // Alineado a 3.6m del cordón Sur (z = 54.00)
            const float northZ = 77.60f;  // Límite Norte del predio, lindero a Bld3D_U_NE_W0 y Bld3D_U_NE_N0
            const float baseY = CityPolishToolkit.SidewalkTopY;
            const float wallHeight = 1.18f;
            const float fenceTopY = baseY + 2.58f;

            // 0. Patio interno de Comisaría (piso diferenciado dentro del perímetro cerrado)
            CityPolishToolkit.CreateBox(
                parent, "Comisaria_Courtyard_Floor",
                new Vector3((westX + eastX) * 0.5f, baseY + 0.004f, (southZ + northZ) * 0.5f),
                new Vector3(eastX - westX - 0.16f, 0.008f, northZ - southZ - 0.16f),
                m.BaseConcreteGray);
            count++;

            // 1. LADO OESTE (cuadra_3, X = -25.80): Tramo Sur + Portón Vehicular Cerrado + Tramo Norte
            count += BuildFenceSegmentAlongZ(parent, "WestSouth", westX, southZ, 64.60f, baseY, wallHeight, fenceTopY, s, m);
            count += BuildFenceSegmentAlongZ(parent, "WestNorth", westX, 69.80f, northZ, baseY, wallHeight, fenceTopY, s, m);

            // Pilares Oeste
            float[] westPillarZs = { southZ, 61.10f, 64.60f, 69.80f, 73.70f, northZ };
            for (int i = 0; i < westPillarZs.Length; i++)
                count += BuildComisariaPillar(parent, $"West_{i}", westX, westPillarZs[i], baseY, s, m);

            // Portón metálico vehicular de servicio cerrado (z = 64.8 .. 69.6) con collider sólido
            const float gateZMid = 67.20f;
            const float gateWidth = 4.76f;
            const float gateHeight = 2.48f;
            CityPolishToolkit.CreateBox(parent, "Comisaria_ServiceGate_Body", new Vector3(westX + 0.04f, baseY + gateHeight * 0.5f + 0.02f, gateZMid), new Vector3(0.12f, gateHeight, gateWidth), m.ComisariaGateBlue, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Comisaria_ServiceGate_CenterSeam", new Vector3(westX - 0.03f, baseY + gateHeight * 0.5f + 0.02f, gateZMid), new Vector3(0.05f, gateHeight, 0.08f), s.FrameDark);
            CityPolishToolkit.CreateBox(parent, "Comisaria_ServiceGate_TopFrame", new Vector3(westX - 0.02f, baseY + gateHeight + 0.04f, gateZMid), new Vector3(0.18f, 0.12f, gateWidth + 0.10f), s.FrameDark);
            CityPolishToolkit.CreateBox(parent, "Comisaria_ServiceGate_Stripe", new Vector3(westX - 0.03f, baseY + 1.28f, gateZMid), new Vector3(0.03f, 0.16f, gateWidth - 0.16f), m.AwningWhiteClean);
            count += 4;

            // Cartel institucional de chapa sobre el portón vehicular (WorldTextDepthTested)
            count += CityPolishToolkit.BuildFacadeSign(
                parent, "Sign_Comisaria_Anexo", "COMISARIA 4a - SALIDA PATRULLEROS",
                westX - 0.06f, -1f, gateZMid, baseY + 2.98f, 4.90f, 0.52f,
                m.ComisariaGateBlue, s.Cornice, new Color(0.96f, 0.98f, 1.00f), charSize: 0.036f);

            // 2. LADO SUR (Z = 57.60): Cierra por completo el frente Sur desde esquina SO (-25.80) hasta SE (-9.50)
            count += BuildFenceSegmentAlongX(parent, "South", southZ, westX, eastX, baseY, wallHeight, fenceTopY, s, m);
            float[] southPillarXs = { -21.72f, -17.65f, -13.58f, eastX };
            for (int i = 0; i < southPillarXs.Length; i++)
                count += BuildComisariaPillar(parent, $"South_{i}", southPillarXs[i], southZ, baseY, s, m);

            // 3. LADO ESTE (Av_NS_North, X = -9.50): Alas Sur y Norte conectando con la fachada de Bld3D_U_NE_Comisaria (z = 61.01..70.99 queda libre para acceso principal y ComisariaExitSpawn)
            count += BuildFenceSegmentAlongZ(parent, "EastSouth", eastX, southZ, 61.10f, baseY, wallHeight, fenceTopY, s, m);
            count += BuildComisariaPillar(parent, "EastSouth_Join", eastX, 61.10f, baseY, s, m);
            // Retorno corto para cerrar 100% contra el muro de Bld3D_U_NE_Comisaria
            count += BuildFenceSegmentAlongX(parent, "EastSouth_Return", 61.10f, -10.55f, eastX, baseY, wallHeight, fenceTopY, s, m);

            count += BuildFenceSegmentAlongZ(parent, "EastNorth", eastX, 70.90f, northZ, baseY, wallHeight, fenceTopY, s, m);
            count += BuildComisariaPillar(parent, "EastNorth_Join", eastX, 70.90f, baseY, s, m);
            count += BuildFenceSegmentAlongX(parent, "EastNorth_Return", 70.90f, -10.55f, eastX, baseY, wallHeight, fenceTopY, s, m);
            count += BuildComisariaPillar(parent, "EastNorth_Mid", eastX, 74.25f, baseY, s, m);
            count += BuildComisariaPillar(parent, "EastNorth_Corner", eastX, northZ, baseY, s, m);

            // 4. LADO NORTE (Z = 77.60): Cierra el fondo Norte entre Bld3D_U_NE_W0 y Bld3D_U_NE_N0
            count += BuildFenceSegmentAlongX(parent, "North", northZ, westX, eastX, baseY, wallHeight, fenceTopY, s, m);
            float[] northPillarXs = { -21.72f, -17.65f, -13.58f };
            for (int i = 0; i < northPillarXs.Length; i++)
                count += BuildComisariaPillar(parent, $"North_{i}", northPillarXs[i], northZ, baseY, s, m);

            // Bolardos discretos flanqueando el portón + 2 macetones con arbusto facetado
            float[] bollardZs = { 64.45f, 69.95f };
            for (int i = 0; i < bollardZs.Length; i++)
            {
                var bol = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bol.name = $"Comisaria_Bollard_{i}";
                bol.transform.SetParent(parent.transform, false);
                bol.transform.position = new Vector3(westX - 0.55f, baseY + 0.36f, bollardZs[i]);
                bol.transform.localScale = new Vector3(0.16f, 0.36f, 0.16f);
                bol.GetComponent<Renderer>().sharedMaterial = s.FrameDark;
                UnityEngine.Object.DestroyImmediate(bol.GetComponent<Collider>());
                count++;
            }

            CityPolishToolkit.PlacePlanterWithBush(parent, "Comisaria_Planter_South", new Vector3(westX - 0.48f, baseY, 63.45f), s.PlanterConcrete, s.PlanterSoil, s.LeafDeep, 1);
            CityPolishToolkit.PlacePlanterWithBush(parent, "Comisaria_Planter_North", new Vector3(westX - 0.48f, baseY, 71.15f), s.PlanterConcrete, s.PlanterSoil, s.LeafMid, 2);
            count += 6;

            return count;
        }

        private static int BuildComisariaPillar(GameObject parent, string tag, float px, float pz, float baseY, SharedPalette s, DistrictPalette m)
        {
            CityPolishToolkit.CreateBox(parent, $"Comisaria_Pillar_{tag}", new Vector3(px, baseY + 1.36f, pz), new Vector3(0.42f, 2.74f, 0.42f), m.ComisariaWallPlaster, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_PillarPlinth_{tag}", new Vector3(px, baseY + 0.23f, pz), new Vector3(0.46f, 0.48f, 0.46f), s.PlinthDark);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_PillarCap_{tag}", new Vector3(px, baseY + 2.78f, pz), new Vector3(0.50f, 0.10f, 0.50f), s.Cornice);
            return 3;
        }

        private static int BuildFenceSegmentAlongZ(GameObject parent, string tag, float wallX, float zA, float zB, float baseY, float wallHeight, float fenceTopY, SharedPalette s, DistrictPalette m)
        {
            int count = 0;
            float zMid = (zA + zB) * 0.5f;
            float zLen = zB - zA;

            CityPolishToolkit.CreateBox(parent, $"Comisaria_Plinth_{tag}", new Vector3(wallX, baseY + 0.22f, zMid), new Vector3(0.32f, 0.46f, zLen), s.PlinthDark);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_Wall_{tag}", new Vector3(wallX, baseY + wallHeight * 0.5f, zMid), new Vector3(0.28f, wallHeight, zLen), m.ComisariaWallPlaster, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_WallCap_{tag}", new Vector3(wallX, baseY + wallHeight + 0.04f, zMid), new Vector3(0.36f, 0.08f, zLen + 0.04f), s.Cornice);

            float railBotY = baseY + wallHeight + 0.20f;
            float railTopY = fenceTopY - 0.10f;
            CityPolishToolkit.CreateBox(parent, $"Comisaria_FenceRailBot_{tag}", new Vector3(wallX, railBotY, zMid), new Vector3(0.06f, 0.06f, zLen), s.FrameDark);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_FenceRailTop_{tag}", new Vector3(wallX, railTopY, zMid), new Vector3(0.06f, 0.06f, zLen), s.FrameDark);
            count += 5;

            float barH = fenceTopY - (baseY + wallHeight + 0.08f);
            float barMidY = baseY + wallHeight + 0.08f + barH * 0.5f;
            int barIdx = 0;
            for (float z = zA + 0.35f; z < zB - 0.25f; z += 0.40f)
            {
                CityPolishToolkit.CreateBox(parent, $"Comisaria_Bar_{tag}_{barIdx++}", new Vector3(wallX, barMidY, z), new Vector3(0.035f, barH, 0.035f), s.FrameDark);
                count++;
            }
            return count;
        }

        private static int BuildFenceSegmentAlongX(GameObject parent, string tag, float wallZ, float xA, float xB, float baseY, float wallHeight, float fenceTopY, SharedPalette s, DistrictPalette m)
        {
            int count = 0;
            float xMid = (xA + xB) * 0.5f;
            float xLen = xB - xA;

            CityPolishToolkit.CreateBox(parent, $"Comisaria_Plinth_{tag}", new Vector3(xMid, baseY + 0.22f, wallZ), new Vector3(xLen, 0.46f, 0.32f), s.PlinthDark);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_Wall_{tag}", new Vector3(xMid, baseY + wallHeight * 0.5f, wallZ), new Vector3(xLen, wallHeight, 0.28f), m.ComisariaWallPlaster, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_WallCap_{tag}", new Vector3(xMid, baseY + wallHeight + 0.04f, wallZ), new Vector3(xLen + 0.04f, 0.08f, 0.36f), s.Cornice);

            float railBotY = baseY + wallHeight + 0.20f;
            float railTopY = fenceTopY - 0.10f;
            CityPolishToolkit.CreateBox(parent, $"Comisaria_FenceRailBot_{tag}", new Vector3(xMid, railBotY, wallZ), new Vector3(xLen, 0.06f, 0.06f), s.FrameDark);
            CityPolishToolkit.CreateBox(parent, $"Comisaria_FenceRailTop_{tag}", new Vector3(xMid, railTopY, wallZ), new Vector3(xLen, 0.06f, 0.06f), s.FrameDark);
            count += 5;

            float barH = fenceTopY - (baseY + wallHeight + 0.08f);
            float barMidY = baseY + wallHeight + 0.08f + barH * 0.5f;
            int barIdx = 0;
            for (float x = xA + 0.35f; x < xB - 0.25f; x += 0.40f)
            {
                CityPolishToolkit.CreateBox(parent, $"Comisaria_Bar_{tag}_{barIdx++}", new Vector3(x, barMidY, wallZ), new Vector3(0.035f, barH, 0.035f), s.FrameDark);
                count++;
            }
            return count;
        }

        // =====================================================================
        // LIMPIEZA DE CARTELES NEÓN FLOTANTES HEREDADOS EN PLAZA R_SW
        // =====================================================================
        public static int DisableFloatingPlazaArtifacts()
        {
            int disabled = 0;
            var allT = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allT.Length; i++)
            {
                var t = allT[i];
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                string n = t.name;

                // Carteles neón legacy de Hito 6 que flotaban sobre la plaza de Ricos (R_SW)
                if (n.IndexOf("Boliche_Neon_Sign", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Boliche_Neon_Body", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                    disabled++;
                    continue;
                }

                // Red de seguridad: cualquier objeto suelto con material NeonPink/NeonCyan flotando sobre la plaza R_SW (x=8..28, z=10..42, y>3.2)
                var p = t.position;
                if (p.x >= 8f && p.x <= 28f && p.z >= 10f && p.z <= 42f && p.y >= 3.2f)
                {
                    if (n.StartsWith("Bld_R_SW_") || n.StartsWith("Bld3D_")) continue;
                    var mr = t.GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        string mn = mr.sharedMaterial.name;
                        if (mn.IndexOf("Neon", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Pink", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Cyan", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                            mn.IndexOf("Magenta", System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            t.gameObject.SetActive(false);
                            EditorUtility.SetDirty(t.gameObject);
                            disabled++;
                        }
                    }
                }
            }
            return disabled;
        }

        // =====================================================================
        // STATIC BATCHING ADICIONAL EN EDIFICIOS/PROPS EXISTENTES DE C2/C3
        // =====================================================================
        private static int MarkExistingBlockEnvironmentStatic()
        {
            int marked = 0;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

            string[] targets =
            {
                "Lamp_UrbW_0", "Lamp_UrbW_1", "Lamp_UrbW_2",
                "Lamp_UrbE_3", "Lamp_UrbE_4", "Lamp_UrbE_5",
                "Trash_UrbE_4",
                "Sign_P_cuadra_2", "Sign_NoPark_cuadra_2_0", "Sign_OneWay_Road_Urb_NS_West",
                "Sign_P_cuadra_3", "Sign_NoPark_cuadra_3_0", "Sign_OneWay_Road_Urb_NS_East",
                "Tree_UrbW_1_PlanterRim", "Tree_UrbW_1_PlanterSoil",
                "Tree_UrbE_4_PlanterRim", "Tree_UrbE_4_PlanterSoil",
            };

            foreach (var name in targets)
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                var rends = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    GameObjectUtility.SetStaticEditorFlags(rends[i].gameObject, flags);
                    marked++;
                }
            }
            return marked;
        }

        // =====================================================================
        // PALETAS DE MATERIALES (REUTILIZACIÓN + VARIANTES BARRIO URBANO)
        // =====================================================================
        private struct SharedPalette
        {
            public Texture2D TexPlaster;
            public Material PlinthDark, PlinthWarm, Threshold, FrameDark, FrameWood, FrameCream, Cornice;
            public Material Shutter, ShutterDark, GlassLit, GlassDark, Handle;
            public Material SignDark, SignBurgundy, SignGreen, SignNavy, SignTrimBrass, SignTrimWood;
            public Material TreeBark, LeafMid, LeafSun, LeafDeep, LeafOlive;
            public Material SodiumBulb, PostCollar, ConduitPipe, PlanterConcrete, PlanterSoil;
            public Material Cardboard, CrateGreen, CrateRed, Pallet, UtilityMetal;
        }

        private struct DistrictPalette
        {
            public Material PlasterSandWarm, PlasterOliveLight, PlasterBrickGray, PlasterMustardSoft;
            public Material PlasterSkySlate, PlasterPiedraGris, PlasterSalmonMuted, PlasterCreamWarm;
            public Material PlasterOffWhite, PlasterWarmGray, PlasterSlateBlue, PlasterPaleOchre, PlasterPiedraParisC3;
            public Material BaseStoneWarm, BaseConcreteGray, BaseStoneDark;
            public Material AwningGreen, AwningBurgundy, AwningCobalt, AwningCrimson, AwningEmerald, AwningNavy, AwningForestDark;
            public Material AwningCream, AwningWhiteClean;
            public Material SignEmerald, ComisariaWallPlaster, ComisariaGateBlue;
        }

        private static SharedPalette LoadSharedMaterials()
        {
            return new SharedPalette
            {
                TexPlaster = CityPolishToolkit.LoadSharedTexture("Tex_C1_PlasterStucco.png"),
                PlinthDark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlinthDark.mat"),
                PlinthWarm = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlinthWarm.mat"),
                Threshold = CityPolishToolkit.LoadSharedMaterial("Mat_C1_ThresholdStone.mat"),
                FrameDark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_FrameIron.mat"),
                FrameWood = CityPolishToolkit.LoadSharedMaterial("Mat_C1_FrameWood.mat"),
                FrameCream = CityPolishToolkit.LoadSharedMaterial("Mat_C1_FrameCream.mat"),
                Cornice = CityPolishToolkit.LoadSharedMaterial("Mat_C1_CorniceStone.mat"),
                Shutter = CityPolishToolkit.LoadSharedMaterial("Mat_C1_ShutterBox.mat"),
                ShutterDark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_ShutterBoxDark.mat"),
                GlassLit = CityPolishToolkit.LoadSharedMaterial("Mat_C1_GlassLit.mat"),
                GlassDark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_GlassDark.mat"),
                Handle = CityPolishToolkit.LoadSharedMaterial("Mat_C1_MetalHandle.mat"),
                SignDark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignBoardDark.mat"),
                SignBurgundy = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignBoardBurgundy.mat"),
                SignGreen = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignBoardGreen.mat"),
                SignNavy = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignBoardNavy.mat"),
                SignTrimBrass = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignTrimBrass.mat"),
                SignTrimWood = CityPolishToolkit.LoadSharedMaterial("Mat_C1_SignTrimWood.mat"),
                TreeBark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_TreeBark.mat"),
                LeafMid = CityPolishToolkit.LoadSharedMaterial("Mat_C1_LeafMid.mat"),
                LeafSun = CityPolishToolkit.LoadSharedMaterial("Mat_C1_LeafSun.mat"),
                LeafDeep = CityPolishToolkit.LoadSharedMaterial("Mat_C1_LeafDeep.mat"),
                LeafOlive = CityPolishToolkit.LoadSharedMaterial("Mat_C1_LeafOlive.mat"),
                SodiumBulb = CityPolishToolkit.LoadSharedMaterial("Mat_Cuadra1_SodiumBulb.mat"),
                PostCollar = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PostCollar.mat"),
                ConduitPipe = CityPolishToolkit.LoadSharedMaterial("Mat_C1_ConduitPipe.mat"),
                PlanterConcrete = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlanterConcrete.mat"),
                PlanterSoil = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlanterSoil.mat"),
                Cardboard = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_CardboardBox.mat"),
                CrateGreen = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_CrateGreen.mat"),
                CrateRed = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_CrateRed.mat"),
                Pallet = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_Pallet.mat"),
                UtilityMetal = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_UtilityMetal.mat"),
            };
        }

        private static DistrictPalette CreateDistrictMaterials(SharedPalette s)
        {
            var tiling = new Vector2(2f, 2f);
            return new DistrictPalette
            {
                // Paleta Cuadra 2 (comercial popular porteña, 0 clones)
                PlasterSandWarm = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterSandWarm", s.TexPlaster, tiling, new Color(0.84f, 0.77f, 0.64f), 0.08f),
                PlasterOliveLight = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterOliveLight", s.TexPlaster, tiling, new Color(0.67f, 0.74f, 0.56f), 0.08f),
                PlasterBrickGray = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterBrickGray", s.TexPlaster, tiling, new Color(0.60f, 0.57f, 0.55f), 0.09f),
                PlasterMustardSoft = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterMustardSoft", s.TexPlaster, tiling, new Color(0.83f, 0.67f, 0.39f), 0.08f),
                PlasterSkySlate = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterSkySlate", s.TexPlaster, tiling, new Color(0.64f, 0.74f, 0.80f), 0.08f),
                PlasterPiedraGris = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterPiedraGris", s.TexPlaster, tiling, new Color(0.70f, 0.69f, 0.65f), 0.08f),
                PlasterSalmonMuted = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterSalmonMuted", s.TexPlaster, tiling, new Color(0.79f, 0.58f, 0.50f), 0.08f),
                PlasterCreamWarm = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterCreamWarm", s.TexPlaster, tiling, new Color(0.89f, 0.84f, 0.75f), 0.08f),

                // Paleta Cuadra 3 (residencial e institucional sobria, 0 clones)
                PlasterOffWhite = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterOffWhite", s.TexPlaster, tiling, new Color(0.88f, 0.88f, 0.85f), 0.09f),
                PlasterWarmGray = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterWarmGray", s.TexPlaster, tiling, new Color(0.66f, 0.64f, 0.60f), 0.08f),
                PlasterSlateBlue = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterSlateBlue", s.TexPlaster, tiling, new Color(0.54f, 0.63f, 0.72f), 0.08f),
                PlasterPaleOchre = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterPaleOchre", s.TexPlaster, tiling, new Color(0.76f, 0.66f, 0.50f), 0.08f),
                PlasterPiedraParisC3 = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_PlasterPiedraParisC3", s.TexPlaster, tiling, new Color(0.76f, 0.73f, 0.66f), 0.08f),

                // Bases de edificios
                BaseStoneWarm = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_BaseStoneWarm", s.TexPlaster, tiling, new Color(0.62f, 0.59f, 0.54f), 0.10f),
                BaseConcreteGray = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_BaseConcreteGray", s.TexPlaster, tiling, new Color(0.54f, 0.55f, 0.56f), 0.10f),
                BaseStoneDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_BaseStoneDark", s.TexPlaster, tiling, new Color(0.47f, 0.48f, 0.50f), 0.10f),

                // Toldos variados
                AwningGreen = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningGreen", new Color(0.18f, 0.44f, 0.24f), 0.14f),
                AwningBurgundy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningBurgundy", new Color(0.50f, 0.15f, 0.17f), 0.14f),
                AwningCobalt = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningCobalt", new Color(0.16f, 0.36f, 0.62f), 0.14f),
                AwningCrimson = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningCrimson", new Color(0.68f, 0.18f, 0.20f), 0.14f),
                AwningEmerald = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningEmerald", new Color(0.11f, 0.47f, 0.34f), 0.14f),
                AwningNavy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningNavy", new Color(0.15f, 0.27f, 0.46f), 0.14f),
                AwningForestDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningForestDark", new Color(0.14f, 0.33f, 0.22f), 0.14f),
                AwningCream = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningCream", new Color(0.92f, 0.89f, 0.82f), 0.12f),
                AwningWhiteClean = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_AwningWhiteClean", new Color(0.95f, 0.96f, 0.97f), 0.12f),

                // Institucionales / Comisaría
                SignEmerald = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_SignBoardEmerald", new Color(0.10f, 0.36f, 0.26f), 0.22f),
                ComisariaWallPlaster = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Urb_ComisariaWallPlaster", s.TexPlaster, tiling, new Color(0.74f, 0.75f, 0.76f), 0.09f),
                ComisariaGateBlue = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Urb_ComisariaGateBlue", new Color(0.15f, 0.24f, 0.38f), 0.28f),
            };
        }
    }
}
#endif
