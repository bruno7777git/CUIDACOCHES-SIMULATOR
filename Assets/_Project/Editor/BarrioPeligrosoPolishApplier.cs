#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Aplicador idempotente del pulido visual y técnico del Barrio Peligroso
    /// (zone_peligroso_01, zone_peligroso_02 y BusStop_Peligroso / Sign_Peligroso) en Neighborhood_01.unity.
    /// Construye toda la geometría bajo BarrioPeligroso_Polish_Root (exactamente 2 subcontenedores:
    /// Peligroso1_Root y Peligroso2_Root) sin tocar otros barrios, Garito_Interior ni prefabs globales.
    /// </summary>
    public static class BarrioPeligrosoPolishApplier
    {
        public const string RootName = "BarrioPeligroso_Polish_Root";
        private const string DistrictMatDir = CityPolishToolkit.DistrictMatRoot + "/Peligroso";

        private static readonly Color PeligrosoSodiumColor = new Color(1.0f, 0.62f, 0.24f, 1f);
        private static readonly Color PeligrosoWarmAccentColor = new Color(1.0f, 0.56f, 0.20f, 1f);
        private const float LampCullDistance = 88f;
        private const float BaseLampIntensity = 8.6f;
        private const float AccentLampIntensity = 9.2f;
        private const float BaseLampRange = 16.5f;
        private const float AccentLampRange = 18.0f;

        [MenuItem("Cuidacoches/Aplicar Pulido Barrio Peligroso", priority = 12)]
        public static void ApplyFromMenu()
        {
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            Debug.Log($"[BarrioPeligrosoPolishApplier] {summary}");
        }

        public static string ApplyToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";

            CityPolishToolkit.EnsureFolder(DistrictMatDir);

            // Reemplazar contenedor raíz (100% idempotente, sin tocar otros barrios ni Garito_Interior)
            var existing = GameObject.Find(RootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var root = new GameObject(RootName);

            var p1Root = new GameObject("Peligroso1_Root");
            p1Root.transform.SetParent(root.transform, false);

            var p2Root = new GameObject("Peligroso2_Root");
            p2Root.transform.SetParent(root.transform, false);

            var shared = LoadSharedMaterials();
            var m = CreateDistrictMaterials(shared);

            string s1 = ApplyPeligroso1(p1Root, shared, m);
            string s2 = ApplyPeligroso2(p2Root, shared, m);

            int staticMarked = CityPolishToolkit.MarkBranchStatic(root);
            UnmarkDynamicCampObjectsStatic(root);
            staticMarked += MarkExistingPeligrosoEnvironmentStatic();

            AssetDatabase.SaveAssets();
            return $"{s1} || {s2} || staticMarked={staticMarked}";
        }

        public static void BatchApplyAndCaptureAfter()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();

            string r1 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZonePeligroso01Spec(), "01_after");
            string r2 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZonePeligroso02Spec(), "01_after");
            CityPolishInspector.CapturePeligrosoLandmarksPerspectives("01_after");

            Directory.CreateDirectory("Assets/Screenshots/pulido-peligroso");
            var sb = new StringBuilder();
            sb.AppendLine("=== STATIC BATCHING AFTER (BARRIO PELIGROSO - 9 BLOQUES JUGABLES) ===");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine(FormatStaticBatching("cuadra_1", -49.5f, -19.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("cuadra_2", -82.0f, -51.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("cuadra_3", -49.5f, -19.0f, 53.0f, 94.0f));
            sb.AppendLine(FormatStaticBatching("zone_ricos_01", 18.0f, 57.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("zone_ricos_02", 40.0f, 88.0f, 53.0f, 94.0f));
            sb.AppendLine(FormatStaticBatching("zone_estadio_01", 20.0f, 62.0f, -17.0f, 2.0f));
            sb.AppendLine(FormatStaticBatching("zone_estadio_02", -8.0f, 21.5f, -66.0f, -16.0f));
            sb.AppendLine(FormatStaticBatching("zone_peligroso_01", -49.5f, -19.0f, -46.0f, -5.0f));
            sb.AppendLine(FormatStaticBatching("zone_peligroso_02", -96.0f, -56.0f, -72.0f, -32.0f));

            string reportPath = "Assets/Screenshots/pulido-peligroso/static_batching_after.txt";
            File.WriteAllText(reportPath, sb.ToString());

            // Diagnóstico de renderers no estáticos en zone_peligroso_02 (solo lectura)
            var diagSb = new StringBuilder();
            diagSb.AppendLine("=== NON-STATIC RENDERERS IN zone_peligroso_02 (x=-96..-56, z=-72..-32) ===");
            var allRends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int nonStaticCount = 0;
            for (int i = 0; i < allRends.Length; i++)
            {
                var r = allRends[i];
                var c = r.bounds.center;
                if (c.x < -96.0f || c.x > -56.0f || c.z < -72.0f || c.z > -32.0f) continue;
                if (r.gameObject.isStatic) continue;
                nonStaticCount++;
                diagSb.AppendLine($"  [{nonStaticCount}] {GetTransformPath(r.transform)} | type={r.GetType().Name} enabled={r.enabled} center={c:F2}");
            }
            diagSb.AppendLine($"Total non-static={nonStaticCount}");
            Debug.Log(diagSb.ToString());

            Debug.Log($"[BarrioPeligrosoPolishApplier.BatchApplyAndCaptureAfter] {summary} || {r1} || {r2}\n{sb}");
        }

        private static string GetTransformPath(Transform t)
        {
            string p = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                p = t.name + "/" + p;
            }
            return p;
        }

        private static string FormatStaticBatching(string blockId, float xMin, float xMax, float zMin, float zMax)
        {
            var rends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int total = 0, isStatic = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                var c = rends[i].bounds.center;
                if (c.x < xMin || c.x > xMax || c.z < zMin || c.z > zMax) continue;
                total++;
                if (rends[i].gameObject.isStatic) isStatic++;
            }
            float pct = total > 0 ? (isStatic * 100f / total) : 100f;
            return $"  {blockId}: Static={isStatic}/{total} ({pct:F1}%) [bounds x={xMin}..{xMax}, z={zMin}..{zMax}]";
        }

        // =====================================================================
        // 1. PELIGROSO 1 (zone_peligroso_01 — Road_Pel_NS_East x=-34.0, z=-45..-6)
        // =====================================================================
        private static string ApplyPeligroso1(GameObject p1Root, SharedPalette s, PeligrosoPalette m)
        {
            var facadesRoot = new GameObject("Pel1_Facades_Root");
            facadesRoot.transform.SetParent(p1Root.transform, false);
            var perimRoot = new GameObject("Pel1_Perimeter_Root");
            perimRoot.transform.SetParent(p1Root.transform, false);
            var intRoot = new GameObject("Pel1_Integration_Root");
            intRoot.transform.SetParent(p1Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Peligroso01");
            lampsRoot.transform.SetParent(p1Root.transform, false);

            const float baseY = CityPolishToolkit.SidewalkTopY;
            int mats = 0, arch = 0, trees = 0, lamps = 0;

            // --- A. Bld_P_NE_BolicheB (frente Oeste x≈-26.96, z=-22.00) ---
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_P_NE_BolicheB", new Dictionary<string, Material>
            {
                { "Mat_Bld_ConcreteDark", m.PlasterCharcoal },
                { "Mat_Bld_StoneTrim", m.StoneWetGrey },
                { "Mat_Bld_MetalDark", m.SheetDark },
                { "Mat_Bld_RoofTar", m.SheetRust },
                { "Mat_Bld_AwningRed", m.AwningBurgundy },
                { "Mat_Bld_GoldTrim", m.IronRusted },
                { "Mat_Bld_NeonCyan", m.NeonCyanDim },
                { "Mat_Bld_NeonAmber", m.NeonAmberDim },
                { "Mat_Bld_GlassDark", m.GlassGrimyDark },
                { "Mat_Bld_GlassLit", m.GlassDimAmber },
            });
            arch += BuildBolicheBRelief(facadesRoot, m);

            // --- B. Bld_P_NE_CasaW0 (frente Oeste x≈-26.76, z=-37.00) y patio P_NE ---
            mats += OverrideCasaMaterials("Bld_P_NE_CasaW0", m.PlasterMoss, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NE_CasaW0", "Pel1_NE_CasaW0", 270f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, true);

            mats += OverrideCasaMaterials("Bld_P_NE_CasaE0", m.PlasterPetrolBlue, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NE_CasaE0", "Pel1_NE_CasaE0", 90f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_NE_CasaE1", m.PlasterTaupeGrimy, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NE_CasaE1", "Pel1_NE_CasaE1", 90f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            // --- C. Cierre perimetral hermético en los 4 lados del patio P_NE (0 huecos para NPCs, 0 invasión vereda) ---
            arch += BuildPneCourtyardEnclosure(perimRoot, baseY, m);

            // --- D. Vereda Oeste (P_NC): diferenciar TODOS Bld_P_NC_E_0..3 (0 clones) + 2 carteles ---
            mats += OverrideCasaMaterials("Bld_P_NC_E_0", m.BrickDarkWorn, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_E_0", "Pel1_NC_E0", 90f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, true);

            mats += OverrideCasaMaterials("Bld_P_NC_E_1", m.PlasterOchreAged, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_E_1", "Pel1_NC_E1", 90f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, true);
            arch += PlaceBuildingFacadeSignAndUtility(facadesRoot, "Bld_P_NC_E_1", "Pel1_Gomeria", "GOMERIA EL TURCO", 90f, 3.65f, 3.45f, 0.56f, m.SignBackingRust, m.SignTrimSteel, new Color(0.96f, 0.88f, 0.68f), 0.036f, m.Galvanized, m.IronRusted, -2.55f);

            mats += OverrideCasaMaterials("Bld_P_NC_E_2", m.PlasterTerracottaMuted, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_E_2", "Pel1_NC_E2", 90f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, true);
            arch += AddSimpleAwningToCasa(facadesRoot, "Bld_P_NC_E_2", "Pel1_NC_E2_Awning", 90f, 2.75f, 3.30f, m.AwningBurgundy, m.IronRusted);

            mats += OverrideCasaMaterials("Bld_P_NC_E_3", m.PlasterPetrolBlue, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_E_3", "Pel1_NC_E3", 90f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, true);
            arch += PlaceBuildingFacadeSignAndUtility(facadesRoot, "Bld_P_NC_E_3", "Pel1_Almacen", "ALMACEN 24HS", 90f, 3.55f, 3.25f, 0.54f, m.SignBackingPetrol, m.SignTrimRust, new Color(0.95f, 0.92f, 0.82f), 0.038f, m.Galvanized, m.IronRusted, 2.45f);

            // --- E. Árboles facetados (reemplazar Tree_AvS_2 + 2 árboles nuevos en explanada NO/NE de P_NE) ---
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_AvS_2", "Pel1_FacetedTree_AvS2", 0,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                scale: 1.00f))
            {
                BuildWornPlanter(intRoot, "Pel1_Planter_AvS2", new Vector3(-20.00f, baseY, -8.20f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
                trees++;
            }
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Pel1_FacetedTree_ApronW", new Vector3(-26.80f, 0.20f, -12.80f), 1,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                createPlanter: false, scale: 0.96f);
            BuildWornPlanter(intRoot, "Pel1_Planter_ApronW", new Vector3(-26.80f, baseY, -12.80f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
            trees++;

            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Pel1_FacetedTree_ApronN", new Vector3(-16.20f, 0.20f, -13.20f), 0,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                createPlanter: false, scale: 0.92f);
            BuildWornPlanter(intRoot, "Pel1_Planter_ApronN", new Vector3(-16.20f, baseY, -13.20f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
            trees++;

            // --- F. Luminarias: EXACTAMENTE 4 PointLight sin sombras (sodio ámbar crudo + acento frente a Boliche) ---
            // Vereda Este de Road_Pel_NS_East es x >= -29.50; Vereda Oeste es x <= -38.50.
            var lamp0 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso01_East_0", new Vector3(-28.95f, baseY, -18.80f), 270f, -34.0f,
                "Pel1_LampBulb_0", "Peligroso01_StreetLampLight_0",
                m.BulbSodium, AccentLampIntensity, PeligrosoWarmAccentColor, LampCullDistance, AccentLampRange);
            if (lamp0 != null) lamps++;

            var lamp1 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso01_East_1", new Vector3(-28.95f, baseY, -31.80f), 270f, -34.0f,
                "Pel1_LampBulb_1", "Peligroso01_StreetLampLight_1",
                m.BulbSodium, BaseLampIntensity, PeligrosoSodiumColor, LampCullDistance, BaseLampRange);
            if (lamp1 != null) lamps++;

            var lamp2 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso01_West_0", new Vector3(-39.05f, baseY, -15.50f), 90f, -34.0f,
                "Pel1_LampBulb_2", "Peligroso01_StreetLampLight_2",
                m.BulbSodium, BaseLampIntensity, PeligrosoSodiumColor, LampCullDistance, BaseLampRange);
            if (lamp2 != null) lamps++;

            var lamp3 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso01_West_1", new Vector3(-39.05f, baseY, -37.20f), 90f, -34.0f,
                "Pel1_LampBulb_3", "Peligroso01_StreetLampLight_3",
                m.BulbSodium, BaseLampIntensity, PeligrosoSodiumColor, LampCullDistance, BaseLampRange);
            if (lamp3 != null) lamps++;

            // --- G. Dressing grounded (calzada, alcantarillas, aceite, volantes, collarines, tambores/cajones/tacho) ---
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel1_AsphaltPatch_0", new Vector3(-31.80f, 0f, -15.20f), new Vector3(1.30f, 1.65f, 1f), 14f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel1_AsphaltPatch_1", new Vector3(-36.20f, 0f, -24.80f), new Vector3(1.25f, 1.80f, 1f), -19f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel1_AsphaltPatch_2", new Vector3(-31.65f, 0f, -38.40f), new Vector3(1.35f, 1.55f, 1f), 22f);

            PlaceOilStain(intRoot, "Pel1_OilStain_0", new Vector3(-30.55f, 0f, -29.20f), new Vector3(1.05f, 1.35f, 1f), 12f, s.OilStain);
            PlaceOilStain(intRoot, "Pel1_OilStain_1", new Vector3(-37.45f, 0f, -19.80f), new Vector3(0.95f, 1.20f, 1f), -25f, s.OilStain);

            CityPolishToolkit.PlaceSewerGrate(intRoot, "Pel1_SewerGrate_0", new Vector3(-29.82f, 0f, -14.80f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "Pel1_SewerGrate_1", new Vector3(-29.82f, 0f, -29.80f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "Pel1_SewerGrate_2", new Vector3(-29.82f, 0f, -40.80f));

            PlaceLampFlyerOnObject(intRoot, "Pel1_Flyer_Lamp1", lamp1, -1f, 1.50f, -5f);
            PlaceLampFlyerOnObject(intRoot, "Pel1_Flyer_Lamp2", lamp2, 1f, 1.44f, 6f);

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_peligroso_01", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_peligroso_01_0", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Pel_NS_East", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_WrongWay_Road_Pel_NS_East", m.IronRusted);

            // Props grounded pegados a línea municipal (0 invasión a NPCs en x=-28.0 ni a vereda/estacionamiento)
            arch += PlaceMetalDrum(intRoot, "Pel1_Drum_Tapial_0", new Vector3(-26.82f, baseY, -28.00f), m.DrumRust, m.IronRusted);
            arch += PlaceMetalDrum(intRoot, "Pel1_Drum_Tapial_1", new Vector3(-26.85f, baseY, -28.72f), m.DrumDark, m.IronRusted);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel1_Pallet_Tapial", new Vector3(-26.82f, baseY, -31.85f), new Vector3(0.72f, 0.14f, 1.15f), 2f, m.WoodWeathered);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel1_Crate_Tapial", new Vector3(-26.84f, baseY + 0.14f, -31.78f), new Vector3(0.46f, 0.36f, 0.48f), -6f, m.CrateAged);

            // Props junto a Gomería (vereda Oeste, pegados a pared x=-41.25)
            arch += PlaceMetalDrum(intRoot, "Pel1_Drum_Gomeria", new Vector3(-40.82f, baseY, -33.40f), m.DrumDark, m.IronRusted);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel1_Crate_Gomeria_0", new Vector3(-40.85f, baseY, -27.20f), new Vector3(0.48f, 0.34f, 0.46f), 5f, m.CrateAged);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel1_Crate_Gomeria_1", new Vector3(-40.85f, baseY + 0.34f, -27.22f), new Vector3(0.44f, 0.32f, 0.42f), -8f, m.WoodWeathered);

            // Tacho de basura municipal en esquina NE de Boliche (despejado de NPCs y tránsito)
            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Peligroso01_Boliche", new Vector3(-27.30f, baseY, -16.85f), 270f);
            arch += 4;

            return $"Peligroso1 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        private static int BuildBolicheBRelief(GameObject parent, PeligrosoPalette m)
        {
            var go = GameObject.Find("Bld_P_NE_BolicheB");
            if (go == null) return 0;

            Bounds fullB = GetRendererBounds(go);
            Bounds wallB = fullB;
            if (TryGetSubmeshWorldBounds(go, "PlasterCharcoal", out Bounds chB) || TryGetSubmeshWorldBounds(go, "ConcreteDark", out chB))
                wallB = chB;

            // Usar el plano real del muro principal (excluyendo la marquesina que sobresale ~1.25m al Oeste)
            float wallX = wallB.min.x;
            float wallCenterX = wallB.center.x;
            float wallSizeX = wallB.size.x;
            float zCenter = wallB.center.z;
            float zMin = wallB.min.z;
            float zMax = wallB.max.z;
            float wallWidth = wallB.size.z;
            float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            // Zócalo oscuro al ras del muro Oeste (respetando entrada central z∈[-23.6, -20.4]) + laterales visibles N/S
            float sLen = Mathf.Max(0.4f, -23.75f - zMin);
            float nLen = Mathf.Max(0.4f, zMax - -20.25f);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel1_Boliche_PlinthS", new Vector3(wallX + 0.04f, baseY, zMin + sLen * 0.5f), 270f, sLen, 0.62f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel1_Boliche_PlinthN", new Vector3(wallX + 0.04f, baseY, zMax - nLen * 0.5f), 270f, nLen, 0.62f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel1_Boliche_PlinthSideN", new Vector3(wallCenterX, baseY, zMax - 0.04f), 0f, wallSizeX, 0.62f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel1_Boliche_PlinthSideS", new Vector3(wallCenterX, baseY, zMin + 0.04f), 180f, wallSizeX, 0.62f, m.PlinthDark, m.StoneWetGrey);

            // Marcos/jambas y dintel metálico de la puerta del Boliche (al ras del muro Oeste)
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_DoorJambS", new Vector3(wallX + 0.04f, baseY + 1.42f, -23.38f), new Vector3(0.22f, 2.86f, 0.16f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_DoorJambN", new Vector3(wallX + 0.04f, baseY + 1.42f, -20.62f), new Vector3(0.22f, 2.86f, 0.16f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_DoorLintel", new Vector3(wallX + 0.02f, baseY + 2.90f, zCenter), new Vector3(0.26f, 0.22f, 2.96f), m.SheetDark);
            c += 3;

            // Franja de chapa oxidada al ras en laterales N/S (acotada dentro de pilastras) + filete neón sutil bajo cornisa
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_NeonStripW", new Vector3(wallX - 0.06f, 8.22f, zCenter), new Vector3(0.06f, 0.07f, Mathf.Max(1f, wallWidth - 0.90f)), m.NeonCyanDim);
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_CorrugatedBandN", new Vector3(wallCenterX, 3.60f, zMax + 0.03f), new Vector3(Mathf.Max(1f, wallSizeX - 0.80f), 0.44f, 0.09f), m.SheetRust);
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_CorrugatedBandS", new Vector3(wallCenterX, 3.60f, zMin - 0.03f), new Vector3(Mathf.Max(1f, wallSizeX - 0.80f), 0.44f, 0.09f), m.SheetRust);
            c += 3;

            // Borde oscuro + filete neón magenta pegado EXACTAMENTE al frente superior de la marquesina real (sin bajar a la puerta)
            float marqueeFrontX = fullB.min.x;
            float marqueeY = 3.62f;
            if (TryGetSubmeshWorldBoundsAboveY(go, "Awning", 2.80f, out Bounds awTopB))
            {
                marqueeFrontX = awTopB.min.x;
                marqueeY = awTopB.center.y;
            }
            CityPolishToolkit.CreateBox(parent, "Pel1_Boliche_MarqueeNeon", new Vector3(marqueeFrontX - 0.03f, marqueeY, zCenter), new Vector3(0.06f, 0.08f, 4.68f), m.NeonMagentaDim);
            c += 1;

            // Caja eléctrica con caño vertical al ras de la esquina NO del muro Oeste
            CityPolishToolkit.PlaceUtilityBoxWithConduit(parent, "Pel1_Boliche_ElectricBox", wallX + 0.01f, -1f, zMax - 0.85f, m.Galvanized, m.IronRusted);
            c += 3;

            // Reubicar y montar Sign_Boliche pegado al ras de la fachada Oeste mirando hacia -X (rot.y = 90)
            Vector3 signMountPos = new Vector3(wallX - 0.05f, 4.68f, zCenter);
            c += MountExistingWorldSignFlush(
                parent, "Sign_Boliche", signMountPos, 90f,
                4.20f, 0.86f, m.SignBackingDark, m.SignTrimRust,
                new Color(0.98f, 0.64f, 0.82f, 1f), 84, 0.052f, m.NeonMagentaDim);

            return c;
        }

        private static int BuildPneCourtyardEnclosure(GameObject parent, float baseY, PeligrosoPalette m)
        {
            // Bounds exactos de peligroso_scene_dump.txt:
            //   BolicheB: x=[-26.96, -18.18], z=[-26.61, -17.39]
            //   CasaW0:   x=[-26.76, -19.96], z=[-40.76, -33.24]
            //   CasaE0:   x=[-15.55,  -8.74], z=[-27.76, -20.24]
            //   CasaE1:   x=[-15.55,  -8.74], z=[-39.76, -32.24]
            int c = 0;

            // 1. Hueco Oeste (BolicheB <-> CasaW0): x=-26.40, z=-33.55..-26.30 (con portón de chapa oxidada decorativo)
            c += BuildBrickAndSheetTapialZ(parent, "Pel1_PNE_WestWall", -26.40f, -33.55f, -26.30f, baseY, m);
            // Portón de chapa ciego al ras en la cara Oeste
            CityPolishToolkit.CreateBox(parent, "Pel1_PNE_WestGate_Panel", new Vector3(-26.58f, baseY + 1.12f, -29.92f), new Vector3(0.08f, 2.20f, 2.35f), m.SheetDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Pel1_PNE_WestGate_FrameL", new Vector3(-26.60f, baseY + 1.14f, -31.12f), new Vector3(0.12f, 2.28f, 0.12f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel1_PNE_WestGate_FrameR", new Vector3(-26.60f, baseY + 1.14f, -28.72f), new Vector3(0.12f, 2.28f, 0.12f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel1_PNE_WestGate_FrameT", new Vector3(-26.60f, baseY + 2.24f, -29.92f), new Vector3(0.14f, 0.12f, 2.52f), m.IronRusted);
            c += 4;

            // 2. Hueco Este (CasaE0 <-> CasaE1): x=-9.10, z=-32.55..-27.45
            c += BuildBrickAndSheetTapialZ(parent, "Pel1_PNE_EastWall", -9.10f, -32.55f, -27.45f, baseY, m);

            // 3. Hueco Norte (BolicheB <-> CasaE0): z=-20.60, x=-18.50..-15.25
            c += BuildBrickAndSheetTapialX(parent, "Pel1_PNE_NorthWall", -20.60f, -18.50f, -15.25f, baseY, m);

            // 4. Hueco Sur (CasaW0 <-> CasaE1): z=-39.40, x=-20.30..-15.25
            c += BuildBrickAndSheetTapialX(parent, "Pel1_PNE_SouthWall", -39.40f, -20.30f, -15.25f, baseY, m);

            return c;
        }

        // =====================================================================
        // 2. PELIGROSO 2 (zone_peligroso_02 — Road_Pel_EW_Mid + BusStop_Peligroso)
        // =====================================================================
        private static string ApplyPeligroso2(GameObject p2Root, SharedPalette s, PeligrosoPalette m)
        {
            var facadesRoot = new GameObject("Pel2_Facades_Root");
            facadesRoot.transform.SetParent(p2Root.transform, false);
            var busStopRoot = new GameObject("Pel2_BusStop_Root");
            busStopRoot.transform.SetParent(p2Root.transform, false);
            var intRoot = new GameObject("Pel2_Integration_Root");
            intRoot.transform.SetParent(p2Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Peligroso02");
            lampsRoot.transform.SetParent(p2Root.transform, false);

            const float baseY = CityPolishToolkit.SidewalkTopY;
            int mats = 0, arch = 0, trees = 0, lamps = 0;

            // --- A. Bld_GaritoClandestino (SIN tocar Mat_Bld_GaritoFloor ni Mat_Bld_GaritoInterior, puertas N y S 100% libres) ---
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_GaritoClandestino", new Dictionary<string, Material>
            {
                { "Mat_Bld_BrickWarm", m.BrickSootRed },
                { "Mat_Bld_ConcreteDark", m.PlasterSoot },
                { "Mat_Bld_StoneTrim", m.StoneWetGrey },
                { "Mat_Bld_MetalDark", m.SheetDark },
                { "Mat_Bld_RoofTar", m.SheetRust },
                { "Mat_Bld_AwningRed", m.AwningBurgundy },
                { "Mat_Bld_NeonPink", m.NeonMagentaDim },
                { "Mat_Bld_NeonAmber", m.NeonAmberDim },
                { "Mat_Bld_GlassDark", m.GlassGrimyDark },
                { "Mat_Bld_GlassLit", m.GlassDimAmber },
            });
            arch += BuildGaritoExteriorRelief(facadesRoot, m);

            // --- B. Bld_KioscoReducidor (SIN tocar ShopInteractable, trigger ni pasillo frontal) ---
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_KioscoReducidor", new Dictionary<string, Material>
            {
                { "Mat_Bld_DirtyPlaster", m.PlasterOchreAged },
                { "Mat_Bld_ConcreteDark", m.PlasterSoot },
                { "Mat_Bld_StoneTrim", m.StoneWetGrey },
                { "Mat_Bld_MetalDark", m.SheetDark },
                { "Mat_Bld_MetalRust", m.SheetRust },
                { "Mat_Bld_RoofTar", m.SheetDark },
                { "Mat_Bld_GoldTrim", m.IronRusted },
                { "Mat_Bld_NeonAmber", m.NeonAmberDim },
                { "Mat_Bld_GlassDark", m.GlassGrimyDark },
                { "Mat_Bld_GlassLit", m.GlassDimAmber },
            });
            arch += BuildKioscoExteriorRelief(facadesRoot, m);

            // --- C. Frente Norte (P_NW) + P_NC_W_0..3 + P_SW_CasaS0..2 visibles desde zone_peligroso_02 (0 clones!) ---
            mats += OverrideCasaMaterials("Bld_P_NW_W_0", m.PlasterMoss, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NW_W_0", "Pel2_NW_W0", 270f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, false);
            arch += AddBackOrSideFasciaAndPlinth(facadesRoot, "Bld_P_NW_W_0", "Pel2_NW_W0_South", 180f, m.PlinthDark, m.StoneWetGrey, m.SheetDark);

            mats += OverrideCasaMaterials("Bld_P_NW_W_1", m.BrickDarkWorn, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NW_W_1", "Pel2_NW_W1", 270f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_NW_E_0", m.PlasterBurgundyWorn, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NW_E_0", "Pel2_NW_E0", 90f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);
            arch += AddBackOrSideFasciaAndPlinth(facadesRoot, "Bld_P_NW_E_0", "Pel2_NW_E0_South", 180f, m.PlinthDark, m.StoneWetGrey, m.SheetRust);

            mats += OverrideCasaMaterials("Bld_P_NW_E_1", m.PlasterPetrolBlue, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NW_E_1", "Pel2_NW_E1", 90f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, false);

            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_P_NW_BolicheA", new Dictionary<string, Material>
            {
                { "Mat_Bld_ConcreteDark", m.PlasterCharcoal },
                { "Mat_Bld_StoneTrim", m.StoneWetGrey },
                { "Mat_Bld_MetalDark", m.SheetDark },
                { "Mat_Bld_RoofTar", m.SheetRust },
                { "Mat_Bld_AwningRed", m.AwningBurgundy },
                { "Mat_Bld_GoldTrim", m.IronRusted },
                { "Mat_Bld_NeonCyan", m.NeonCyanDim },
                { "Mat_Bld_NeonPink", m.NeonMagentaDim },
                { "Mat_Bld_GlassDark", m.GlassGrimyDark },
                { "Mat_Bld_GlassLit", m.GlassDimAmber },
            });

            // P_NC_W_0..3 (visibles al Este desde zone_peligroso_02)
            mats += OverrideCasaMaterials("Bld_P_NC_W_0", m.PlasterTaupeGrimy, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_W_0", "Pel2_NC_W0", 270f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, true);
            arch += AddBackOrSideFasciaAndPlinth(facadesRoot, "Bld_P_NC_W_0", "Pel2_NC_W0_South", 180f, m.PlinthDark, m.StoneWetGrey, m.SheetDark);

            mats += OverrideCasaMaterials("Bld_P_NC_W_1", m.PlasterTerracottaMuted, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_W_1", "Pel2_NC_W1", 270f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_NC_W_2", m.PlasterConcreteStained, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_W_2", "Pel2_NC_W2", 270f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_NC_W_3", m.BrickSootRed, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_NC_W_3", "Pel2_NC_W3", 270f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            // P_SW_CasaS0..2 (detrás del Garito)
            mats += OverrideCasaMaterials("Bld_P_SW_CasaS0", m.PlasterMoss, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_SW_CasaS0", "Pel2_SW_S0", 0f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_SW_CasaS1", m.PlasterPetrolBlue, m.BrickSootRed, m.StoneWetGrey, m.IronRusted, m.SheetDark, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_SW_CasaS1", "Pel2_SW_S1", 0f, true, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetDark, m.HandleSteel, false);

            mats += OverrideCasaMaterials("Bld_P_SW_CasaS2", m.PlasterTerracottaMuted, m.BrickDarkWorn, m.StoneWetGrey, m.IronRusted, m.SheetRust, m.GlassGrimyDark, m.GlassDimAmber, m.WoodWeathered);
            arch += BuildCasaDeterioradaRelief(facadesRoot, "Bld_P_SW_CasaS2", "Pel2_SW_S2", 0f, false, m.PlinthDark, m.StoneWetGrey, m.IronRusted, m.ShutterDirty, m.WoodWeathered, m.SheetRust, m.HandleSteel, false);

            // --- D. BusStop_Peligroso + Sign_Peligroso montado en tótem metálico grounded al lado ---
            arch += UpgradeBusStopAndSignPeligroso(busStopRoot, m, ref mats);

            // --- E. Árboles facetados (reemplazar Tree_AvS_0 + 2 árboles nuevos en zone_peligroso_02) ---
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_AvS_0", "Pel2_FacetedTree_AvS0", 1,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                scale: 1.00f))
            {
                BuildWornPlanter(intRoot, "Pel2_Planter_AvS0", new Vector3(-74.00f, baseY, -8.20f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
                trees++;
            }
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Pel2_FacetedTree_SW_West", new Vector3(-90.40f, 0.20f, -57.20f), 0,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                createPlanter: false, scale: 0.96f);
            BuildWornPlanter(intRoot, "Pel2_Planter_SW_West", new Vector3(-90.40f, baseY, -57.20f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
            trees++;

            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "Pel2_FacetedTree_NW_Corner", new Vector3(-84.20f, 0.20f, -43.20f), 1,
                s.TreeBark, m.LeafOliveDark, m.LeafMuted, m.LeafShadow, m.LeafDusty,
                createPlanter: false, scale: 0.94f);
            BuildWornPlanter(intRoot, "Pel2_Planter_NW_Corner", new Vector3(-84.20f, baseY, -43.20f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark);
            trees++;

            // --- F. Luminarias: EXACTAMENTE 4 PointLight sin sombras (sodio ámbar crudo sobre Road_Pel_EW_Mid) ---
            // Vereda Sur de Road_Pel_EW_Mid es z <= -54.00; Vereda Norte es z >= -45.00.
            var lamp0 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso02_South_0", new Vector3(-64.20f, baseY, -54.55f), 0f, -64.20f,
                "Pel2_LampBulb_0", "Peligroso02_StreetLampLight_0",
                m.BulbSodium, BaseLampIntensity, PeligrosoSodiumColor, LampCullDistance, BaseLampRange);
            if (lamp0 != null) lamps++;

            var lamp1 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso02_South_1", new Vector3(-74.20f, baseY, -54.55f), 0f, -74.20f,
                "Pel2_LampBulb_1", "Peligroso02_StreetLampLight_1",
                m.BulbSodium, AccentLampIntensity, PeligrosoWarmAccentColor, LampCullDistance, AccentLampRange);
            if (lamp1 != null) lamps++;

            var lamp2 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso02_South_2", new Vector3(-85.00f, baseY, -54.55f), 0f, -85.00f,
                "Pel2_LampBulb_2", "Peligroso02_StreetLampLight_2",
                m.BulbSodium, AccentLampIntensity, PeligrosoWarmAccentColor, LampCullDistance, AccentLampRange);
            if (lamp2 != null) lamps++;

            var lamp3 = CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Peligroso02_North_0", new Vector3(-76.80f, baseY, -44.45f), 180f, -76.80f,
                "Pel2_LampBulb_3", "Peligroso02_StreetLampLight_3",
                m.BulbSodium, BaseLampIntensity, PeligrosoSodiumColor, LampCullDistance, BaseLampRange);
            if (lamp3 != null) lamps++;

            // --- G. Dressing grounded (parches, aceite, alcantarillas E-O, volantes, collarines, tambores/cajones/tacho) ---
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel2_AsphaltPatch_0", new Vector3(-66.50f, 0f, -51.80f), new Vector3(1.65f, 1.25f, 1f), 11f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel2_AsphaltPatch_1", new Vector3(-77.20f, 0f, -47.20f), new Vector3(1.75f, 1.20f, 1f), -16f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "Pel2_AsphaltPatch_2", new Vector3(-86.80f, 0f, -51.70f), new Vector3(1.55f, 1.30f, 1f), 20f);

            PlaceOilStain(intRoot, "Pel2_OilStain_0", new Vector3(-72.80f, 0f, -52.80f), new Vector3(1.10f, 1.00f, 1f), 8f, s.OilStain);
            PlaceOilStain(intRoot, "Pel2_OilStain_1", new Vector3(-82.40f, 0f, -52.75f), new Vector3(1.05f, 1.15f, 1f), -18f, s.OilStain);

            PlaceEastWestSewerGrate(intRoot, "Pel2_SewerGrate_0", new Vector3(-64.80f, 0f, -53.68f));
            PlaceEastWestSewerGrate(intRoot, "Pel2_SewerGrate_1", new Vector3(-75.20f, 0f, -53.68f));
            PlaceEastWestSewerGrate(intRoot, "Pel2_SewerGrate_2", new Vector3(-88.20f, 0f, -53.68f));

            PlaceLampFlyerOnObject(intRoot, "Pel2_Flyer_Lamp0", lamp0, 1f, 1.48f, 4f);
            PlaceLampFlyerOnObject(intRoot, "Pel2_Flyer_Lamp2", lamp2, -1f, 1.54f, -5f);

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_peligroso_02", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_peligroso_02_0", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Pel_EW_Mid", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_WrongWay_Road_Pel_EW_Mid", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_WrongWay_Road_Pel_NS_West_N", m.IronRusted);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Pel_NS_West_S", m.IronRusted);

            // Props grounded pegados al costado Oeste de Bld_GaritoClandestino (lejos de puertas N/S y NPCs)
            arch += PlaceMetalDrum(intRoot, "Pel2_Drum_GaritoW_0", new Vector3(-85.62f, baseY, -58.40f), m.DrumRust, m.IronRusted);
            arch += PlaceMetalDrum(intRoot, "Pel2_Drum_GaritoW_1", new Vector3(-85.65f, baseY, -59.15f), m.DrumDark, m.IronRusted);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel2_Pallet_GaritoW", new Vector3(-85.65f, baseY, -62.20f), new Vector3(0.76f, 0.14f, 1.18f), 3f, m.WoodWeathered);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel2_Crate_GaritoW_0", new Vector3(-85.62f, baseY + 0.14f, -62.10f), new Vector3(0.46f, 0.36f, 0.48f), -7f, m.CrateAged);
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel2_Crate_GaritoW_1", new Vector3(-85.64f, baseY + 0.50f, -62.15f), new Vector3(0.42f, 0.32f, 0.42f), 5f, m.WoodWeathered);

            // Props grounded al costado Este de Bld_KioscoReducidor (fuera de su pasillo frontal y ShopInteractable)
            CityPolishToolkit.PlaceGroundedBox(intRoot, "Pel2_Crate_KioscoE_0", new Vector3(-64.25f, baseY, -59.40f), new Vector3(0.46f, 0.34f, 0.46f), 4f, m.CrateAged);
            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Peligroso02_Kiosco", new Vector3(-64.20f, baseY, -57.20f), 0f);
            arch += 2;

            // --- H. Enriquecimiento arquitectónico y urbano estático en zone_peligroso_02 (Static Batching >= 95%, 0 luces extra) ---
            var enrichRoot = new GameObject("Pel2_StaticEnrichment_Root");
            enrichRoot.transform.SetParent(p2Root.transform, false);
            arch += BuildPeligroso2StaticEnrichment(enrichRoot, s, m, baseY);

            // --- I. Ranchada con barril de fuego y 3 indigentes en playón trasero del Garito (P_SW, 0 PointLights extra) ---
            arch += BuildGaritoBackyardFireCamp(p2Root, s, m, baseY);

            return $"Peligroso2 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        private static int BuildGaritoExteriorRelief(GameObject parent, PeligrosoPalette m)
        {
            var go = GameObject.Find("Bld_GaritoClandestino");
            if (go == null) return 0;

            Bounds fullB = GetRendererBounds(go);
            float baseY = CityPolishToolkit.SidewalkTopY;
            // Determinar plano real del muro de ladrillo exterior (evitando el toldo/carteles que sobresalen)
            float northWallZ = fullB.max.z - 0.85f;
            float southWallZ = fullB.min.z;
            float westWallX = fullB.min.x;
            float eastWallX = fullB.max.x;
            if (TryGetSubmeshWorldBounds(go, "BrickSootRed", out Bounds brickB) || TryGetSubmeshWorldBounds(go, "BrickWarm", out brickB))
            {
                northWallZ = brickB.max.z;
                southWallZ = brickB.min.z;
                westWallX = brickB.min.x;
                eastWallX = brickB.max.x;
            }
            float centerX = (westWallX + eastWallX) * 0.5f; // ~ -78.50
            int c = 0;

            // Zócalos Norte SEGMENTADOS (dejando 100% libre la puerta Norte x∈[-79.95, -77.05])
            float nSegWMin = westWallX + 0.02f;
            float nSegWMax = -80.05f;
            float nSegEMin = -76.95f;
            float nSegEMax = eastWallX - 0.02f;
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthNW", new Vector3((nSegWMin + nSegWMax) * 0.5f, baseY, northWallZ - 0.03f), 0f, nSegWMax - nSegWMin, 0.52f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthNE", new Vector3((nSegEMin + nSegEMax) * 0.5f, baseY, northWallZ - 0.03f), 0f, nSegEMax - nSegEMin, 0.52f, m.PlinthDark, m.StoneWetGrey);

            // Zócalos Sur SEGMENTADOS (dejando 100% libre la puerta trasera Sur local z=+5.18, ancho 2.0m -> x∈[-79.75, -77.25])
            float sSegWMin = westWallX + 0.02f;
            float sSegWMax = -79.85f;
            float sSegEMin = -77.15f;
            float sSegEMax = eastWallX - 0.02f;
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthSW", new Vector3((sSegWMin + sSegWMax) * 0.5f, baseY, southWallZ + 0.03f), 180f, sSegWMax - sSegWMin, 0.52f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthSE", new Vector3((sSegEMin + sSegEMax) * 0.5f, baseY, southWallZ + 0.03f), 180f, sSegEMax - sSegEMin, 0.52f, m.PlinthDark, m.StoneWetGrey);

            // Zócalos laterales E y O
            float sideLen = northWallZ - southWallZ;
            float sideMidZ = (northWallZ + southWallZ) * 0.5f;
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthW", new Vector3(westWallX + 0.03f, baseY, sideMidZ), 270f, sideLen, 0.52f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Garito_PlinthE", new Vector3(eastWallX - 0.03f, baseY, sideMidZ), 90f, sideLen, 0.52f, m.PlinthDark, m.StoneWetGrey);

            // Marcos y rejas exteriores en las 2 ventanas frontales Norte (alineados por geometría real de vidrio)
            var northWins = FindGlassClustersOnFace(go, Vector3.forward, northWallZ - 0.55f, 0.4f, 3.4f);
            if (northWins.Count >= 2)
            {
                for (int w = 0; w < northWins.Count; w++)
                {
                    Bounds wb = northWins[w];
                    float ww = Mathf.Clamp(wb.size.x, 1.25f, 2.10f);
                    float wh = Mathf.Clamp(wb.size.y, 1.05f, 1.65f);
                    Debug.Log($"[Pel2Probe] Garito NorthWin[{w}]: center={wb.center:F3}, size={wb.size:F3}, wallZ={northWallZ:F3}");
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_Garito_WinN_{w}", new Vector3(wb.center.x, wb.center.y, northWallZ + 0.02f), 0f, ww, wh, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_Garito_WinBar_{w}", new Vector3(wb.center.x, wb.center.y, northWallZ + 0.08f), 0f, ww, wh, 5, m.IronRusted);
                }
            }
            else
            {
                float[] winXs = { -82.45f, -74.55f };
                for (int w = 0; w < winXs.Length; w++)
                {
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_Garito_WinN_{w}", new Vector3(winXs[w], 2.08f, northWallZ + 0.02f), 0f, 1.72f, 1.28f, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_Garito_WinBar_{w}", new Vector3(winXs[w], 2.08f, northWallZ + 0.08f), 0f, 1.72f, 1.28f, 5, m.IronRusted);
                }
            }

            // Marquesina metálica oscura sobre puerta Norte a y >= 2.85m (sin interferir con altura 2.625m ni NPCs)
            float awningY = 3.08f;
            if (TryGetSubmeshWorldBounds(go, "AwningBurgundy", out Bounds awB) || TryGetSubmeshWorldBounds(go, "AwningRed", out awB))
            {
                awningY = Mathf.Max(2.96f, awB.center.y + 0.04f);
            }
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_MarqueeLip", new Vector3(centerX, awningY, northWallZ + 0.52f), new Vector3(3.45f, 0.12f, 1.08f), m.SheetDark);
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_MarqueeNeon", new Vector3(centerX, awningY - 0.03f, northWallZ + 1.06f), new Vector3(3.35f, 0.06f, 0.05f), m.NeonMagentaDim);
            c += 2;

            // Dintel metálico + toldito protector en puerta trasera Sur (SIN bloquear el vano, altura libre > 2.70m)
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_RearLintel", new Vector3(centerX, 2.92f, southWallZ - 0.09f), new Vector3(2.40f, 0.18f, 0.22f), m.SheetDark);
            CityPolishToolkit.CreateOrientedBox(parent, "Pel2_Garito_RearCanopy", new Vector3(centerX, 3.08f, southWallZ - 0.42f), Quaternion.Euler(14f, 180f, 0f), new Vector3(2.75f, 0.08f, 0.78f), m.SheetRust);
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_RearCanopyBrL", new Vector3(centerX - 1.24f, 2.96f, southWallZ - 0.28f), new Vector3(0.07f, 0.24f, 0.48f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_RearCanopyBrR", new Vector3(centerX + 1.24f, 2.96f, southWallZ - 0.28f), new Vector3(0.07f, 0.24f, 0.48f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_RearJambL", new Vector3(centerX - 1.06f, baseY + 1.38f, southWallZ - 0.04f), new Vector3(0.14f, 2.76f, 0.16f), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, "Pel2_Garito_RearJambR", new Vector3(centerX + 1.06f, baseY + 1.38f, southWallZ - 0.04f), new Vector3(0.14f, 2.76f, 0.16f), m.IronRusted);
            c += 6;

            // Cornisas de remate en Norte y Sur al ras de la pared de ladrillo (excluyendo el aire/hatch de techo en fullB.max.y)
            float corniceY = 4.98f;
            if (TryGetSubmeshWorldBounds(go, "BrickSootRed", out Bounds wallTopB) || TryGetSubmeshWorldBounds(go, "BrickWarm", out wallTopB))
                corniceY = wallTopB.max.y + 0.04f;
            c += CityPolishToolkit.BuildOrientedCornice(parent, "Pel2_Garito_CorniceN", new Vector3(centerX, corniceY, northWallZ - 0.02f), 0f, eastWallX - westWallX, m.SheetDark);
            c += CityPolishToolkit.BuildOrientedCornice(parent, "Pel2_Garito_CorniceS", new Vector3(centerX, corniceY, southWallZ + 0.02f), 180f, eastWallX - westWallX, m.SheetDark);

            // Caja eléctrica con caño vertical al ras del muro Norte (lado Oeste, lejos de ventana y puerta)
            CityPolishToolkit.CreateOrientedBox(parent, "Pel2_Garito_ElecBox", new Vector3(westWallX + 0.72f, baseY + 1.48f, northWallZ + 0.10f), Quaternion.identity, new Vector3(0.42f, 0.56f, 0.18f), m.Galvanized);
            CityPolishToolkit.CreateOrientedBox(parent, "Pel2_Garito_ElecCondD", new Vector3(westWallX + 0.72f, baseY + 0.62f, northWallZ + 0.05f), Quaternion.identity, new Vector3(0.05f, 1.24f, 0.05f), m.IronRusted);
            CityPolishToolkit.CreateOrientedBox(parent, "Pel2_Garito_ElecCondU", new Vector3(westWallX + 0.72f, baseY + 2.40f, northWallZ + 0.05f), Quaternion.identity, new Vector3(0.05f, 1.32f, 0.05f), m.IronRusted);
            c += 3;

            // Reubicar y montar Sign_Garito pegado al ras de la fachada Norte real (rot.y = 180 -> mira al Norte +Z)
            Vector3 signMountPos = new Vector3(centerX, 3.98f, northWallZ + 0.06f);
            c += MountExistingWorldSignFlush(
                parent, "Sign_Garito", signMountPos, 180f,
                3.75f, 0.78f, m.SignBackingBurgundy, m.SignTrimRust,
                new Color(1.0f, 0.78f, 0.88f, 1f), 84, 0.048f, m.NeonMagentaDim);

            return c;
        }

        private static int BuildKioscoExteriorRelief(GameObject parent, PeligrosoPalette m)
        {
            var go = GameObject.Find("Bld_KioscoReducidor");
            if (go == null) return 0;

            Bounds fullB = GetRendererBounds(go);
            float baseY = CityPolishToolkit.SidewalkTopY;
            float northWallZ = fullB.max.z - 0.12f;
            float southWallZ = fullB.min.z;
            float westWallX = fullB.min.x;
            float eastWallX = fullB.max.x;
            if (TryGetSubmeshWorldBounds(go, "PlasterOchreAged", out Bounds plB) || TryGetSubmeshWorldBounds(go, "DirtyPlaster", out plB))
            {
                northWallZ = plB.max.z;
                southWallZ = plB.min.z;
                westWallX = plB.min.x;
                eastWallX = plB.max.x;
            }
            float centerX = (westWallX + eastWallX) * 0.5f; // ~ -67.50
            float wX = eastWallX - westWallX;
            int c = 0;

            // Zócalo en las 4 caras (en Norte SOLO bajo la ventanilla Este, dejando 100% libre la puerta Oeste x∈[-69.6,-67.6])
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Kiosco_PlinthS", new Vector3(centerX, baseY, southWallZ + 0.03f), 180f, wX, 0.48f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Kiosco_PlinthW", new Vector3(westWallX + 0.03f, baseY, (northWallZ + southWallZ) * 0.5f), 270f, northWallZ - southWallZ, 0.48f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Kiosco_PlinthE", new Vector3(eastWallX - 0.03f, baseY, (northWallZ + southWallZ) * 0.5f), 90f, northWallZ - southWallZ, 0.48f, m.PlinthDark, m.StoneWetGrey);

            // Alero metálico oxidado sobre ventanilla y puerta Norte (a y >= 2.95m, 0 interferencia con ShopInteractable)
            CityPolishToolkit.CreateBox(parent, "Pel2_Kiosco_Canopy", new Vector3(centerX, 3.04f, northWallZ + 0.34f), new Vector3(wX + 0.16f, 0.10f, 0.72f), m.SheetDark);
            CityPolishToolkit.CreateBox(parent, "Pel2_Kiosco_CanopyTrim", new Vector3(centerX, 2.99f, northWallZ + 0.70f), new Vector3(wX + 0.20f, 0.07f, 0.05f), m.NeonAmberDim);
            c += 2;

            // Marco de ventanilla/reja frontal alineado al vidrio REAL (evitando 100% cruzar la puerta Oeste!)
            var kNorthWins = FindGlassClustersOnFace(go, Vector3.forward, northWallZ - 0.55f, 0.6f, 3.0f);
            float kwx = -66.15f, kwy = 1.88f, kww = 1.92f, kwh = 1.18f;
            if (kNorthWins.Count > 0)
            {
                // Elegir el cluster de ventana más ancho / en el lado Este (+X), nunca sobre la puerta
                Bounds best = kNorthWins[0];
                for (int i = 1; i < kNorthWins.Count; i++)
                {
                    if (kNorthWins[i].center.x > best.center.x) best = kNorthWins[i];
                }
                Debug.Log($"[Pel2Probe] Kiosco NorthWin count={kNorthWins.Count} chosen center={best.center:F3}, size={best.size:F3}, wallZ={northWallZ:F3}");
                if (best.size.x > 0.7f && best.center.x > centerX - 0.2f)
                {
                    kwx = best.center.x;
                    kwy = best.center.y;
                    kww = Mathf.Clamp(best.size.x, 1.35f, 2.25f);
                    kwh = Mathf.Clamp(best.size.y, 0.90f, 1.35f);
                }
            }
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Pel2_Kiosco_PlinthN_E", new Vector3(kwx, baseY, northWallZ - 0.03f), 0f, Mathf.Min(kww + 0.35f, 2.55f), 0.48f, m.PlinthDark, m.StoneWetGrey);
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, "Pel2_Kiosco_WinN", new Vector3(kwx, kwy, northWallZ + 0.02f), 0f, kww, kwh, m.IronRusted, m.StoneWetGrey);

            // Cornisas superior Norte y Sur
            c += CityPolishToolkit.BuildOrientedCornice(parent, "Pel2_Kiosco_CorniceN", new Vector3(centerX, fullB.max.y - 0.20f, northWallZ - 0.01f), 0f, wX, m.SheetDark);
            c += CityPolishToolkit.BuildOrientedCornice(parent, "Pel2_Kiosco_CorniceS", new Vector3(centerX, fullB.max.y - 0.20f, southWallZ + 0.01f), 180f, wX, m.SheetDark);

            // Caja eléctrica al costado Este
            CityPolishToolkit.PlaceUtilityBoxWithConduit(parent, "Pel2_Kiosco_ElecBox", eastWallX - 0.01f, +1f, (northWallZ + southWallZ) * 0.5f - 1.10f, m.Galvanized, m.IronRusted);
            c += 3;

            // Reubicar y montar Sign_KioscoReducidor pegado al ras de la fachada Norte real (rot.y = 180 -> mira al Norte +Z)
            Vector3 signMountPos = new Vector3(centerX, 3.74f, northWallZ + 0.06f);
            c += MountExistingWorldSignFlush(
                parent, "Sign_KioscoReducidor", signMountPos, 180f,
                3.40f, 0.70f, m.SignBackingRust, m.SignTrimSteel,
                new Color(1.0f, 0.90f, 0.62f, 1f), 84, 0.046f, m.NeonAmberDim);

            return c;
        }

        private static int UpgradeBusStopAndSignPeligroso(GameObject parent, PeligrosoPalette m, ref int mats)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            mats += CityPolishToolkit.OverrideBuildingMaterials("BusStop_Peligroso", new Dictionary<string, Material>
            {
                { "Mat_Bld_AwningBlue", m.AwningSlate },
                { "Mat_Bld_MetalDark", m.IronRusted },
                { "Mat_Bld_GlassDark", m.GlassGrimyDark },
                { "Mat_Bld_WoodWarm", m.WoodWeathered },
            });

            // Cenefa gastada al ras del techo de BusStop_Peligroso (prefijo Pel2_ShelterTrim_ para 0 falsos GroundWarnings)
            CityPolishToolkit.CreateBox(parent, "Pel2_ShelterTrim_Band", new Vector3(-48.00f, 2.84f, -6.12f), new Vector3(3.58f, 0.12f, 0.07f), m.SheetRust);
            CityPolishToolkit.CreateBox(parent, "Pel2_ShelterTrim_Stripe", new Vector3(-48.00f, 2.75f, -6.12f), new Vector3(3.58f, 0.05f, 0.06f), m.NeonAmberDim);
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Pel2_ShelterSign_Text", "PARADA BARRIO SUR - 15 / 60",
                new Vector3(-48.00f, 2.52f, -6.13f), 0f, 3.20f, 0.34f,
                m.SignBackingDark, m.SignTrimRust, new Color(0.95f, 0.88f, 0.72f), charSize: 0.024f);
            c += 2;

            // Tótem metálico industrial grounded al lado Este de BusStop_Peligroso (x=-43.20, z=-7.00 -> 1.0m libre de la parada, 2.1m de Sign_WrongWay)
            const float tx = -43.20f;
            const float tz = -7.00f;
            const float signW = 4.05f;
            const float signH = 0.72f;
            const float signY = 3.05f;

            // Bases de hormigón gastado + 2 pilares de hierro oxidado + travesaño
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemBase_L", new Vector3(tx - 1.50f, baseY + 0.14f, tz), new Vector3(0.46f, 0.30f, 0.46f), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemBase_R", new Vector3(tx + 1.50f, baseY + 0.14f, tz), new Vector3(0.46f, 0.30f, 0.46f), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemPost_L", new Vector3(tx - 1.50f, baseY + 1.72f, tz), new Vector3(0.14f, 3.30f, 0.14f), m.IronRusted, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemPost_R", new Vector3(tx + 1.50f, baseY + 1.72f, tz), new Vector3(0.14f, 3.30f, 0.14f), m.IronRusted, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemBrace", new Vector3(tx, baseY + 2.48f, tz), new Vector3(3.16f, 0.10f, 0.10f), m.SheetDark);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemCap_L", new Vector3(tx - 1.50f, baseY + 3.40f, tz), new Vector3(0.20f, 0.08f, 0.20f), m.SheetDark);
            CityPolishToolkit.CreateBox(parent, "Pel2_TotemCap_R", new Vector3(tx + 1.50f, baseY + 3.40f, tz), new Vector3(0.20f, 0.08f, 0.20f), m.SheetDark);
            c += 7;

            // Montar Sign_Peligroso mirando al Norte (+Z, rot.y = 180) al ras del respaldo metálico sobre los pilares
            c += MountExistingWorldSignFlush(
                parent, "Sign_Peligroso", new Vector3(tx, signY, tz + 0.08f), 180f,
                signW, signH, m.SignBackingDark, m.SignTrimRust,
                new Color(1.0f, 0.80f, 0.42f, 1f), 84, 0.036f, m.NeonAmberDim);

            return c;
        }

        // =====================================================================
        // HELPERS DE EDIFICIOS, CARTELES, TAPIALES Y PROPS
        // =====================================================================
        private static int OverrideCasaMaterials(
            string buildingName,
            Material plasterMat,
            Material brickMat,
            Material stoneTrimMat,
            Material metalRustMat,
            Material concreteDarkMat,
            Material glassDarkMat,
            Material glassLitMat,
            Material woodMat)
        {
            return CityPolishToolkit.OverrideBuildingMaterials(buildingName, new Dictionary<string, Material>
            {
                { "Mat_Bld_DirtyPlaster", plasterMat },
                { "Mat_Bld_BrickWarm", brickMat },
                { "Mat_Bld_StoneTrim", stoneTrimMat },
                { "Mat_Bld_MetalRust", metalRustMat },
                { "Mat_Bld_ConcreteDark", concreteDarkMat },
                { "Mat_Bld_GlassDark", glassDarkMat },
                { "Mat_Bld_GlassLit", glassLitMat },
                { "Mat_Bld_WoodWarm", woodMat },
                { "Mat_Bld_GoldTrim", metalRustMat },
            });
        }

        /// <summary>
        /// Agrega relieve 3D (zócalo, fascia/cornisa que cierra el hueco del techo a dos aguas,
        /// marcos/alféizares de ventana PB y PA, persiana metálica baja, y puerta con escalón y manija)
        /// en la fachada frontal de Bld_CasaDeteriorada_A o B.
        /// yawOutward: 0=+Z (Norte), 90=+X (Este), 180=-Z (Sur), 270=-X (Oeste).
        /// </summary>
        private static int BuildCasaDeterioradaRelief(
            GameObject parent,
            string buildingName,
            string tag,
            float yawOutward,
            bool isTwoStoryHint,
            Material plinthMat,
            Material trimMat,
            Material frameMat,
            Material shutterMat,
            Material woodMat,
            Material fasciaMat,
            Material handleMat,
            bool addShutter)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;

            Bounds b = GetRendererBounds(go);
            // Autodetectar altura real desde los bounds para evitar fascias/ventanas flotantes en casas de 1 piso
            bool isTwoStory = (b.size.y > 7.8f);
            float baseY = CityPolishToolkit.SidewalkTopY;
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;

            bool ewAxis = (Mathf.Abs(outward.x) > 0.5f);
            float width = ewAxis ? b.size.z : b.size.x;
            float depth = ewAxis ? b.size.x : b.size.z;
            // Plano de fachada frontal
            Vector3 faceCenterBase = new Vector3(b.center.x, baseY, b.center.z) + outward * (depth * 0.5f - 0.14f);
            // Altura real de alero (donde termina la pared vertical y empieza la chapa/teja inclinada)
            float eaveY = isTwoStory ? 6.94f : 5.34f;
            int c = 0;

            // Zócalo continuo con tapa
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}", faceCenterBase, yawOutward, width - 0.24f, 0.50f, plinthMat, trimMat);

            // Cierre de alero/cornisa + soffit + placa superior que sella los 4 lados bajo el techo a dos aguas (elimina huecos triangulares)
            CityPolishToolkit.CreateOrientedBox(parent, $"Fascia_{tag}", new Vector3(faceCenterBase.x, eaveY + 0.08f, faceCenterBase.z) + outward * 0.06f, rot, new Vector3(width + 0.10f, 0.36f, 0.36f), fasciaMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"Soffit_{tag}", new Vector3(faceCenterBase.x, eaveY + 0.18f, faceCenterBase.z) - outward * 0.22f, rot, new Vector3(width + 0.06f, 0.18f, 0.72f), fasciaMat);
            CityPolishToolkit.CreateBox(parent, $"RoofCap_{tag}", new Vector3(b.center.x, eaveY + 0.10f, b.center.z), new Vector3(b.size.x + 0.10f, 0.44f, b.size.z + 0.10f), fasciaMat);
            c += 3;

            // Cornisa intermedia en casas de 2 pisos
            if (isTwoStory)
            {
                c += CityPolishToolkit.BuildOrientedCornice(parent, $"MidCornice_{tag}", new Vector3(faceCenterBase.x, 3.68f, faceCenterBase.z) + outward * 0.02f, yawOutward, width - 0.20f, trimMat);
            }

            // Mirando a la fachada desde la vereda: izquierda = +right (ventana PB), derecha = -right (puerta PB)
            Vector3 pbWinCenter = new Vector3(faceCenterBase.x, 1.94f, faceCenterBase.z) + right * 1.48f + outward * 0.04f;
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Win_{tag}_PB", pbWinCenter, yawOutward, 1.78f, 1.28f, frameMat, trimMat);
            if (addShutter)
            {
                // Cajón de persiana metálica baja sucia
                CityPolishToolkit.CreateOrientedBox(parent, $"ShutterBox_{tag}", pbWinCenter + Vector3.up * 0.78f + outward * 0.08f, rot, new Vector3(1.94f, 0.26f, 0.22f), shutterMat);
                CityPolishToolkit.CreateOrientedBox(parent, $"ShutterSheet_{tag}", pbWinCenter + Vector3.up * 0.30f + outward * 0.06f, rot, new Vector3(1.74f, 0.66f, 0.06f), shutterMat);
                c += 2;
            }

            Vector3 doorCenterBase = new Vector3(faceCenterBase.x, baseY, faceCenterBase.z) - right * 1.56f + outward * 0.05f;
            c += CityPolishToolkit.BuildOrientedDoorFrame(parent, $"Door_{tag}_PB", doorCenterBase, yawOutward, 1.18f, 2.28f, frameMat, trimMat, handleMat);

            // 2 ventanas planta alta si es 2 pisos (centradas sobre los vidrios reales ~y=4.90)
            if (isTwoStory)
            {
                c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Win_{tag}_PA_L", new Vector3(faceCenterBase.x, 4.90f, faceCenterBase.z) + right * 1.48f + outward * 0.04f, yawOutward, 1.62f, 1.36f, frameMat, trimMat);
                c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Win_{tag}_PA_R", new Vector3(faceCenterBase.x, 4.90f, faceCenterBase.z) - right * 1.48f + outward * 0.04f, yawOutward, 1.62f, 1.36f, frameMat, trimMat);
            }

            return c;
        }

        private static int AddBackOrSideFasciaAndPlinth(
            GameObject parent,
            string buildingName,
            string tag,
            float yawOutward,
            Material plinthMat,
            Material trimMat,
            Material fasciaMat)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;

            Bounds b = GetRendererBounds(go);
            float baseY = CityPolishToolkit.SidewalkTopY;
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            bool ewAxis = (Mathf.Abs(outward.x) > 0.5f);
            float width = ewAxis ? b.size.z : b.size.x;
            float depth = ewAxis ? b.size.x : b.size.z;
            bool isTwoStory = b.size.y > 7.8f;
            float eaveY = isTwoStory ? 6.94f : 5.34f;

            Vector3 faceCenterBase = new Vector3(b.center.x, baseY, b.center.z) + outward * (depth * 0.5f - 0.14f);
            int c = CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}", faceCenterBase, yawOutward, width - 0.24f, 0.50f, plinthMat, trimMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"Fascia_{tag}", new Vector3(faceCenterBase.x, eaveY + 0.08f, faceCenterBase.z) + outward * 0.06f, rot, new Vector3(width + 0.10f, 0.36f, 0.36f), fasciaMat);
            return c + 1;
        }

        private static int AddSimpleAwningToCasa(GameObject parent, string buildingName, string name, float yawOutward, float yPos, float width, Material awningMat, Material bracketMat)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;
            Bounds b = GetRendererBounds(go);
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            float depth = Mathf.Abs(outward.x) > 0.5f ? b.size.x : b.size.z;
            Vector3 anchor = new Vector3(b.center.x, yPos, b.center.z) + outward * (depth * 0.5f - 0.10f) + right * 1.48f;

            CityPolishToolkit.CreateOrientedBox(parent, name + "_Top", anchor + outward * 0.42f, rot * Quaternion.Euler(14f, 0f, 0f), new Vector3(width, 0.08f, 0.90f), awningMat);
            CityPolishToolkit.CreateOrientedBox(parent, name + "_Front", anchor + outward * 0.85f + Vector3.down * 0.16f, rot, new Vector3(width, 0.18f, 0.05f), awningMat);
            CityPolishToolkit.CreateOrientedBox(parent, name + "_BraceL", anchor + outward * 0.26f - right * (width * 0.44f) + Vector3.down * 0.12f, rot, new Vector3(0.06f, 0.28f, 0.50f), bracketMat);
            CityPolishToolkit.CreateOrientedBox(parent, name + "_BraceR", anchor + outward * 0.26f + right * (width * 0.44f) + Vector3.down * 0.12f, rot, new Vector3(0.06f, 0.28f, 0.50f), bracketMat);
            return 4;
        }

        private static int PlaceBuildingFacadeSignAndUtility(
            GameObject parent,
            string buildingName,
            string tag,
            string label,
            float yawOutward,
            float yCenter,
            float width,
            float height,
            Material boardMat,
            Material trimMat,
            Color textColor,
            float charSize,
            Material elecBoxMat,
            Material conduitMat,
            float elecOffsetRight)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;
            Bounds b = GetRendererBounds(go);
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            float depth = Mathf.Abs(outward.x) > 0.5f ? b.size.x : b.size.z;
            Vector3 wallCenter = new Vector3(b.center.x, yCenter, b.center.z) + outward * (depth * 0.5f - 0.12f);

            int c = CityPolishToolkit.BuildOrientedFacadeSign(parent, $"SignPel_{tag}", label, wallCenter, yawOutward, width, height, boardMat, trimMat, textColor, charSize);

            Vector3 elecPos = new Vector3(b.center.x, CityPolishToolkit.SidewalkTopY, b.center.z) + outward * (depth * 0.5f - 0.10f) + right * elecOffsetRight;
            CityPolishToolkit.CreateOrientedBox(parent, $"ElecBox_{tag}", elecPos + Vector3.up * 1.42f + outward * 0.08f, rot, new Vector3(0.38f, 0.52f, 0.16f), elecBoxMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"ElecCondD_{tag}", elecPos + Vector3.up * 0.60f + outward * 0.04f, rot, new Vector3(0.05f, 1.24f, 0.05f), conduitMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"ElecCondU_{tag}", elecPos + Vector3.up * 2.30f + outward * 0.04f, rot, new Vector3(0.05f, 1.28f, 0.05f), conduitMat);
            return c + 3;
        }

        /// <summary>
        /// Mueve un TextMesh existente (Sign_Boliche, Sign_Garito, Sign_KioscoReducidor, Sign_Peligroso)
        /// al ras de su respaldo metálico con WorldTextDepthTested (fontSize=84, escala proporcional).
        /// </summary>
        private static int MountExistingWorldSignFlush(
            GameObject parent,
            string signName,
            Vector3 mountPos,
            float textRotY,
            float boardWidth,
            float boardHeight,
            Material boardMat,
            Material trimMat,
            Color textColor,
            int fontSize,
            float charSize,
            Material neonAccentMat)
        {
            var go = GameObject.Find(signName);
            if (go == null) return 0;
            var tm = go.GetComponent<TextMesh>();
            if (tm == null) return 0;

            // Orientación del respaldo: en TextMesh el texto mira hacia -forward, así que outward = -(rot * forward)
            Quaternion textRot = Quaternion.Euler(0f, textRotY, 0f);
            Vector3 textFaceDir = -(textRot * Vector3.forward);
            Quaternion boardRot = Quaternion.Euler(0f, textRotY + 180f, 0f);

            // Colocar respaldo metálico + marcos en parent (prefijo SignPelBack_ para 0 GroundWarnings)
            string backTag = $"SignPelBack_{signName}";
            var backRoot = new GameObject(backTag);
            backRoot.transform.SetParent(parent.transform, false);
            backRoot.transform.position = mountPos + textFaceDir * 0.06f;
            backRoot.transform.rotation = boardRot;

            CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_Board", backRoot.transform.position, boardRot, new Vector3(boardWidth, boardHeight, 0.11f), boardMat);
            CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_TrimTop", backRoot.transform.position + Vector3.up * (boardHeight * 0.5f + 0.035f) + textFaceDir * 0.015f, boardRot, new Vector3(boardWidth + 0.12f, 0.07f, 0.15f), trimMat);
            CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_TrimBot", backRoot.transform.position + Vector3.down * (boardHeight * 0.5f + 0.035f) + textFaceDir * 0.015f, boardRot, new Vector3(boardWidth + 0.12f, 0.07f, 0.15f), trimMat);
            CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_TrimL", backRoot.transform.position - (boardRot * Vector3.right) * (boardWidth * 0.5f + 0.035f) + textFaceDir * 0.015f, boardRot, new Vector3(0.07f, boardHeight + 0.14f, 0.15f), trimMat);
            CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_TrimR", backRoot.transform.position + (boardRot * Vector3.right) * (boardWidth * 0.5f + 0.035f) + textFaceDir * 0.015f, boardRot, new Vector3(0.07f, boardHeight + 0.14f, 0.15f), trimMat);

            int pieces = 5;
            if (neonAccentMat != null)
            {
                CityPolishToolkit.CreateOrientedBox(backRoot, $"{backTag}_AccentBot", backRoot.transform.position + Vector3.down * (boardHeight * 0.5f + 0.08f) + textFaceDir * 0.045f, boardRot, new Vector3(boardWidth - 0.12f, 0.045f, 0.04f), neonAccentMat);
                pieces++;
            }

            // Reubicar el GameObject TextMesh existente al frente del respaldo (0.072 m del centro del board -> 0.017 m libre de z-fighting)
            go.transform.position = backRoot.transform.position + textFaceDir * 0.072f;
            go.transform.rotation = textRot;
            go.transform.localScale = Vector3.one;

            tm.fontSize = fontSize;
            tm.characterSize = charSize;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = textColor;
            CityPolishToolkit.ApplyDepthTestedTextMaterial(tm);
            EditorUtility.SetDirty(go);
            EditorUtility.SetDirty(tm);

            return pieces;
        }

        private static int BuildBrickAndSheetTapialZ(GameObject parent, string tag, float x, float zA, float zB, float baseY, PeligrosoPalette m)
        {
            float lo = Mathf.Min(zA, zB);
            float hi = Mathf.Max(zA, zB);
            float len = hi - lo;
            float mid = (lo + hi) * 0.5f;
            int c = 0;

            CityPolishToolkit.CreateBox(parent, $"{tag}_Plinth", new Vector3(x, baseY + 0.24f, mid), new Vector3(0.40f, 0.50f, len), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Brick", new Vector3(x, baseY + 1.15f, mid), new Vector3(0.32f, 1.90f, len), m.BrickDarkWorn, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Cap", new Vector3(x, baseY + 2.13f, mid), new Vector3(0.42f, 0.10f, len + 0.06f), m.StoneWetGrey);
            CityPolishToolkit.CreateBox(parent, $"{tag}_SheetTop", new Vector3(x, baseY + 2.48f, mid), new Vector3(0.10f, 0.62f, len - 0.10f), m.SheetRust, keepCollider: true);
            c += 4;

            CityPolishToolkit.CreateBox(parent, $"{tag}_PillarStart", new Vector3(x, baseY + 1.38f, lo + 0.14f), new Vector3(0.48f, 2.78f, 0.36f), m.PlasterConcreteStained, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_PillarMid", new Vector3(x, baseY + 1.38f, mid), new Vector3(0.46f, 2.78f, 0.32f), m.PlasterConcreteStained, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_PillarEnd", new Vector3(x, baseY + 1.38f, hi - 0.14f), new Vector3(0.48f, 2.78f, 0.36f), m.PlasterConcreteStained, keepCollider: true);
            return c + 3;
        }

        private static int BuildBrickAndSheetTapialX(GameObject parent, string tag, float z, float xA, float xB, float baseY, PeligrosoPalette m)
        {
            float lo = Mathf.Min(xA, xB);
            float hi = Mathf.Max(xA, xB);
            float len = hi - lo;
            float mid = (lo + hi) * 0.5f;
            int c = 0;

            CityPolishToolkit.CreateBox(parent, $"{tag}_Plinth", new Vector3(mid, baseY + 0.24f, z), new Vector3(len, 0.50f, 0.40f), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Brick", new Vector3(mid, baseY + 1.15f, z), new Vector3(len, 1.90f, 0.32f), m.BrickDarkWorn, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Cap", new Vector3(mid, baseY + 2.13f, z), new Vector3(len + 0.06f, 0.10f, 0.42f), m.StoneWetGrey);
            CityPolishToolkit.CreateBox(parent, $"{tag}_SheetTop", new Vector3(mid, baseY + 2.48f, z), new Vector3(len - 0.10f, 0.62f, 0.10f), m.SheetRust, keepCollider: true);
            c += 4;

            CityPolishToolkit.CreateBox(parent, $"{tag}_PillarStart", new Vector3(lo + 0.14f, baseY + 1.38f, z), new Vector3(0.36f, 2.78f, 0.48f), m.PlasterConcreteStained, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_PillarEnd", new Vector3(hi - 0.14f, baseY + 1.38f, z), new Vector3(0.36f, 2.78f, 0.48f), m.PlasterConcreteStained, keepCollider: true);
            return c + 2;
        }

        private static void BuildWornPlanter(GameObject parent, string name, Vector3 groundPos, Material concreteMat, Material soilMat, Material trimMat)
        {
            float baseY = groundPos.y;
            CityPolishToolkit.CreateBox(parent, name + "_Rim", new Vector3(groundPos.x, baseY + 0.14f, groundPos.z), new Vector3(1.32f, 0.30f, 1.32f), concreteMat, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, name + "_Cap", new Vector3(groundPos.x, baseY + 0.27f, groundPos.z), new Vector3(1.38f, 0.06f, 1.38f), trimMat);
            CityPolishToolkit.CreateBox(parent, name + "_Soil", new Vector3(groundPos.x, baseY + 0.22f, groundPos.z), new Vector3(1.06f, 0.14f, 1.06f), soilMat);
        }

        private static int PlaceMetalDrum(GameObject parent, string name, Vector3 groundPos, Material bodyMat, Material ringMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;

            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = name + "_Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.44f, 0f);
            body.transform.localScale = new Vector3(0.56f, 0.44f, 0.56f);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var ribA = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ribA.name = name + "_RibA";
            ribA.transform.SetParent(root.transform, false);
            ribA.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            ribA.transform.localScale = new Vector3(0.59f, 0.025f, 0.59f);
            ribA.GetComponent<Renderer>().sharedMaterial = ringMat;
            UnityEngine.Object.DestroyImmediate(ribA.GetComponent<Collider>());

            var ribB = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ribB.name = name + "_RibB";
            ribB.transform.SetParent(root.transform, false);
            ribB.transform.localPosition = new Vector3(0f, 0.60f, 0f);
            ribB.transform.localScale = new Vector3(0.59f, 0.025f, 0.59f);
            ribB.GetComponent<Renderer>().sharedMaterial = ringMat;
            UnityEngine.Object.DestroyImmediate(ribB.GetComponent<Collider>());

            return 3;
        }

        // =====================================================================
        // ENRIQUECIMIENTO ESTÁTICO DE ZONE_PELIGROSO_02 (0 LUCES EXTRA)
        // =====================================================================
        private static int BuildPeligroso2StaticEnrichment(GameObject parent, SharedPalette s, PeligrosoPalette m, float baseY)
        {
            int c = 0;

            // 1. Tapial de ladrillo y chapa al Oeste de P_SW (x=-91.2, z=-70.8..-60.0) + retorno corto al Norte
            //    Deja libre vereda perimetral Oeste (x<-91.4), árbol (-90.4,-57.2), puerta Norte/Sur de Garito y puente callejón
            c += BuildBrickAndSheetTapialZ(parent, "Pel2_PSW_WestTapial", -91.20f, -70.80f, -60.00f, baseY, m);
            c += BuildBrickAndSheetTapialX(parent, "Pel2_PSW_WestReturnN", -60.00f, -91.20f, -88.20f, baseY, m);
            // Remate vertical adicional de chapa en el tapial Oeste para ritmo porteño
            for (int i = 0; i < 4; i++)
            {
                float zBay = -69.4f + i * 2.70f;
                CityPolishToolkit.CreateBox(parent, $"Pel2_PSW_WestSeam_{i}", new Vector3(-91.02f, baseY + 1.25f, zBay), new Vector3(0.06f, 1.80f, 0.08f), m.IronRusted);
                CityPolishToolkit.CreateBox(parent, $"Pel2_PSW_WestCapPiece_{i}", new Vector3(-91.20f, baseY + 2.81f, zBay), new Vector3(0.18f, 0.07f, 2.25f), m.IronRusted);
                c += 2;
            }

            // 2. Muro divisor bajo en borde Este de P_SW (x=-62.2, z=-70.8..-61.0) — respeta vereda Este y Kiosco
            c += BuildLowBrickWallZ(parent, "Pel2_PSW_EastLowWall", -62.20f, -70.80f, -61.00f, baseY, m);

            // 3. Alero de depósito / chapa oxidada en patio Oeste de Garito (x=-89.7..-87.6, z=-67.2..-62.4)
            c += BuildCorrugatedLeanTo(parent, "Pel2_PSW_Shed", -90.90f, -87.80f, -67.20f, -62.40f, baseY, m);

            // 4. Props grounded en patio de servicio Oeste de Garito (lejos de puertas N/S y Garito_Puente_Callejon)
            c += BuildDetailedPallet(parent, "Pel2_PSW_Pallet_0", new Vector3(-89.30f, baseY, -63.40f), 4f, m.WoodWeathered);
            c += BuildDetailedPallet(parent, "Pel2_PSW_Pallet_1", new Vector3(-89.35f, baseY, -65.20f), -6f, m.WoodWeathered);
            c += BuildDetailedPallet(parent, "Pel2_PSW_Pallet_2", new Vector3(-87.90f, baseY, -66.20f), 11f, m.WoodWeathered);
            c += BuildFramedCrate(parent, "Pel2_PSW_Crate_0", new Vector3(-89.30f, baseY + 0.12f, -63.35f), 0.56f, 0.44f, 0.56f, 8f, m.CrateAged, m.WoodWeathered);
            c += BuildFramedCrate(parent, "Pel2_PSW_Crate_1", new Vector3(-89.32f, baseY + 0.56f, -63.38f), 0.46f, 0.36f, 0.46f, -12f, m.WoodWeathered, m.IronRusted);
            c += BuildFramedCrate(parent, "Pel2_PSW_Crate_2", new Vector3(-89.35f, baseY + 0.12f, -65.15f), 0.62f, 0.48f, 0.58f, -5f, m.CrateAged, m.WoodWeathered);
            c += PlaceMetalDrum(parent, "Pel2_PSW_Drum_0", new Vector3(-90.10f, baseY, -66.75f), m.DrumRust, m.IronRusted);
            c += PlaceMetalDrum(parent, "Pel2_PSW_Drum_1", new Vector3(-89.40f, baseY, -66.80f), m.DrumDark, m.IronRusted);
            c += PlaceMetalDrum(parent, "Pel2_PSW_Drum_2", new Vector3(-88.70f, baseY, -66.72f), m.DrumRust, m.IronRusted);
            c += BuildStackedTires(parent, "Pel2_PSW_Tires_0", new Vector3(-89.90f, baseY, -61.35f), 3, m.PlinthDark, m.StoneWetGrey);
            c += BuildStackedTires(parent, "Pel2_PSW_Tires_1", new Vector3(-89.15f, baseY, -61.15f), 2, m.PlinthDark, m.StoneWetGrey);

            // 5. Props grounded al Este de Bld_KioscoReducidor (fuera de pasillo frontal y trigger)
            c += BuildDetailedPallet(parent, "Pel2_PSW_EastPallet", new Vector3(-63.45f, baseY, -64.00f), -4f, m.WoodWeathered);
            c += BuildFramedCrate(parent, "Pel2_PSW_EastCrate_0", new Vector3(-63.45f, baseY + 0.12f, -63.95f), 0.52f, 0.42f, 0.52f, 6f, m.CrateAged, m.WoodWeathered);
            c += BuildFramedCrate(parent, "Pel2_PSW_EastCrate_1", new Vector3(-63.45f, baseY + 0.12f, -65.40f), 0.48f, 0.38f, 0.48f, -9f, m.WoodWeathered, m.IronRusted);
            c += PlaceMetalDrum(parent, "Pel2_PSW_EastDrum", new Vector3(-63.25f, baseY, -62.20f), m.DrumDark, m.IronRusted);

            // 6. Caños de desagüe pluvial con abrazaderas y tolva superior al ras de muros reales (debajo de cornisa, 0 flotantes)
            var garitoGo = GameObject.Find("Bld_GaritoClandestino");
            Bounds garWall = garitoGo != null ? GetRendererBounds(garitoGo) : new Bounds(new Vector3(-78.5f, 2.5f, -62.36f), new Vector3(13.16f, 5f, 11.2f));
            if (garitoGo != null && (TryGetSubmeshWorldBounds(garitoGo, "BrickSootRed", out Bounds gb) || TryGetSubmeshWorldBounds(garitoGo, "BrickWarm", out gb)))
                garWall = gb;
            float gPipeH = 4.45f;
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Garito_NW", new Vector3(garWall.min.x, baseY, garWall.max.z - 0.55f), 270f, gPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Garito_NE", new Vector3(garWall.max.x, baseY, garWall.max.z - 0.55f), 90f, gPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Garito_SW", new Vector3(garWall.min.x, baseY, garWall.min.z + 0.55f), 270f, gPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Garito_SE", new Vector3(garWall.max.x, baseY, garWall.min.z + 0.55f), 90f, gPipeH, m.Galvanized, m.IronRusted);

            var kioscoPipeGo = GameObject.Find("Bld_KioscoReducidor");
            Bounds kioWall = kioscoPipeGo != null ? GetRendererBounds(kioscoPipeGo) : new Bounds(new Vector3(-67.5f, 2.2f, -58.94f), new Vector3(5.6f, 4.5f, 5.7f));
            if (kioscoPipeGo != null && (TryGetSubmeshWorldBounds(kioscoPipeGo, "PlasterOchreAged", out Bounds kb) || TryGetSubmeshWorldBounds(kioscoPipeGo, "DirtyPlaster", out kb)))
                kioWall = kb;
            float kPipeH = 3.70f;
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Kiosco_NW", new Vector3(kioWall.min.x, baseY, kioWall.max.z - 0.50f), 270f, kPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Kiosco_NE", new Vector3(kioWall.max.x, baseY, kioWall.max.z - 0.50f), 90f, kPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Kiosco_SW", new Vector3(kioWall.min.x, baseY, kioWall.min.z + 0.50f), 270f, kPipeH, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_Kiosco_SE", new Vector3(kioWall.max.x, baseY, kioWall.min.z + 0.50f), 90f, kPipeH, m.Galvanized, m.IronRusted);

            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_PNW_W0_SW", new Vector3(-91.32f, baseY, -39.62f), 180f, 4.95f, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_PNW_W0_SE", new Vector3(-85.38f, baseY, -39.62f), 180f, 4.95f, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_PNW_E0_SW", new Vector3(-80.12f, baseY, -39.62f), 180f, 6.50f, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_PNW_E0_SE", new Vector3(-74.18f, baseY, -39.62f), 180f, 6.50f, m.Galvanized, m.IronRusted);
            c += BuildDrainpipeWithBrackets(parent, "Pel2_Pipe_PNC_W0_SW", new Vector3(-58.85f, baseY, -42.10f), 180f, 4.95f, m.Galvanized, m.IronRusted);

            // 7. Unidades exteriores de aire acondicionado / extractores con ménsulas y rejilla (sin tapar carteles!)
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Garito_W0", new Vector3(garWall.min.x, baseY + 3.25f, -60.60f), 270f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Garito_W1", new Vector3(garWall.min.x, baseY + 3.25f, -64.40f), 270f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Garito_E0", new Vector3(garWall.max.x, baseY + 3.30f, -62.40f), 90f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Garito_S0", new Vector3(-74.60f, baseY + 3.40f, garWall.min.z), 180f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Kiosco_W0", new Vector3(kioWall.min.x, baseY + 2.85f, -59.20f), 270f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_Kiosco_S0", new Vector3(-67.50f, baseY + 2.85f, kioWall.min.z), 180f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_PNW_E0", new Vector3(-75.25f, baseY + 2.45f, -39.62f), 180f, m.Galvanized, m.SheetDark, m.IronRusted);
            c += BuildAcUnitWithBrackets(parent, "Pel2_AC_PNW_W0", new Vector3(-86.30f, baseY + 2.45f, -39.62f), 180f, m.Galvanized, m.SheetDark, m.IronRusted);

            // 8. Rejas y marcos en ventanas Sur de P_NW (alineadas dinámicamente al vidrio real) y Este de Kiosco
            var pnwE0 = GameObject.Find("Bld_P_NW_E_0");
            if (pnwE0 != null)
            {
                var sw = FindGlassClustersOnFace(pnwE0, Vector3.back, -39.10f, 0.4f, 4.0f);
                for (int i = 0; i < sw.Count; i++)
                {
                    Bounds wb = sw[i];
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_PNW_E0_WinS_{i}", new Vector3(wb.center.x, wb.center.y, -39.63f), 180f, wb.size.x, wb.size.y, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_PNW_E0_GrilleS_{i}", new Vector3(wb.center.x, wb.center.y, -39.70f), 180f, wb.size.x, wb.size.y, 5, m.IronRusted);
                }
            }
            var pnwW0 = GameObject.Find("Bld_P_NW_W_0");
            if (pnwW0 != null)
            {
                var sw = FindGlassClustersOnFace(pnwW0, Vector3.back, -39.10f, 0.4f, 4.0f);
                for (int i = 0; i < sw.Count; i++)
                {
                    Bounds wb = sw[i];
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_PNW_W0_WinS_{i}", new Vector3(wb.center.x, wb.center.y, -39.63f), 180f, wb.size.x, wb.size.y, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_PNW_W0_GrilleS_{i}", new Vector3(wb.center.x, wb.center.y, -39.70f), 180f, wb.size.x, wb.size.y, 5, m.IronRusted);
                }
            }
            var kioscoGo = GameObject.Find("Bld_KioscoReducidor");
            if (kioscoGo != null)
            {
                var ew = FindGlassClustersOnFace(kioscoGo, Vector3.right, -65.20f, 0.4f, 3.2f);
                for (int i = 0; i < ew.Count; i++)
                {
                    Bounds wb = ew[i];
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_Kiosco_WinE_{i}", new Vector3(-64.68f, wb.center.y, wb.center.z), 90f, wb.size.z, wb.size.y, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_Kiosco_GrilleE_{i}", new Vector3(-64.61f, wb.center.y, wb.center.z), 90f, wb.size.z, wb.size.y, 4, m.IronRusted);
                }
                var ww = FindGlassClustersOnFace(kioscoGo, Vector3.left, -69.80f, 0.4f, 3.2f);
                for (int i = 0; i < ww.Count; i++)
                {
                    Bounds wb = ww[i];
                    c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Pel2_Kiosco_WinW_{i}", new Vector3(-70.32f, wb.center.y, wb.center.z), 270f, wb.size.z, wb.size.y, m.IronRusted, m.StoneWetGrey);
                    c += BuildIronWindowGrille(parent, $"Pel2_Kiosco_GrilleW_{i}", new Vector3(-70.39f, wb.center.y, wb.center.z), 270f, wb.size.z, wb.size.y, 4, m.IronRusted);
                }
            }

            // 9. Cartelería de barrio gastada en las fachadas Sur de P_NW (visibles en 07_peligroso02_north_facades_noon.png)
            c += CityPolishToolkit.BuildOrientedFacadeSign(parent, "SignPel_PNW_Taller", "TALLER MECANICO", new Vector3(-77.15f, 4.95f, -39.62f), 180f, 3.90f, 0.56f, m.SignBackingRust, m.SignTrimSteel, new Color(0.96f, 0.87f, 0.64f), 0.036f);
            c += CityPolishToolkit.BuildOrientedFacadeSign(parent, "SignPel_PNW_Ferreteria", "FERRETERIA", new Vector3(-88.36f, 3.92f, -39.62f), 180f, 3.30f, 0.54f, m.SignBackingPetrol, m.SignTrimRust, new Color(0.94f, 0.92f, 0.82f), 0.038f);
            // Cajas eléctricas en muros Sur de P_NW
            c += PlaceOrientedUtilityBox(parent, "Pel2_Elec_PNW_E0", new Vector3(-74.55f, baseY, -39.62f), 180f, m.Galvanized, m.IronRusted);
            c += PlaceOrientedUtilityBox(parent, "Pel2_Elec_PNW_W0", new Vector3(-85.80f, baseY, -39.62f), 180f, m.Galvanized, m.IronRusted);

            // 10. Bolardos metálicos oxidados en esquinas de cordón (fuera de estacionamiento, NPCs y postes)
            float[] pswWestBollards = { -91.6f, -89.8f, -88.0f };
            for (int i = 0; i < pswWestBollards.Length; i++)
                c += BuildIronBollard(parent, $"Pel2_Bollard_PSW_W_{i}", new Vector3(pswWestBollards[i], baseY, -54.55f), m.IronRusted, m.SheetDark, m.NeonAmberDim);
            float[] pswEastBollards = { -63.1f, -61.8f };
            for (int i = 0; i < pswEastBollards.Length; i++)
                c += BuildIronBollard(parent, $"Pel2_Bollard_PSW_E_{i}", new Vector3(pswEastBollards[i], baseY, -54.55f), m.IronRusted, m.SheetDark, m.NeonAmberDim);
            float[] pnwSouthBollards = { -91.4f, -89.4f, -87.4f, -80.4f, -78.8f, -74.2f, -72.4f };
            for (int i = 0; i < pnwSouthBollards.Length; i++)
                c += BuildIronBollard(parent, $"Pel2_Bollard_PNW_S_{i}", new Vector3(pnwSouthBollards[i], baseY, -44.45f), m.IronRusted, m.SheetDark, m.NeonAmberDim);

            // 11. Bancos urbanos gastados y macetones con arbustos low-poly en P_NW Sur y P_SW Oeste
            c += BuildSlattedBench(parent, "Pel2_Bench_PNW_0", new Vector3(-78.60f, baseY, -42.55f), 180f, m.WoodWeathered, m.IronRusted);
            c += BuildSlattedBench(parent, "Pel2_Bench_PNW_1", new Vector3(-74.60f, baseY, -42.55f), 180f, m.WoodWeathered, m.IronRusted);
            c += BuildSlattedBench(parent, "Pel2_Bench_PSW_W", new Vector3(-88.60f, baseY, -58.60f), 0f, m.WoodWeathered, m.IronRusted);

            c += BuildShrubPlanter(parent, "Pel2_ShrubPlanter_PNW_0", new Vector3(-80.10f, baseY, -40.55f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark, m.LeafOliveDark, m.LeafDusty);
            c += BuildShrubPlanter(parent, "Pel2_ShrubPlanter_PNW_1", new Vector3(-74.10f, baseY, -40.55f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark, m.LeafMuted, m.LeafShadow);
            c += BuildShrubPlanter(parent, "Pel2_ShrubPlanter_PNW_2", new Vector3(-91.10f, baseY, -40.55f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark, m.LeafOliveDark, m.LeafShadow);
            c += BuildShrubPlanter(parent, "Pel2_ShrubPlanter_PSW_W", new Vector3(-86.20f, baseY, -55.85f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark, m.LeafMuted, m.LeafDusty);
            c += BuildShrubPlanter(parent, "Pel2_ShrubPlanter_PSW_E", new Vector3(-63.40f, baseY, -55.85f), m.PlasterConcreteStained, s.PlanterSoil, m.PlinthDark, m.LeafOliveDark, m.LeafDusty);

            // 12. Gabinetes técnicos / cajas de medidor en vereda Norte (pegadas a P_NW) y detalles en P_SW
            c += BuildStreetUtilityCabinet(parent, "Pel2_Cabinet_PNW_W", new Vector3(-83.60f, baseY, -40.20f), 180f, m.Galvanized, m.PlinthDark, m.IronRusted);
            c += BuildStreetUtilityCabinet(parent, "Pel2_Cabinet_PSW_E", new Vector3(-62.95f, baseY, -60.20f), 0f, m.Galvanized, m.PlinthDark, m.IronRusted);

            // 13. Placa protectora y rejas sutiles sobre alcantarillas E-O (detalle horizontal flush)
            float[] grateXs = { -64.80f, -75.20f, -88.20f };
            for (int g = 0; g < grateXs.Length; g++)
            {
                for (int r = -1; r <= 1; r++)
                {
                    CityPolishToolkit.CreateBox(parent, $"Pel2_GrateRib_{g}_{r + 1}", new Vector3(grateXs[g] + r * 0.24f, CityPolishToolkit.RoadTopY + 0.017f, -53.68f), new Vector3(0.05f, 0.012f, 0.50f), m.IronRusted);
                    c++;
                }
            }

            return c;
        }

        private static int BuildLowBrickWallZ(GameObject parent, string tag, float x, float zA, float zB, float baseY, PeligrosoPalette m)
        {
            float lo = Mathf.Min(zA, zB);
            float hi = Mathf.Max(zA, zB);
            float len = hi - lo;
            float mid = (lo + hi) * 0.5f;
            int c = 0;
            CityPolishToolkit.CreateBox(parent, $"{tag}_Plinth", new Vector3(x, baseY + 0.20f, mid), new Vector3(0.38f, 0.42f, len), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Body", new Vector3(x, baseY + 0.80f, mid), new Vector3(0.30f, 0.82f, len), m.BrickDarkWorn, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Cap", new Vector3(x, baseY + 1.24f, mid), new Vector3(0.42f, 0.10f, len + 0.08f), m.StoneWetGrey);
            c += 3;
            for (int i = 0; i < 3; i++)
            {
                float pz = Mathf.Lerp(lo + 0.18f, hi - 0.18f, i / 2f);
                CityPolishToolkit.CreateBox(parent, $"{tag}_Pier_{i}", new Vector3(x, baseY + 0.72f, pz), new Vector3(0.44f, 1.46f, 0.36f), m.PlasterConcreteStained, keepCollider: true);
                CityPolishToolkit.CreateBox(parent, $"{tag}_PierCap_{i}", new Vector3(x, baseY + 1.48f, pz), new Vector3(0.50f, 0.08f, 0.42f), m.StoneWetGrey);
                c += 2;
            }
            return c;
        }

        private static int BuildCorrugatedLeanTo(GameObject parent, string tag, float xMin, float xMax, float zMin, float zMax, float baseY, PeligrosoPalette m)
        {
            float cx = (xMin + xMax) * 0.5f;
            float cz = (zMin + zMax) * 0.5f;
            float wX = xMax - xMin;
            float wZ = zMax - zMin;
            int c = 0;

            float[] postZs = { zMin + 0.25f, cz, zMax - 0.25f };
            for (int i = 0; i < postZs.Length; i++)
            {
                CityPolishToolkit.CreateBox(parent, $"{tag}_PostF_{i}", new Vector3(xMax - 0.12f, baseY + 1.15f, postZs[i]), new Vector3(0.11f, 2.32f, 0.11f), m.IronRusted, keepCollider: true);
                CityPolishToolkit.CreateBox(parent, $"{tag}_FootF_{i}", new Vector3(xMax - 0.12f, baseY + 0.10f, postZs[i]), new Vector3(0.24f, 0.22f, 0.24f), m.PlinthDark);
                c += 2;
            }
            CityPolishToolkit.CreateBox(parent, $"{tag}_BeamF", new Vector3(xMax - 0.12f, baseY + 2.30f, cz), new Vector3(0.12f, 0.12f, wZ), m.IronRusted);
            CityPolishToolkit.CreateBox(parent, $"{tag}_BeamB", new Vector3(xMin + 0.12f, baseY + 2.66f, cz), new Vector3(0.12f, 0.12f, wZ), m.IronRusted);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Roof", new Vector3(cx, baseY + 2.52f, cz), Quaternion.Euler(0f, 0f, -7f), new Vector3(wX + 0.22f, 0.08f, wZ + 0.20f), m.SheetRust);
            CityPolishToolkit.CreateBox(parent, $"{tag}_TrimF", new Vector3(xMax + 0.08f, baseY + 2.32f, cz), new Vector3(0.06f, 0.14f, wZ + 0.22f), m.SheetDark);
            return c + 4;
        }

        private static int BuildDetailedPallet(GameObject parent, string tag, Vector3 groundPos, float yaw, Material woodMat)
        {
            var root = new GameObject(tag);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            int c = 0;
            for (int r = -1; r <= 1; r++)
            {
                var run = GameObject.CreatePrimitive(PrimitiveType.Cube);
                run.name = $"{tag}_Run_{r + 1}";
                run.transform.SetParent(root.transform, false);
                run.transform.localPosition = new Vector3(r * 0.42f, 0.045f, 0f);
                run.transform.localScale = new Vector3(0.09f, 0.09f, 1.12f);
                run.GetComponent<Renderer>().sharedMaterial = woodMat;
                UnityEngine.Object.DestroyImmediate(run.GetComponent<Collider>());
                c++;
            }
            for (int b = 0; b < 5; b++)
            {
                var slat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slat.name = $"{tag}_Slat_{b}";
                slat.transform.SetParent(root.transform, false);
                slat.transform.localPosition = new Vector3(0f, 0.105f, -0.46f + b * 0.23f);
                slat.transform.localScale = new Vector3(1.02f, 0.03f, 0.16f);
                slat.GetComponent<Renderer>().sharedMaterial = woodMat;
                UnityEngine.Object.DestroyImmediate(slat.GetComponent<Collider>());
                c++;
            }
            return c;
        }

        private static int BuildFramedCrate(GameObject parent, string tag, Vector3 groundPos, float sx, float sy, float sz, float yaw, Material bodyMat, Material trimMat)
        {
            var root = new GameObject(tag);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = $"{tag}_Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, sy * 0.5f, 0f);
            body.transform.localScale = new Vector3(sx, sy, sz);
            body.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var bandT = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bandT.name = $"{tag}_BandT";
            bandT.transform.SetParent(root.transform, false);
            bandT.transform.localPosition = new Vector3(0f, sy - 0.03f, 0f);
            bandT.transform.localScale = new Vector3(sx + 0.03f, 0.06f, sz + 0.03f);
            bandT.GetComponent<Renderer>().sharedMaterial = trimMat;
            UnityEngine.Object.DestroyImmediate(bandT.GetComponent<Collider>());

            var bandB = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bandB.name = $"{tag}_BandB";
            bandB.transform.SetParent(root.transform, false);
            bandB.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            bandB.transform.localScale = new Vector3(sx + 0.03f, 0.06f, sz + 0.03f);
            bandB.GetComponent<Renderer>().sharedMaterial = trimMat;
            UnityEngine.Object.DestroyImmediate(bandB.GetComponent<Collider>());

            var slatM = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slatM.name = $"{tag}_SlatM";
            slatM.transform.SetParent(root.transform, false);
            slatM.transform.localPosition = new Vector3(0f, sy * 0.5f, 0f);
            slatM.transform.localScale = new Vector3(sx + 0.025f, 0.05f, sz + 0.025f);
            slatM.GetComponent<Renderer>().sharedMaterial = trimMat;
            UnityEngine.Object.DestroyImmediate(slatM.GetComponent<Collider>());

            return 4;
        }

        private static int BuildStackedTires(GameObject parent, string tag, Vector3 groundPos, int count, Material rubberMat, Material rimMat)
        {
            int c = 0;
            for (int i = 0; i < count; i++)
            {
                float y = groundPos.y + 0.11f + i * 0.22f;
                float ox = (i % 2 == 0) ? 0f : 0.03f;
                var outer = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                outer.name = $"{tag}_Tire_{i}";
                outer.transform.SetParent(parent.transform, false);
                outer.transform.position = new Vector3(groundPos.x + ox, y, groundPos.z);
                outer.transform.localScale = new Vector3(0.64f, 0.11f, 0.64f);
                outer.GetComponent<Renderer>().sharedMaterial = rubberMat;

                var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                hub.name = $"{tag}_Hub_{i}";
                hub.transform.SetParent(parent.transform, false);
                hub.transform.position = new Vector3(groundPos.x + ox, y + 0.005f, groundPos.z);
                hub.transform.localScale = new Vector3(0.32f, 0.115f, 0.32f);
                hub.GetComponent<Renderer>().sharedMaterial = rimMat;
                UnityEngine.Object.DestroyImmediate(hub.GetComponent<Collider>());
                c += 2;
            }
            return c;
        }

        private static int BuildDrainpipeWithBrackets(GameObject parent, string tag, Vector3 groundCornerPos, float yawOutward, float height, Material pipeMat, Material bracketMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 pBase = groundCornerPos + outward * 0.08f;
            int c = 0;

            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Pipe", pBase + Vector3.up * (height * 0.5f), rot, new Vector3(0.10f, height, 0.10f), pipeMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Hopper", pBase + Vector3.up * (height - 0.12f) + outward * 0.04f, rot, new Vector3(0.22f, 0.22f, 0.22f), bracketMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Spout", pBase + Vector3.up * 0.14f + outward * 0.10f, rot * Quaternion.Euler(35f, 0f, 0f), new Vector3(0.11f, 0.26f, 0.11f), pipeMat);
            c += 3;

            for (int b = 0; b < 4; b++)
            {
                float by = Mathf.Lerp(0.75f, height - 0.65f, b / 3f);
                CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Bracket_{b}", pBase + Vector3.up * by - outward * 0.02f, rot, new Vector3(0.17f, 0.06f, 0.16f), bracketMat);
                c++;
            }
            return c;
        }

        private static int BuildAcUnitWithBrackets(GameObject parent, string tag, Vector3 wallCenterPos, float yawOutward, Material bodyMat, Material darkMat, Material bracketMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            Vector3 cPos = wallCenterPos + outward * 0.24f;
            int c = 0;

            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Body", cPos, rot, new Vector3(0.84f, 0.56f, 0.42f), bodyMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_FanBox", cPos - right * 0.12f + outward * 0.22f, rot, new Vector3(0.42f, 0.42f, 0.04f), darkMat);
            for (int l = -1; l <= 1; l++)
            {
                CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Louver_{l + 1}", cPos - right * 0.12f + outward * 0.245f + Vector3.up * (l * 0.12f), rot, new Vector3(0.40f, 0.035f, 0.03f), bodyMat);
                c++;
            }
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_BrL", wallCenterPos + outward * 0.20f - right * 0.30f + Vector3.down * 0.30f, rot, new Vector3(0.06f, 0.06f, 0.40f), bracketMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_BrR", wallCenterPos + outward * 0.20f + right * 0.30f + Vector3.down * 0.30f, rot, new Vector3(0.06f, 0.06f, 0.40f), bracketMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Conduit", wallCenterPos + outward * 0.06f + right * 0.44f + Vector3.down * 0.18f, rot, new Vector3(0.05f, 0.46f, 0.05f), bracketMat);
            return c + 5;
        }

        private static int BuildIronWindowGrille(GameObject parent, string tag, Vector3 centerPos, float yawOutward, float width, float height, int verticalBars, Material ironMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 right = rot * Vector3.right;
            int c = 0;

            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_CrossT", centerPos + Vector3.up * (height * 0.36f), rot, new Vector3(width + 0.06f, 0.04f, 0.04f), ironMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_CrossB", centerPos - Vector3.up * (height * 0.36f), rot, new Vector3(width + 0.06f, 0.04f, 0.04f), ironMat);
            c += 2;
            for (int i = 0; i < verticalBars; i++)
            {
                float t = verticalBars > 1 ? (i / (float)(verticalBars - 1)) - 0.5f : 0f;
                CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Bar_{i}", centerPos + right * (t * (width - 0.16f)), rot, new Vector3(0.035f, height - 0.02f, 0.035f), ironMat);
                c++;
            }
            return c;
        }

        private static int BuildIronBollard(GameObject parent, string tag, Vector3 groundPos, Material bodyMat, Material baseMat, Material bandMat)
        {
            var baseFlange = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseFlange.name = $"{tag}_Base";
            baseFlange.transform.SetParent(parent.transform, false);
            baseFlange.transform.position = groundPos + Vector3.up * 0.04f;
            baseFlange.transform.localScale = new Vector3(0.24f, 0.04f, 0.24f);
            baseFlange.GetComponent<Renderer>().sharedMaterial = baseMat;
            UnityEngine.Object.DestroyImmediate(baseFlange.GetComponent<Collider>());

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = $"{tag}_Shaft";
            shaft.transform.SetParent(parent.transform, false);
            shaft.transform.position = groundPos + Vector3.up * 0.44f;
            shaft.transform.localScale = new Vector3(0.13f, 0.42f, 0.13f);
            shaft.GetComponent<Renderer>().sharedMaterial = bodyMat;

            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = $"{tag}_Band";
            band.transform.SetParent(parent.transform, false);
            band.transform.position = groundPos + Vector3.up * 0.72f;
            band.transform.localScale = new Vector3(0.145f, 0.045f, 0.145f);
            band.GetComponent<Renderer>().sharedMaterial = bandMat;
            UnityEngine.Object.DestroyImmediate(band.GetComponent<Collider>());

            return 3;
        }

        private static int BuildSlattedBench(GameObject parent, string tag, Vector3 groundPos, float yaw, Material woodMat, Material ironMat)
        {
            var root = new GameObject(tag);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            int c = 0;

            float[] legXs = { -0.74f, 0.74f };
            for (int i = 0; i < legXs.Length; i++)
            {
                var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                leg.name = $"{tag}_Leg_{i}";
                leg.transform.SetParent(root.transform, false);
                leg.transform.localPosition = new Vector3(legXs[i], 0.22f, 0f);
                leg.transform.localScale = new Vector3(0.08f, 0.46f, 0.48f);
                leg.GetComponent<Renderer>().sharedMaterial = ironMat;

                var backPost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backPost.name = $"{tag}_BackPost_{i}";
                backPost.transform.SetParent(root.transform, false);
                backPost.transform.localPosition = new Vector3(legXs[i], 0.62f, -0.22f);
                backPost.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                backPost.transform.localScale = new Vector3(0.07f, 0.46f, 0.07f);
                backPost.GetComponent<Renderer>().sharedMaterial = ironMat;
                UnityEngine.Object.DestroyImmediate(backPost.GetComponent<Collider>());
                c += 2;
            }
            for (int s = -1; s <= 1; s++)
            {
                var seat = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seat.name = $"{tag}_Seat_{s + 1}";
                seat.transform.SetParent(root.transform, false);
                seat.transform.localPosition = new Vector3(0f, 0.46f, s * 0.14f);
                seat.transform.localScale = new Vector3(1.76f, 0.05f, 0.11f);
                seat.GetComponent<Renderer>().sharedMaterial = woodMat;
                UnityEngine.Object.DestroyImmediate(seat.GetComponent<Collider>());
                c++;
            }
            for (int b = 0; b < 2; b++)
            {
                var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
                back.name = $"{tag}_Back_{b}";
                back.transform.SetParent(root.transform, false);
                back.transform.localPosition = new Vector3(0f, 0.66f + b * 0.17f, -0.21f - b * 0.03f);
                back.transform.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                back.transform.localScale = new Vector3(1.76f, 0.11f, 0.045f);
                back.GetComponent<Renderer>().sharedMaterial = woodMat;
                UnityEngine.Object.DestroyImmediate(back.GetComponent<Collider>());
                c++;
            }
            return c;
        }

        private static int BuildShrubPlanter(GameObject parent, string tag, Vector3 groundPos, Material concreteMat, Material soilMat, Material trimMat, Material leafA, Material leafB)
        {
            CityPolishToolkit.CreateBox(parent, $"{tag}_Rim", groundPos + Vector3.up * 0.22f, new Vector3(1.12f, 0.46f, 0.72f), concreteMat, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Cap", groundPos + Vector3.up * 0.46f, new Vector3(1.20f, 0.07f, 0.80f), trimMat);
            CityPolishToolkit.CreateBox(parent, $"{tag}_Soil", groundPos + Vector3.up * 0.42f, new Vector3(0.92f, 0.10f, 0.52f), soilMat);

            var cA = CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_ShrubA", groundPos + new Vector3(-0.18f, 0.64f, 0.02f), Quaternion.Euler(14f, 22f, 18f), new Vector3(0.36f, 0.36f, 0.36f), leafA);
            var cB = CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_ShrubB", groundPos + new Vector3(0.16f, 0.60f, -0.04f), Quaternion.Euler(-18f, 48f, -12f), new Vector3(0.30f, 0.30f, 0.30f), leafB);
            var cC = CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_ShrubC", groundPos + new Vector3(0.02f, 0.74f, 0.05f), Quaternion.Euler(28f, -30f, 10f), new Vector3(0.26f, 0.26f, 0.26f), leafA);
            _ = cA; _ = cB; _ = cC;
            return 6;
        }

        private static int PlaceOrientedUtilityBox(GameObject parent, string tag, Vector3 groundPos, float yawOutward, Material boxMat, Material conduitMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            CityPolishToolkit.CreateOrientedBox(parent, tag, groundPos + Vector3.up * 1.42f + outward * 0.10f, rot, new Vector3(0.42f, 0.56f, 0.18f), boxMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_ConduitDown", groundPos + Vector3.up * 0.60f + outward * 0.05f, rot, new Vector3(0.05f, 1.24f, 0.05f), conduitMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_ConduitUp", groundPos + Vector3.up * 2.34f + outward * 0.05f, rot, new Vector3(0.05f, 1.28f, 0.05f), conduitMat);
            return 3;
        }

        private static int BuildStreetUtilityCabinet(GameObject parent, string tag, Vector3 groundPos, float yaw, Material bodyMat, Material baseMat, Material trimMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 outward = rot * Vector3.forward;
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Base", groundPos + Vector3.up * 0.12f, rot, new Vector3(0.76f, 0.26f, 0.44f), baseMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Body", groundPos + Vector3.up * 0.78f, rot, new Vector3(0.70f, 1.08f, 0.38f), bodyMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_DoorSeam", groundPos + Vector3.up * 0.78f + outward * 0.195f, rot, new Vector3(0.03f, 0.96f, 0.03f), trimMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Roof", groundPos + Vector3.up * 1.35f, rot, new Vector3(0.76f, 0.07f, 0.44f), trimMat);
            return 4;
        }

        /// <summary>
        /// Detecta clusters reales de vértices de vidrio (GlassDark/GlassLit) sobre una cara dada del edificio,
        /// para encuadrar marcos y rejas con precisión exacta (sin tapar puertas ni desalinear ventanas).
        /// </summary>
        private static List<Bounds> FindGlassClustersOnFace(GameObject go, Vector3 faceNormal, float minPlaneCoord, float minY, float maxY)
        {
            var result = new List<Bounds>();
            var mf = go.GetComponentInChildren<MeshFilter>();
            var mr = go.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return result;

            var mesh = mf.sharedMesh;
            var mats = mr.sharedMaterials;
            var verts = mesh.vertices;
            var points = new List<Vector3>();

            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (mats[s] == null) continue;
                string mn = mats[s].name;
                if (mn.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) < 0) continue;

                var tris = mesh.GetTriangles(s);
                for (int i = 0; i < tris.Length; i++)
                {
                    Vector3 wp = mf.transform.TransformPoint(verts[tris[i]]);
                    if (wp.y < minY || wp.y > maxY) continue;
                    float proj = Vector3.Dot(wp, faceNormal);
                    Vector3 refPt = new Vector3(
                        Mathf.Abs(faceNormal.x) > 0.5f ? minPlaneCoord : 0f,
                        0f,
                        Mathf.Abs(faceNormal.z) > 0.5f ? minPlaneCoord : 0f);
                    float thresh = Vector3.Dot(refPt, faceNormal);
                    if (proj < thresh) continue;
                    points.Add(wp);
                }
            }

            if (points.Count == 0) return result;

            // Agrupar vértices cercanos en el eje tangencial (X para N/S, Z para E/O)
            bool groupByX = Mathf.Abs(faceNormal.z) > 0.5f;
            points.Sort((a, b) => groupByX ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));

            Bounds cur = new Bounds(points[0], Vector3.zero);
            for (int i = 1; i < points.Count; i++)
            {
                float gap = groupByX ? (points[i].x - cur.max.x) : (points[i].z - cur.max.z);
                if (gap > 0.55f)
                {
                    if (cur.size.y > 0.35f && (groupByX ? cur.size.x : cur.size.z) > 0.35f)
                        result.Add(cur);
                    cur = new Bounds(points[i], Vector3.zero);
                }
                else
                {
                    cur.Encapsulate(points[i]);
                }
            }
            if (cur.size.y > 0.35f && (groupByX ? cur.size.x : cur.size.z) > 0.35f)
                result.Add(cur);

            return result;
        }

        private static void PlaceOilStain(GameObject parent, string name, Vector3 pos, Vector3 scale, float yaw, Material matOil)
        {
            if (matOil == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent.transform, false);
            q.transform.position = new Vector3(pos.x, CityPolishToolkit.RoadTopY + 0.006f, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = scale;
            q.GetComponent<Renderer>().sharedMaterial = matOil;
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        private static void PlaceEastWestSewerGrate(GameObject parent, string name, Vector3 pos)
        {
            Material matGrate = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_SewerGrate.mat");
            if (matGrate == null) return;
            CityPolishToolkit.CreateBox(parent, name, new Vector3(pos.x, CityPolishToolkit.RoadTopY + 0.008f, pos.z), new Vector3(0.95f, 0.016f, 0.55f), matGrate);
        }

        private static void PlaceLampFlyerOnObject(GameObject parent, string name, GameObject lampGo, float faceNormalX, float heightAboveSidewalk, float tiltDeg)
        {
            if (lampGo == null) return;
            CityPolishToolkit.PlaceLampFlyer(parent, name, lampGo.name, faceNormalX, heightAboveSidewalk, tiltDeg);
        }

        private static Bounds GetRendererBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static bool TryGetSubmeshWorldBounds(GameObject go, string matNameContains, out Bounds worldBounds)
        {
            return TryGetSubmeshWorldBoundsAboveY(go, matNameContains, float.MinValue, out worldBounds);
        }

        private static bool TryGetSubmeshWorldBoundsAboveY(GameObject go, string matNameContains, float minY, out Bounds worldBounds)
        {
            worldBounds = new Bounds();
            var mf = go.GetComponentInChildren<MeshFilter>();
            var mr = go.GetComponentInChildren<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null) return false;

            var mesh = mf.sharedMesh;
            var mats = mr.sharedMaterials;
            int subIdx = -1;
            for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
            {
                if (mats[s] != null && mats[s].name.IndexOf(matNameContains, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    subIdx = s;
                    break;
                }
            }
            if (subIdx < 0) return false;

            var verts = mesh.vertices;
            var tris = mesh.GetTriangles(subIdx);
            if (tris.Length == 0) return false;

            Vector3 wMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 wMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool any = false;
            for (int i = 0; i < tris.Length; i++)
            {
                Vector3 wp = mf.transform.TransformPoint(verts[tris[i]]);
                if (wp.y < minY) continue;
                wMin = Vector3.Min(wMin, wp);
                wMax = Vector3.Max(wMax, wp);
                any = true;
            }
            if (!any) return false;
            worldBounds = new Bounds((wMin + wMax) * 0.5f, wMax - wMin);
            return true;
        }

        // =====================================================================
        // STATIC BATCHING EN ENTORNO EXISTENTE DEL BARRIO PELIGROSO
        // =====================================================================
        private static int MarkExistingPeligrosoEnvironmentStatic()
        {
            int marked = 0;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

            string[] exactTargets =
            {
                // Edificios Peligroso (solo MeshRenderer estáticos, SIN tocar Garito_Interior ni NPCs ni TrafficLights)
                "Bld_P_NE_BolicheB", "Bld_P_NE_CasaW0", "Bld_P_NE_CasaE0", "Bld_P_NE_CasaE1",
                "Bld_P_NC_E_0", "Bld_P_NC_E_1", "Bld_P_NC_E_2", "Bld_P_NC_E_3",
                "Bld_P_NC_W_0", "Bld_P_NC_W_1", "Bld_P_NC_W_2", "Bld_P_NC_W_3",
                "Bld_P_NW_BolicheA", "Bld_P_NW_W_0", "Bld_P_NW_W_1", "Bld_P_NW_E_0", "Bld_P_NW_E_1",
                "Bld_P_SW_CasaS0", "Bld_P_SW_CasaS1", "Bld_P_SW_CasaS2",
                "Bld_P_SC_E_0", "Bld_P_SC_E_1", "Bld_P_SC_E_2", "Bld_P_SC_E_3",
                "Bld_P_SE_E_0", "Bld_P_SE_E_1", "Bld_P_SE_E_2", "Bld_P_SE_E_3",
                "Bld_P_SE_W_0", "Bld_P_SE_W_1", "Bld_P_SE_W_2", "Bld_P_SE_W_3",
                "Bld_GaritoClandestino", "Bld_KioscoReducidor",
                // Mobiliario, postes, señales e hidrantes
                "BusStop_Peligroso",
                "Lamp_AvS_0", "Lamp_AvS_1", "Lamp_AvS_2",
                "Hydrant_zone_peligroso_01_0", "Hydrant_zone_peligroso_02_0",
                "Sign_Boliche", "Sign_Garito", "Sign_KioscoReducidor", "Sign_Peligroso",
                "Sign_P_zone_peligroso_01", "Sign_NoPark_zone_peligroso_01_0",
                "Sign_P_zone_peligroso_02", "Sign_NoPark_zone_peligroso_02_0",
                "Sign_OneWay_Road_Pel_EW_Mid", "Sign_OneWay_Road_Pel_NS_East",
                "Sign_OneWay_Road_Pel_NS_West_N", "Sign_OneWay_Road_Pel_NS_West_S",
                "Sign_WrongWay_Road_Pel_EW_Mid", "Sign_WrongWay_Road_Pel_NS_East",
                "Sign_WrongWay_Road_Pel_NS_West_N", "Sign_WrongWay_Road_Pel_NS_West_S",
            };

            foreach (var name in exactTargets)
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                if (go.GetComponentInParent<TrafficLightIntersection>() != null) continue;
                if (IsInsideGaritoInterior(go.transform)) continue;

                var rends = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i].gameObject.GetComponentInParent<Rigidbody>() != null) continue;
                    if (IsInsideGaritoInterior(rends[i].transform)) continue;
                    GameObjectUtility.SetStaticEditorFlags(rends[i].gameObject, flags);
                    marked++;
                }
            }
            return marked;
        }

        private static bool IsInsideGaritoInterior(Transform t)
        {
            while (t != null)
            {
                if (t.name == "Garito_Interior") return true;
                t = t.parent;
            }
            return false;
        }

        // =====================================================================
        // RANCHADA CON BARRIL DE FUEGO Y 3 INDIGENTES (PLAYÓN TRASERO GARITO)
        // =====================================================================
        private const string ParticleTexDir = "Assets/_Project/Art/Textures/DistrictPolish/Peligroso";
        private const string PeligrosoMeshDir = "Assets/_Project/Art/Meshes/DistrictPolish/Peligroso";
        private static readonly string[] NpcStripComponentNames =
        {
            "NpcBrain",
            "PedestrianAI",
            "PerceptionSensor",
            "Damageable",
            "NpcAnimatorBridge",
            "NavMeshAgent",
            "Rigidbody",
        };

        private static int BuildGaritoBackyardFireCamp(GameObject p2Root, SharedPalette s, PeligrosoPalette m, float baseY)
        {
            var campRoot = new GameObject("Pel2_PSW_BurnBarrelCamp_Root");
            campRoot.transform.SetParent(p2Root.transform, false);

            var barrelPos = new Vector3(-76.50f, baseY, -76.50f);
            int c = 0;

            // --- 1. Manchas de suciedad/aceite grounded en el playón ---
            PlaceCampStain(campRoot, "Pel2_Camp_Stain_BarrelSoot", barrelPos, new Vector3(2.45f, 2.45f, 1f), 18f, s.OilStain, 0.006f);
            PlaceCampStain(campRoot, "Pel2_Camp_Stain_Tarp", new Vector3(-69.25f, baseY, -78.10f), new Vector3(3.60f, 3.20f, 1f), -12f, s.OilStain, 0.005f);
            PlaceCampStain(campRoot, "Pel2_Camp_Stain_Scrap", new Vector3(-83.60f, baseY, -77.10f), new Vector3(3.40f, 3.80f, 1f), 26f, s.OilStain, 0.005f);
            PlaceCampStain(campRoot, "Pel2_Camp_Stain_Path", new Vector3(-73.40f, baseY, -75.40f), new Vector3(2.20f, 1.85f, 1f), -31f, s.OilStain, 0.005f);
            c += 4;

            // --- 2. Barril con fuego (0 PointLight extra, puro emisivo HDR + ParticleSystem) ---
            c += BuildBurnBarrelWithFire(campRoot, barrelPos, m);

            // --- 3. 3 Indigentes alrededor del barril (sin IA/movimiento, pose Idle, pies grounded en baseY) ---
            c += SpawnCampHomelessNpc(
                campRoot,
                "Assets/_Project/Prefabs/NPCs/NPC_Civil_02_Gorra.prefab",
                "Pel2_Camp_Homeless_0",
                new Vector3(-78.15f, baseY, -75.85f),
                barrelPos,
                baseY,
                0.08f);
            c += SpawnCampHomelessNpc(
                campRoot,
                "Assets/_Project/Prefabs/NPCs/NPC_Civil_03_Pelado.prefab",
                "Pel2_Camp_Homeless_1",
                new Vector3(-74.95f, baseY, -75.70f),
                barrelPos,
                baseY,
                0.41f);
            c += SpawnCampHomelessNpc(
                campRoot,
                "Assets/_Project/Prefabs/NPCs/NPC_Civil_01_Basic.prefab",
                "Pel2_Camp_Homeless_2",
                new Vector3(-76.70f, baseY, -78.20f),
                barrelPos,
                baseY,
                0.73f);

            // --- 4. Ancla vacía para futura feature ---
            var dealerAnchor = new GameObject("Pel2_Camp_DealerAnchor");
            dealerAnchor.transform.SetParent(campRoot.transform, false);
            dealerAnchor.transform.position = new Vector3(-75.20f, baseY, -74.60f);
            Vector3 garitoAccess = new Vector3(-78.50f, baseY, -68.00f);
            Vector3 anchorDir = garitoAccess - dealerAnchor.transform.position;
            anchorDir.y = 0f;
            if (anchorDir.sqrMagnitude > 0.001f)
                dealerAnchor.transform.rotation = Quaternion.LookRotation(anchorDir.normalized, Vector3.up);

            // --- 5. Asientos improvisados en semicírculo (sin tapar NPCs ni corredor Norte) ---
            c += BuildCampPalletBench(campRoot, "Pel2_Camp_PalletBench", new Vector3(-78.40f, baseY, -77.90f), 48f, m.WoodWeathered, m.PlinthDark);
            c += BuildConcreteBlockSeat(campRoot, "Pel2_Camp_BlockSeat_0", new Vector3(-74.45f, baseY, -77.45f), -52f, m.PlasterConcreteStained, m.StoneWetGrey);
            c += BuildConcreteBlockSeat(campRoot, "Pel2_Camp_BlockSeat_1", new Vector3(-75.55f, baseY, -78.85f), -22f, m.StoneWetGrey, m.PlasterConcreteStained);
            c += BuildFramedCrate(campRoot, "Pel2_Camp_CrateSeat_0", new Vector3(-78.95f, baseY, -74.65f), 0.50f, 0.44f, 0.46f, 24f, m.CrateAged, m.WoodWeathered);
            c += BuildFramedCrate(campRoot, "Pel2_Camp_CrateSeat_1", new Vector3(-73.95f, baseY, -76.25f), 0.48f, 0.42f, 0.46f, -15f, m.WoodWeathered, m.IronRusted);
            // Leña suelta cerca del barril
            CityPolishToolkit.CreateOrientedBox(campRoot, "Pel2_Camp_Firewood_0", new Vector3(-77.42f, baseY + 0.05f, -76.85f), Quaternion.Euler(0f, 34f, 0f), new Vector3(0.56f, 0.09f, 0.11f), m.WoodWeathered);
            CityPolishToolkit.CreateOrientedBox(campRoot, "Pel2_Camp_Firewood_1", new Vector3(-77.52f, baseY + 0.05f, -77.00f), Quaternion.Euler(0f, 41f, 0f), new Vector3(0.52f, 0.09f, 0.10f), m.CrateAged);
            CityPolishToolkit.CreateOrientedBox(campRoot, "Pel2_Camp_Firewood_2", new Vector3(-77.46f, baseY + 0.13f, -76.93f), Quaternion.Euler(0f, 26f, 6f), new Vector3(0.48f, 0.08f, 0.10f), m.WoodWeathered);
            c += 3;

            // --- 6. Ranchada / refugio precario (lado SE: x∈[-71.8, -66.8], z∈[-80.4, -75.6]) ---
            c += BuildCampTarpShelter(campRoot, s, m, baseY);

            // --- 7. Rincón de chatarra y relleno visual (lado SO: x∈[-85.8, -81.2], z∈[-80.4, -74.2]) ---
            c += BuildCampScrapCorner(campRoot, s, m, baseY);

            // --- 8. Botellas y latas low-poly grounded ---
            c += PlaceLowPolyBottle(campRoot, "Pel2_Camp_Bottle_0", new Vector3(-73.92f, baseY + 0.42f, -76.18f), m.LeafOliveDark, m.HandleSteel);
            c += PlaceLowPolyCan(campRoot, "Pel2_Camp_Can_0", new Vector3(-74.06f, baseY + 0.42f, -76.33f), m.DrumRust);
            c += PlaceLowPolyBottle(campRoot, "Pel2_Camp_Bottle_1", new Vector3(-78.90f, baseY + 0.44f, -74.60f), m.PlasterOchreAged, m.HandleSteel);
            c += PlaceLowPolyCan(campRoot, "Pel2_Camp_Can_1", new Vector3(-76.02f, baseY, -75.95f), m.Galvanized);
            c += PlaceLowPolyBottle(campRoot, "Pel2_Camp_Bottle_2", new Vector3(-70.85f, baseY, -76.60f), m.LeafMuted, m.HandleSteel);
            c += PlaceLowPolyCan(campRoot, "Pel2_Camp_Can_2", new Vector3(-70.68f, baseY, -76.48f), m.SheetRust);

            return c;
        }

        private static int BuildBurnBarrelWithFire(GameObject parent, Vector3 groundPos, PeligrosoPalette m)
        {
            var root = new GameObject("Pel2_BurnBarrel");
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.47f, 0f);
            col.radius = 0.34f;
            col.height = 0.94f;
            col.direction = 1;

            int c = 0;
            // Tambor metálico oxidado con 3 aros de refuerzo
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Pel2_BurnBarrel_Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.46f, 0f);
            body.transform.localScale = new Vector3(0.62f, 0.46f, 0.62f);
            body.GetComponent<Renderer>().sharedMaterial = m.DrumRust;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            c++;

            float[] ribYs = { 0.22f, 0.56f, 0.90f };
            for (int i = 0; i < ribYs.Length; i++)
            {
                var rib = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rib.name = $"Pel2_BurnBarrel_Rib_{i}";
                rib.transform.SetParent(root.transform, false);
                rib.transform.localPosition = new Vector3(0f, ribYs[i], 0f);
                rib.transform.localScale = new Vector3(0.66f, 0.025f, 0.66f);
                rib.GetComponent<Renderer>().sharedMaterial = m.IronRusted;
                UnityEngine.Object.DestroyImmediate(rib.GetComponent<Collider>());
                c++;
            }

            // Interior oscuro/carbón y lecho de brasas
            var ash = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ash.name = "Pel2_BurnBarrel_AshBed";
            ash.transform.SetParent(root.transform, false);
            ash.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            ash.transform.localScale = new Vector3(0.56f, 0.03f, 0.56f);
            ash.GetComponent<Renderer>().sharedMaterial = m.PlinthDark;
            UnityEngine.Object.DestroyImmediate(ash.GetComponent<Collider>());

            var emberBed = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            emberBed.name = "Pel2_BurnBarrel_Embers";
            emberBed.transform.SetParent(root.transform, false);
            emberBed.transform.localPosition = new Vector3(0f, 0.925f, 0f);
            emberBed.transform.localScale = new Vector3(0.50f, 0.032f, 0.50f);
            emberBed.GetComponent<Renderer>().sharedMaterial = m.Embers;
            UnityEngine.Object.DestroyImmediate(emberBed.GetComponent<Collider>());
            c += 2;

            // Trocitos de brasa/carbón en relieve
            (Vector3 pos, Vector3 scale, Vector3 rot, bool hot)[] coals =
            {
                (new Vector3(-0.14f, 0.96f,  0.08f), new Vector3(0.11f, 0.07f, 0.09f), new Vector3(14f, 22f, -8f), true),
                (new Vector3( 0.13f, 0.96f, -0.07f), new Vector3(0.10f, 0.06f, 0.12f), new Vector3(-9f, 58f, 16f), true),
                (new Vector3( 0.02f, 0.95f,  0.15f), new Vector3(0.13f, 0.06f, 0.08f), new Vector3(18f, -15f, 9f), false),
                (new Vector3(-0.08f, 0.96f, -0.15f), new Vector3(0.09f, 0.07f, 0.10f), new Vector3(-12f, 110f, -14f), false),
                (new Vector3( 0.16f, 0.95f,  0.11f), new Vector3(0.08f, 0.05f, 0.09f), new Vector3(8f, 75f, 21f), true),
            };
            for (int i = 0; i < coals.Length; i++)
            {
                CityPolishToolkit.CreateOrientedBox(root, $"Pel2_BurnBarrel_Coal_{i}", groundPos + coals[i].pos, Quaternion.Euler(coals[i].rot), coals[i].scale, coals[i].hot ? m.Embers : m.PlinthDark);
                c++;
            }

            // Leños cruzados sobresaliendo
            (Vector3 pos, Vector3 rot, Vector3 scale)[] logs =
            {
                (new Vector3(-0.08f, 1.02f,  0.05f), new Vector3( 28f,  18f,  34f), new Vector3(0.09f, 0.44f, 0.09f)),
                (new Vector3( 0.10f, 1.04f, -0.04f), new Vector3(-24f,  85f, -32f), new Vector3(0.085f, 0.48f, 0.085f)),
                (new Vector3( 0.02f, 1.00f,  0.11f), new Vector3( 35f, -45f, -14f), new Vector3(0.08f, 0.42f, 0.08f)),
                (new Vector3(-0.04f, 1.03f, -0.10f), new Vector3(-30f, -20f,  22f), new Vector3(0.085f, 0.45f, 0.085f)),
            };
            for (int i = 0; i < logs.Length; i++)
            {
                CityPolishToolkit.CreateOrientedBox(root, $"Pel2_BurnBarrel_Log_{i}", groundPos + logs[i].pos, Quaternion.Euler(logs[i].rot), logs[i].scale, m.WoodWeathered);
                c++;
            }

            // 6 piezas low-poly angulosas de llama (capa exterior naranja/roja + núcleo amarillo/naranja)
            Mesh flameMesh = EnsureFlameShardMesh();
            (Vector3 pos, Vector3 rot, Vector3 scale, bool core)[] flames =
            {
                (new Vector3( 0.00f, 0.95f,  0.00f), new Vector3(  3f,  25f,   4f), new Vector3(0.26f, 0.72f, 0.24f), false),
                (new Vector3(-0.12f, 0.93f,  0.08f), new Vector3( 14f,  60f,  18f), new Vector3(0.21f, 0.56f, 0.19f), false),
                (new Vector3( 0.13f, 0.93f, -0.06f), new Vector3(-12f, 145f, -15f), new Vector3(0.22f, 0.60f, 0.19f), false),
                (new Vector3( 0.03f, 0.93f,  0.14f), new Vector3(-16f, 230f,  10f), new Vector3(0.19f, 0.50f, 0.18f), false),
                (new Vector3(-0.02f, 0.96f, -0.02f), new Vector3(  5f,  10f,  -6f), new Vector3(0.15f, 0.52f, 0.15f), true),
                (new Vector3( 0.05f, 0.95f,  0.04f), new Vector3( -8f,  95f,   9f), new Vector3(0.13f, 0.40f, 0.13f), true),
            };
            for (int i = 0; i < flames.Length; i++)
            {
                var fl = new GameObject($"Pel2_BurnBarrel_Flame_{i}");
                fl.transform.SetParent(root.transform, false);
                fl.transform.position = groundPos + flames[i].pos;
                fl.transform.rotation = Quaternion.Euler(flames[i].rot);
                fl.transform.localScale = flames[i].scale;
                fl.AddComponent<MeshFilter>().sharedMesh = flameMesh;
                var flRend = fl.AddComponent<MeshRenderer>();
                flRend.sharedMaterial = flames[i].core ? m.FireCore : m.FireOuter;
                flRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                flRend.receiveShadows = false;
                c++;
            }

            // ParticleSystems livianos (chispas + humo ascendente, sin sombras, con material URP válido)
            BuildFireSparkParticles(root, new Vector3(0f, 1.12f, 0f), m.ParticleSpark);
            BuildFireSmokeParticles(root, new Vector3(0f, 1.38f, 0f), m.ParticleSmoke);
            c += 2;

            // Luz cálida del fogón administrada por TimeOfDaySystem + StreetLampProfile
            // (0 activa de día, encendido cálido al atardecer y de noche con culling por distancia)
            var fireLightGo = new GameObject("Pel2_BurnBarrel_StreetLampLight");
            fireLightGo.transform.SetParent(root.transform, false);
            fireLightGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            var fireLight = fireLightGo.AddComponent<Light>();
            fireLight.type = LightType.Point;
            var fireColor = new Color(1.0f, 0.45f, 0.10f, 1f);
            fireLight.color = fireColor;
            fireLight.intensity = 0f;
            fireLight.range = 12.5f;
            fireLight.shadows = LightShadows.None;
            fireLight.enabled = false;
            var fireProfile = fireLightGo.AddComponent<StreetLampProfile>();
            fireProfile.Configure(14.0f, fireColor, 70f);
            c++;

            return c;
        }

        private static void BuildFireSparkParticles(GameObject parent, Vector3 localPos, Material sparkMat)
        {
            var go = new GameObject("Pel2_BurnBarrel_Sparks");
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.068f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.85f, 0.25f, 1f), new Color(1.0f, 0.42f, 0.08f, 1f));
            main.gravityModifier = -0.18f;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 14f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 19f;
            shape.radius = 0.16f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.9f;
            noise.scrollSpeed = 0.6f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.42f, 0.08f), 0.6f), new GradientColorKey(new Color(0.7f, 0.12f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.85f, 0.65f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (sparkMat != null) psr.sharedMaterial = sparkMat;

            ps.Simulate(2.0f, true, true);
            ps.Play();
        }

        private static void BuildFireSmokeParticles(GameObject parent, Vector3 localPos, Material smokeMat)
        {
            var go = new GameObject("Pel2_BurnBarrel_Smoke");
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.62f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(0.34f, 0.30f, 0.28f, 0.58f);
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 7.5f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.18f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            vel.y = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            vel.z = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.75f, 1f, 2.50f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.42f, 0.34f, 0.29f), 0f), new GradientColorKey(new Color(0.28f, 0.27f, 0.28f), 0.5f), new GradientColorKey(new Color(0.20f, 0.20f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.62f, 0.20f), new GradientAlphaKey(0.38f, 0.68f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            psr.receiveShadows = false;
            if (smokeMat != null) psr.sharedMaterial = smokeMat;

            ps.Simulate(3.0f, true, true);
            ps.Play();
        }

        private static int SpawnCampHomelessNpc(
            GameObject parent,
            string prefabPath,
            string instanceName,
            Vector3 targetPos,
            Vector3 lookAtPos,
            float baseY,
            float idleNormalizedPhase)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (pf == null)
            {
                Debug.LogWarning($"[BarrioPeligrosoPolishApplier] No se encontró prefab NPC: {prefabPath}");
                return 0;
            }

            var npc = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent.transform);
            npc.name = instanceName;
            PrefabUtility.UnpackPrefabInstance(npc, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Eliminar componentes de IA/combate/movimiento por nombre de tipo (sin depender de asmdef)
            var comps = npc.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < comps.Length; i++)
            {
                var comp = comps[i];
                if (comp == null || comp is Transform) continue;
                string typeName = comp.GetType().Name;
                if (Array.IndexOf(NpcStripComponentNames, typeName) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(comp);
                }
            }

            // Posicionar y mirar al barril en plano horizontal
            npc.transform.position = targetPos;
            Vector3 lookDir = lookAtPos - targetPos;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.001f)
                npc.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            // Evaluar pose Idle del Animator (evita T-pose en capturas y primer frame)
            var anim = npc.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                anim.Rebind();
                anim.Play("Idle", 0, idleNormalizedPhase);
                anim.Update(0f);
            }

            // Alineación exacta de pies al piso (y = baseY) usando bounds combinados de renderers
            var rends = npc.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float shiftY = baseY - b.min.y;
                npc.transform.position += Vector3.up * shiftY;
                Debug.Log($"[BarrioPeligrosoPolishApplier] {instanceName} grounded: rawMinY={b.min.y:F3}, shiftY={shiftY:F3}, finalPos={npc.transform.position:F2}");
            }

            // Asegurar StaticEditorFlags = 0 en toda la jerarquía del NPC
            var allTransforms = npc.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
                GameObjectUtility.SetStaticEditorFlags(allTransforms[i].gameObject, 0);

            return 1;
        }

        private static void UnmarkDynamicCampObjectsStatic(GameObject root)
        {
            if (root == null) return;
            var allTransforms = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                var go = allTransforms[i].gameObject;
                if (go.name.StartsWith("Pel2_Camp_Homeless_", StringComparison.Ordinal))
                {
                    var npcT = go.GetComponentsInChildren<Transform>(true);
                    for (int j = 0; j < npcT.Length; j++)
                        GameObjectUtility.SetStaticEditorFlags(npcT[j].gameObject, 0);
                }
                if (go.GetComponent<ParticleSystem>() != null)
                {
                    GameObjectUtility.SetStaticEditorFlags(go, 0);
                }
            }
        }

        private static int BuildCampPalletBench(GameObject parent, string tag, Vector3 groundPos, float yaw, Material woodMat, Material blockMat)
        {
            var root = new GameObject(tag);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            int c = 0;

            float[] supXs = { -0.56f, 0.56f };
            for (int i = 0; i < supXs.Length; i++)
            {
                var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blk.name = $"{tag}_Support_{i}";
                blk.transform.SetParent(root.transform, false);
                blk.transform.localPosition = new Vector3(supXs[i], 0.16f, 0f);
                blk.transform.localScale = new Vector3(0.24f, 0.32f, 0.44f);
                blk.GetComponent<Renderer>().sharedMaterial = blockMat;
                c++;
            }
            for (int s = -1; s <= 1; s++)
            {
                var plank = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plank.name = $"{tag}_Plank_{s + 1}";
                plank.transform.SetParent(root.transform, false);
                plank.transform.localPosition = new Vector3(0f, 0.345f, s * 0.145f);
                plank.transform.localScale = new Vector3(1.52f, 0.05f, 0.12f);
                plank.GetComponent<Renderer>().sharedMaterial = woodMat;
                UnityEngine.Object.DestroyImmediate(plank.GetComponent<Collider>());
                c++;
            }
            var rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = $"{tag}_Brace";
            rail.transform.SetParent(root.transform, false);
            rail.transform.localPosition = new Vector3(0f, 0.31f, 0f);
            rail.transform.localScale = new Vector3(1.40f, 0.03f, 0.42f);
            rail.GetComponent<Renderer>().sharedMaterial = woodMat;
            UnityEngine.Object.DestroyImmediate(rail.GetComponent<Collider>());
            return c + 1;
        }

        private static int BuildConcreteBlockSeat(GameObject parent, string tag, Vector3 groundPos, float yaw, Material bodyMat, Material topMat)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Bot", groundPos + Vector3.up * 0.10f, rot, new Vector3(0.46f, 0.20f, 0.34f), bodyMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(parent, $"{tag}_Top", groundPos + Vector3.up * 0.30f, rot * Quaternion.Euler(0f, 6f, 0f), new Vector3(0.44f, 0.20f, 0.32f), topMat, keepCollider: true);
            return 2;
        }

        private static int BuildCampTarpShelter(GameObject parent, SharedPalette s, PeligrosoPalette m, float baseY)
        {
            var root = new GameObject("Pel2_Camp_TarpShelter");
            root.transform.SetParent(parent.transform, false);
            int c = 0;

            // Zona SE estricta: x∈[-71.8, -66.8], z∈[-80.4, -75.6]
            const float xF = -71.30f; // Frente hacia el fuego (Oeste)
            const float xB = -67.15f; // Fondo (Este)
            const float zN = -75.95f;
            const float zS = -80.10f;
            const float hF = 2.18f;
            const float hB = 1.66f;
            float cx = (xF + xB) * 0.5f;
            float cz = (zN + zS) * 0.5f;
            float wX = xB - xF;
            float wZ = zN - zS;

            // 4 postes de hierro oxidado + base metálica
            (string name, float x, float z, float h)[] posts =
            {
                ("Post_NW", xF, zN, hF),
                ("Post_SW", xF, zS, hF),
                ("Post_NE", xB, zN, hB),
                ("Post_SE", xB, zS, hB),
            };
            for (int i = 0; i < posts.Length; i++)
            {
                var p = posts[i];
                CityPolishToolkit.CreateBox(root, $"Pel2_Camp_{p.name}", new Vector3(p.x, baseY + p.h * 0.5f, p.z), new Vector3(0.085f, p.h, 0.085f), m.IronRusted, keepCollider: true);
                CityPolishToolkit.CreateBox(root, $"Pel2_Camp_{p.name}_Base", new Vector3(p.x, baseY + 0.04f, p.z), new Vector3(0.20f, 0.08f, 0.20f), m.PlinthDark);
                c += 2;
            }

            // Travesaños superiores N/S/Frente/Fondo
            float slopeDeg = Mathf.Atan2(hF - hB, wX) * Mathf.Rad2Deg;
            float midTopY = baseY + (hF + hB) * 0.5f;
            float beamLen = Mathf.Sqrt(wX * wX + (hF - hB) * (hF - hB));
            CityPolishToolkit.CreateBox(root, "Pel2_Camp_BeamF", new Vector3(xF, baseY + hF - 0.04f, cz), new Vector3(0.07f, 0.07f, wZ + 0.16f), m.IronRusted);
            CityPolishToolkit.CreateBox(root, "Pel2_Camp_BeamB", new Vector3(xB, baseY + hB - 0.04f, cz), new Vector3(0.07f, 0.07f, wZ + 0.16f), m.IronRusted);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_BeamN", new Vector3(cx, midTopY - 0.04f, zN), Quaternion.Euler(0f, 0f, -slopeDeg), new Vector3(beamLen + 0.18f, 0.065f, 0.065f), m.IronRusted);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_BeamS", new Vector3(cx, midTopY - 0.04f, zS), Quaternion.Euler(0f, 0f, -slopeDeg), new Vector3(beamLen + 0.18f, 0.065f, 0.065f), m.IronRusted);
            c += 4;

            // Techo de lona azul/petróleo inclinada con caída trasera y faldón frontal/trasero
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_TarpRoof", new Vector3(cx, midTopY + 0.03f, cz), Quaternion.Euler(0f, 0f, -slopeDeg), new Vector3(beamLen + 0.55f, 0.05f, wZ + 0.52f), m.TarpBlue);
            CityPolishToolkit.CreateBox(root, "Pel2_Camp_TarpFlapF", new Vector3(xF - 0.24f, baseY + hF - 0.13f, cz), new Vector3(0.04f, 0.26f, wZ + 0.48f), m.TarpBlue);
            CityPolishToolkit.CreateBox(root, "Pel2_Camp_TarpBackWall", new Vector3(xB + 0.02f, baseY + 0.90f, cz + 0.12f), new Vector3(0.05f, 1.48f, wZ - 0.30f), m.TarpBlue, keepCollider: true);
            // Chapa oxidada apoyada como reparo lateral Sur
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_ShelterSheetS", new Vector3(cx + 0.42f, baseY + 0.80f, zS + 0.02f), Quaternion.Euler(4f, 0f, 0f), new Vector3(2.85f, 1.56f, 0.05f), m.SheetRust, keepCollider: true);
            c += 4;

            // Cartones desplegados en el piso del refugio
            Material cardMat = s.Cardboard != null ? s.Cardboard : m.CrateAged;
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardFloor_0", new Vector3(-69.10f, baseY + 0.015f, -78.10f), Quaternion.Euler(0f, 5f, 0f), new Vector3(2.15f, 0.03f, 1.45f), cardMat);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardFloor_1", new Vector3(-69.55f, baseY + 0.018f, -76.95f), Quaternion.Euler(0f, -8f, 0f), new Vector3(1.65f, 0.03f, 1.15f), cardMat);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardFloor_2", new Vector3(-68.25f, baseY + 0.016f, -79.25f), Quaternion.Euler(0f, 12f, 0f), new Vector3(1.30f, 0.03f, 1.10f), cardMat);
            c += 3;

            // Colchón + manta gastada gris-oliva + almohada enrollada
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_Mattress", new Vector3(-68.85f, baseY + 0.095f, -78.55f), Quaternion.Euler(0f, 3f, 0f), new Vector3(1.92f, 0.14f, 0.96f), m.PlasterTaupeGrimy, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_Blanket", new Vector3(-69.05f, baseY + 0.175f, -78.52f), Quaternion.Euler(0f, 7f, 0f), new Vector3(1.38f, 0.06f, 0.92f), m.BlanketDrab);
            var pillow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillow.name = "Pel2_Camp_BlanketRoll";
            pillow.transform.SetParent(root.transform, false);
            pillow.transform.position = new Vector3(-68.02f, baseY + 0.22f, -78.58f);
            pillow.transform.rotation = Quaternion.Euler(90f, 8f, 0f);
            pillow.transform.localScale = new Vector3(0.22f, 0.36f, 0.22f);
            pillow.GetComponent<Renderer>().sharedMaterial = m.BlanketDrab;
            UnityEngine.Object.DestroyImmediate(pillow.GetComponent<Collider>());
            c += 3;

            // Segunda manta doblada / colchoneta chica en el borde Norte del refugio
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_BlanketSmall", new Vector3(-69.40f, baseY + 0.065f, -76.95f), Quaternion.Euler(0f, -14f, 0f), new Vector3(1.18f, 0.08f, 0.68f), m.BlanketDrab);
            c++;

            // Cajas de cartón, pallet y cajón de apoyo dentro/junto al refugio
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardBox_0", new Vector3(-67.90f, baseY + 0.22f, -76.55f), Quaternion.Euler(0f, -11f, 0f), new Vector3(0.56f, 0.44f, 0.46f), cardMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardBox_1", new Vector3(-67.94f, baseY + 0.56f, -76.58f), Quaternion.Euler(0f, 16f, 0f), new Vector3(0.42f, 0.26f, 0.36f), cardMat);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_CardBox_2", new Vector3(-70.45f, baseY + 0.18f, -79.45f), Quaternion.Euler(0f, 19f, 0f), new Vector3(0.54f, 0.36f, 0.44f), cardMat, keepCollider: true);
            c += 3;
            c += BuildDetailedPallet(root, "Pel2_Camp_ShelterPallet", new Vector3(-70.80f, baseY, -78.10f), 8f, m.WoodWeathered);
            c += BuildFramedCrate(root, "Pel2_Camp_ShelterCrate", new Vector3(-70.65f, baseY + 0.12f, -78.05f), 0.48f, 0.38f, 0.48f, -9f, m.CrateAged, m.WoodWeathered);

            return c;
        }

        private static int BuildCampScrapCorner(GameObject parent, SharedPalette s, PeligrosoPalette m, float baseY)
        {
            var root = new GameObject("Pel2_Camp_ScrapCorner");
            root.transform.SetParent(parent.transform, false);
            int c = 0;

            // Zona SO estricta: x∈[-85.8, -81.2], z∈[-80.4, -74.2]
            // Pallets apilados
            c += BuildDetailedPallet(root, "Pel2_Camp_ScrapPallet_0", new Vector3(-84.45f, baseY, -78.90f), 6f, m.WoodWeathered);
            c += BuildDetailedPallet(root, "Pel2_Camp_ScrapPallet_1", new Vector3(-84.42f, baseY + 0.12f, -78.86f), -5f, m.CrateAged);
            c += BuildDetailedPallet(root, "Pel2_Camp_ScrapPallet_2", new Vector3(-84.50f, baseY + 0.24f, -78.94f), 11f, m.WoodWeathered);

            // Pila de cubiertas
            c += BuildStackedTires(root, "Pel2_Camp_ScrapTires_0", new Vector3(-82.55f, baseY, -79.25f), 3, m.PlinthDark, m.StoneWetGrey);
            c += BuildStackedTires(root, "Pel2_Camp_ScrapTires_1", new Vector3(-81.82f, baseY, -78.95f), 2, m.PlinthDark, m.StoneWetGrey);

            // 2 tambores metálicos oxidados
            c += PlaceMetalDrum(root, "Pel2_Camp_ScrapDrum_0", new Vector3(-84.85f, baseY, -75.40f), m.DrumRust, m.IronRusted);
            c += PlaceMetalDrum(root, "Pel2_Camp_ScrapDrum_1", new Vector3(-84.12f, baseY, -75.88f), m.DrumDark, m.IronRusted);

            // Cajones con flejes + cajas de cartón
            c += BuildFramedCrate(root, "Pel2_Camp_ScrapCrate_0", new Vector3(-83.05f, baseY, -76.55f), 0.72f, 0.56f, 0.64f, -14f, m.CrateAged, m.IronRusted);
            c += BuildFramedCrate(root, "Pel2_Camp_ScrapCrate_1", new Vector3(-83.02f, baseY + 0.56f, -76.52f), 0.50f, 0.40f, 0.48f, 9f, m.WoodWeathered, m.IronRusted);
            c += BuildFramedCrate(root, "Pel2_Camp_ScrapCrate_2", new Vector3(-84.20f, baseY, -77.10f), 0.64f, 0.48f, 0.58f, 12f, m.CrateAged, m.WoodWeathered);
            Material cardMat = s.Cardboard != null ? s.Cardboard : m.CrateAged;
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_ScrapCard_0", new Vector3(-82.10f, baseY + 0.16f, -75.15f), Quaternion.Euler(0f, 18f, 0f), new Vector3(0.58f, 0.32f, 0.44f), cardMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_ScrapCard_1", new Vector3(-82.22f, baseY + 0.02f, -75.78f), Quaternion.Euler(0f, -24f, 0f), new Vector3(0.95f, 0.04f, 0.72f), cardMat);
            c += 2;

            // Chapas oxidadas apoyadas contra los cajones (ancladas en baseY)
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_ScrapSheet_0", new Vector3(-83.48f, baseY + 0.60f, -77.02f), Quaternion.Euler(-16f, 18f, 4f), new Vector3(1.18f, 1.24f, 0.045f), m.SheetRust, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(root, "Pel2_Camp_ScrapSheet_1", new Vector3(-85.10f, baseY + 0.55f, -77.65f), Quaternion.Euler(-12f, 78f, -5f), new Vector3(1.32f, 1.14f, 0.045f), m.SheetDark, keepCollider: true);
            c += 2;

            return c;
        }

        private static int PlaceLowPolyBottle(GameObject parent, string name, Vector3 groundPos, Material glassMat, Material capMat)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = name + "_Body";
            body.transform.SetParent(parent.transform, false);
            body.transform.position = groundPos + Vector3.up * 0.10f;
            body.transform.localScale = new Vector3(0.075f, 0.10f, 0.075f);
            body.GetComponent<Renderer>().sharedMaterial = glassMat;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());

            var neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = name + "_Neck";
            neck.transform.SetParent(parent.transform, false);
            neck.transform.position = groundPos + Vector3.up * 0.225f;
            neck.transform.localScale = new Vector3(0.032f, 0.045f, 0.032f);
            neck.GetComponent<Renderer>().sharedMaterial = capMat;
            UnityEngine.Object.DestroyImmediate(neck.GetComponent<Collider>());
            return 2;
        }

        private static int PlaceLowPolyCan(GameObject parent, string name, Vector3 groundPos, Material mat)
        {
            var can = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            can.name = name;
            can.transform.SetParent(parent.transform, false);
            can.transform.position = groundPos + Vector3.up * 0.06f;
            can.transform.localScale = new Vector3(0.065f, 0.06f, 0.065f);
            can.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(can.GetComponent<Collider>());
            return 1;
        }

        private static void PlaceCampStain(GameObject parent, string name, Vector3 pos, Vector3 scale, float yaw, Material mat, float yOffset)
        {
            if (mat == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent.transform, false);
            q.transform.position = new Vector3(pos.x, pos.y + yOffset, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = scale;
            q.GetComponent<Renderer>().sharedMaterial = mat;
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        private static Mesh EnsureFlameShardMesh()
        {
            CityPolishToolkit.EnsureFolder(PeligrosoMeshDir);
            string meshPath = $"{PeligrosoMeshDir}/Mesh_Pel_FlameShard.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) return existing;

            // Low-poly 5-sided tapered flame shard (wide faceted base at y=0, slight belly at y=0.28, sharp leaning tip at y=1)
            const int sides = 5;
            Vector3[] baseRing = new Vector3[sides];
            Vector3[] midRing = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                float mA = a + 0.28f;
                baseRing[i] = new Vector3(Mathf.Cos(a) * 0.42f, 0f, Mathf.Sin(a) * 0.42f);
                float rMid = (i % 2 == 0) ? 0.54f : 0.44f;
                midRing[i] = new Vector3(Mathf.Cos(mA) * rMid, 0.28f + (i % 2 == 0 ? 0.04f : -0.02f), Mathf.Sin(mA) * rMid);
            }
            Vector3 bottom = new Vector3(0f, -0.02f, 0f);
            Vector3 tip = new Vector3(0.08f, 1.0f, 0.05f);

            var verts = new List<Vector3>();
            var tris = new List<int>();
            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }

            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                // Bottom cap (outward normal = -Y)
                AddTri(bottom, baseRing[i], baseRing[n]);
                // Lower band (base -> mid, outward normals)
                AddTri(baseRing[i], midRing[i], baseRing[n]);
                AddTri(midRing[i], midRing[n], baseRing[n]);
                // Upper cone (mid -> sharp tip, outward normals)
                AddTri(midRing[i], tip, midRing[n]);
            }

            var mesh = new Mesh { name = "Mesh_Pel_FlameShard" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, meshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static Material EnsureEmissiveEnabled(Material mat, Color hdrEmission)
        {
            if (mat == null) return null;
            // En Unity 6 URP, Lit puede podar _EMISSION en m_ValidKeywords al guardar en batchmode;
            // Unlit con _BaseColor HDR garantiza llamas/brasas incandescentes de día y de noche (0 PointLights).
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                mat.shader = unlit;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrEmission);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", hdrEmission);
            }
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", hdrEmission);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D EnsureSoftParticleTexture()
        {
            CityPolishToolkit.EnsureFolder(ParticleTexDir);
            string texPath = $"{ParticleTexDir}/Tex_Pel_SoftParticle.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (existing != null) return existing;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) / center;
                    float dy = (y - center) / center;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float a = Mathf.Pow(1f - d, 1.85f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static Material GetOrCreateUrpParticleMat(string name, Texture2D softTex, Color baseColor, bool additive)
        {
            CityPolishToolkit.EnsureFolder(DistrictMatDir);
            string path = $"{DistrictMatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Sprites/Default");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (softTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", softTex);
            if (softTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", softTex);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f); // 2=Additive, 0=Alpha
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f); // Multiply

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // PALETA DE MATERIALES PROPIOS DEL BARRIO PELIGROSO
        // =====================================================================
        private struct SharedPalette
        {
            public Texture2D TexPlaster;
            public Texture2D TexGranite;
            public Texture2D TexShutter;
            public Material TreeBark;
            public Material PlanterSoil;
            public Material OilStain;
            public Material Cardboard;
        }

        private struct PeligrosoPalette
        {
            public Material PlasterCharcoal, PlasterSoot, PlasterOchreAged, PlasterMoss, PlasterConcreteStained;
            public Material PlasterPetrolBlue, PlasterTerracottaMuted, PlasterBurgundyWorn, PlasterTaupeGrimy;
            public Material BrickDarkWorn, BrickSootRed, StoneWetGrey, PlinthDark;
            public Material SheetRust, SheetDark, IronRusted, ShutterDirty, Galvanized, HandleSteel;
            public Material AwningBurgundy, AwningSlate, WoodWeathered, DrumRust, DrumDark, CrateAged;
            public Material GlassGrimyDark, GlassDimAmber;
            public Material NeonMagentaDim, NeonAmberDim, NeonCyanDim, BulbSodium;
            public Material SignBackingDark, SignBackingRust, SignBackingBurgundy, SignBackingPetrol, SignTrimRust, SignTrimSteel;
            public Material LeafOliveDark, LeafMuted, LeafShadow, LeafDusty;
            public Material FireCore, FireOuter, Embers, TarpBlue, BlanketDrab;
            public Material ParticleSpark, ParticleSmoke;
        }

        private static SharedPalette LoadSharedMaterials()
        {
            return new SharedPalette
            {
                TexPlaster = CityPolishToolkit.LoadSharedTexture("Tex_C1_PlasterStucco.png"),
                TexGranite = CityPolishToolkit.LoadSharedTexture("Tex_C1_PlinthGranite.png"),
                TexShutter = CityPolishToolkit.LoadSharedTexture("Tex_C1_ShutterMetal.png"),
                TreeBark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_TreeBark.mat"),
                PlanterSoil = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlanterSoil.mat"),
                OilStain = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_OilStain.mat"),
                Cardboard = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_CardboardBox.mat"),
            };
        }

        private static PeligrosoPalette CreateDistrictMaterials(SharedPalette s)
        {
            var stuccoTile = new Vector2(2f, 2f);
            var graniteTile = new Vector2(3f, 2f);
            var brickTile = new Vector2(3f, 2.5f);
            var shutterTile = new Vector2(1.5f, 1.5f);
            var stoneTex = s.TexGranite != null ? s.TexGranite : s.TexPlaster;
            var shutterTex = s.TexShutter != null ? s.TexShutter : s.TexPlaster;

            return new PeligrosoPalette
            {
                // Revoques descascarados y oscuros porteños (0 clones entre vecinos)
                PlasterCharcoal = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterCharcoal", s.TexPlaster, stuccoTile, new Color(0.21f, 0.21f, 0.23f), 0.12f),
                PlasterSoot = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterSoot", s.TexPlaster, stuccoTile, new Color(0.29f, 0.28f, 0.27f), 0.10f),
                PlasterOchreAged = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterOchreAged", s.TexPlaster, stuccoTile, new Color(0.56f, 0.45f, 0.28f), 0.11f),
                PlasterMoss = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterMoss", s.TexPlaster, stuccoTile, new Color(0.32f, 0.36f, 0.29f), 0.10f),
                PlasterConcreteStained = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterConcreteStained", stoneTex, graniteTile, new Color(0.45f, 0.44f, 0.42f), 0.12f),
                PlasterPetrolBlue = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterPetrolBlue", s.TexPlaster, stuccoTile, new Color(0.22f, 0.32f, 0.38f), 0.11f),
                PlasterTerracottaMuted = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterTerracottaMuted", s.TexPlaster, stuccoTile, new Color(0.52f, 0.30f, 0.24f), 0.10f),
                PlasterBurgundyWorn = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterBurgundyWorn", s.TexPlaster, stuccoTile, new Color(0.38f, 0.19f, 0.20f), 0.10f),
                PlasterTaupeGrimy = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlasterTaupeGrimy", s.TexPlaster, stuccoTile, new Color(0.40f, 0.36f, 0.31f), 0.10f),

                // Ladrillos y piedra húmeda
                BrickDarkWorn = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_BrickDarkWorn", stoneTex, brickTile, new Color(0.39f, 0.22f, 0.18f), 0.10f),
                BrickSootRed = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_BrickSootRed", stoneTex, brickTile, new Color(0.47f, 0.20f, 0.17f), 0.12f),
                StoneWetGrey = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_StoneWetGrey", stoneTex, graniteTile, new Color(0.35f, 0.35f, 0.36f), 0.22f),
                PlinthDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_PlinthDark", stoneTex, graniteTile, new Color(0.20f, 0.20f, 0.21f), 0.22f),

                // Chapas, hierros y persianas bajas sucias
                SheetRust = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_SheetRust", shutterTex, shutterTile, new Color(0.38f, 0.23f, 0.17f), 0.22f),
                SheetDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_SheetDark", shutterTex, shutterTile, new Color(0.18f, 0.19f, 0.21f), 0.28f),
                IronRusted = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_IronRusted", new Color(0.24f, 0.16f, 0.13f), 0.34f),
                ShutterDirty = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_ShutterDirty", shutterTex, shutterTile, new Color(0.32f, 0.33f, 0.34f), 0.26f),
                Galvanized = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_Galvanized", new Color(0.40f, 0.42f, 0.43f), 0.38f),
                HandleSteel = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_HandleSteel", new Color(0.56f, 0.54f, 0.50f), 0.48f),

                // Toldos, madera y props
                AwningBurgundy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_AwningBurgundy", new Color(0.42f, 0.14f, 0.16f), 0.14f),
                AwningSlate = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_AwningSlate", new Color(0.20f, 0.24f, 0.28f), 0.18f),
                WoodWeathered = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_WoodWeathered", s.TexPlaster, stuccoTile, new Color(0.38f, 0.28f, 0.19f), 0.14f),
                DrumRust = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_DrumRust", shutterTex, Vector2.one, new Color(0.44f, 0.22f, 0.15f), 0.26f),
                DrumDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_DrumDark", new Color(0.17f, 0.21f, 0.24f), 0.32f),
                CrateAged = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_CrateAged", new Color(0.50f, 0.39f, 0.24f), 0.18f),

                // Vidrios
                GlassGrimyDark = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Pel_GlassGrimyDark", s.TexPlaster, new Color(0.14f, 0.16f, 0.18f), Color.black, 0.72f),
                GlassDimAmber = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Pel_GlassDimAmber", s.TexPlaster, new Color(0.72f, 0.58f, 0.36f), new Color(0.34f, 0.21f, 0.08f), 0.74f),

                // Emisivos nocturnos crudos (sodio ámbar + acentos neón apagados)
                NeonMagentaDim = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_NeonMagentaDim", new Color(0.68f, 0.16f, 0.42f), new Color(1.05f, 0.20f, 0.58f, 1f)),
                NeonAmberDim = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_NeonAmberDim", new Color(0.84f, 0.48f, 0.16f), new Color(1.15f, 0.58f, 0.18f, 1f)),
                NeonCyanDim = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_NeonCyanDim", new Color(0.16f, 0.54f, 0.62f), new Color(0.22f, 0.85f, 0.96f, 1f)),
                BulbSodium = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_BulbSodium", new Color(1.0f, 0.72f, 0.38f), PeligrosoSodiumColor * 2.8f),

                // Cartelería envejecida
                SignBackingDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_SignBackingDark", shutterTex, shutterTile, new Color(0.13f, 0.13f, 0.15f), 0.24f),
                SignBackingRust = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_SignBackingRust", shutterTex, shutterTile, new Color(0.30f, 0.17f, 0.14f), 0.22f),
                SignBackingBurgundy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_SignBackingBurgundy", new Color(0.24f, 0.09f, 0.12f), 0.26f),
                SignBackingPetrol = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_SignBackingPetrol", new Color(0.11f, 0.22f, 0.27f), 0.24f),
                SignTrimRust = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_SignTrimRust", new Color(0.28f, 0.18f, 0.13f), 0.36f),
                SignTrimSteel = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_SignTrimSteel", new Color(0.42f, 0.44f, 0.46f), 0.44f),

                // Follaje urbano apagado/oliva oscuro
                LeafOliveDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_LeafOliveDark", new Color(0.18f, 0.28f, 0.15f), 0.10f),
                LeafMuted = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_LeafMuted", new Color(0.24f, 0.33f, 0.17f), 0.10f),
                LeafShadow = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_LeafShadow", new Color(0.11f, 0.19f, 0.11f), 0.09f),
                LeafDusty = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Pel_LeafDusty", new Color(0.28f, 0.32f, 0.20f), 0.09f),

                // Ranchada y barril de fuego (emisivos HDR sin PointLights extra)
                FireCore = EnsureEmissiveEnabled(CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_FireCore", new Color(1.0f, 0.85f, 0.25f), new Color(2.6f, 1.5f, 0.25f, 1f)), new Color(2.6f, 1.5f, 0.25f, 1f)),
                FireOuter = EnsureEmissiveEnabled(CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_FireOuter", new Color(0.95f, 0.38f, 0.08f), new Color(2.2f, 0.65f, 0.10f, 1f)), new Color(2.2f, 0.65f, 0.10f, 1f)),
                Embers = EnsureEmissiveEnabled(CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Pel_Embers", new Color(0.20f, 0.09f, 0.06f), new Color(0.75f, 0.14f, 0.04f, 1f)), new Color(0.75f, 0.14f, 0.04f, 1f)),
                TarpBlue = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_TarpBlue", s.TexPlaster, stuccoTile, new Color(0.16f, 0.31f, 0.42f), 0.18f),
                BlanketDrab = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Pel_BlanketDrab", s.TexPlaster, stuccoTile, new Color(0.36f, 0.37f, 0.30f), 0.08f),
                ParticleSpark = GetOrCreateUrpParticleMat("Mat_Pel_FireSparkParticle", EnsureSoftParticleTexture(), Color.white, true),
                ParticleSmoke = GetOrCreateUrpParticleMat("Mat_Pel_FireSmokeParticle", EnsureSoftParticleTexture(), Color.white, false),
            };
        }
    }
}
#endif
