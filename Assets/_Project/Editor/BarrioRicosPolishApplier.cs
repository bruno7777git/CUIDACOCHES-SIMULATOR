#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Aplicador idempotente del pulido visual y técnico del Barrio de los Ricos
    /// (zone_ricos_01 y zone_ricos_02 + diferenciación de torres de fondo) en Neighborhood_01.unity.
    /// Construye toda la geometría bajo BarrioRicos_Polish_Root sin tocar cuadra_1, cuadra_2,
    /// cuadra_3 ni prefabs globales de edificios.
    /// </summary>
    public static class BarrioRicosPolishApplier
    {
        public const string RootName = "BarrioRicos_Polish_Root";
        private const string DistrictMatDir = CityPolishToolkit.DistrictMatRoot + "/Ricos";
        private static readonly Color RicosLedColor = new Color(1.0f, 0.94f, 0.84f, 1f);
        private const float RicosLampMaxIntensity = 15.0f;
        private const float RicosLampCullDistance = 88f;
        private const float RicosLampRange = 19.0f;
        private const float GardenLawnTopY = 0.190f;

        [MenuItem("Cuidacoches/Aplicar Pulido Barrio Ricos", priority = 11)]
        public static void ApplyFromMenu()
        {
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            Debug.Log($"[BarrioRicosPolishApplier] {summary}");
        }

        public static string ApplyToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";

            CityPolishToolkit.EnsureFolder(DistrictMatDir);

            // Reemplazar contenedor raíz (100% idempotente, sin tocar otros barrios)
            var existing = GameObject.Find(RootName);
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            var root = new GameObject(RootName);

            var r1Root = new GameObject("ZoneRicos01_Root");
            r1Root.transform.SetParent(root.transform, false);

            var r2Root = new GameObject("ZoneRicos02_Root");
            r2Root.transform.SetParent(root.transform, false);

            var backdropRoot = new GameObject("RicosBackdrop_Root");
            backdropRoot.transform.SetParent(root.transform, false);

            var shared = LoadSharedMaterials();
            var m = CreateDistrictMaterials(shared);

            string s1 = ApplyZoneRicos01(r1Root, shared, m);
            string s2 = ApplyZoneRicos02(r2Root, shared, m);
            string sb = ApplyBackdrop(backdropRoot, shared, m);

            int staticMarked = CityPolishToolkit.MarkBranchStatic(root);
            staticMarked += MarkExistingRicosEnvironmentStatic();

            AssetDatabase.SaveAssets();
            return $"{s1} || {s2} || {sb} || staticMarked={staticMarked}";
        }

        public static void BatchApplyAndCaptureAfter()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();

            string r1 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZoneRicos01Spec(), "01_after");
            string r2 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZoneRicos02Spec(), "01_after");
            CityPolishInspector.CaptureRicosLandmarksPerspectives("01_after");

            string batchReport =
                $"  cuadra_1: {MeasureStaticBatching(-49.5f, -19.0f, 5.0f, 46.0f)}\n" +
                $"  cuadra_2: {MeasureStaticBatching(-82.0f, -51.0f, 5.0f, 46.0f)}\n" +
                $"  cuadra_3: {MeasureStaticBatching(-49.5f, -19.0f, 53.0f, 94.0f)}\n" +
                $"  zone_ricos_01: {MeasureStaticBatching(18.0f, 57.0f, 5.0f, 46.0f)}\n" +
                $"  zone_ricos_02: {MeasureStaticBatching(40.0f, 88.0f, 53.0f, 94.0f)}";

            Debug.Log($"[BatchApplyAndCaptureAfter] {summary} || {r1} || {r2}\n=== STATIC BATCHING POST-PULIDO ===\n{batchReport}");
        }

        private static string MeasureStaticBatching(float xMin, float xMax, float zMin, float zMax)
        {
            var rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int total = 0, isStatic = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                var c = rends[i].bounds.center;
                if (c.x < xMin || c.x > xMax || c.z < zMin || c.z > zMax) continue;
                total++;
                if (rends[i].gameObject.isStatic) isStatic++;
            }
            float pct = total > 0 ? (isStatic * 100f / total) : 100f;
            return $"{isStatic}/{total} ({pct:F1}%)";
        }

        // =====================================================================
        // ZONE_RICOS_01 (Road_Ricos_NS_West x=34.0, z=6..45)
        // =====================================================================
        private static string ApplyZoneRicos01(GameObject r1Root, SharedPalette s, RicosPalette m)
        {
            var facadesRoot = new GameObject("Ricos01_Facades_Root");
            facadesRoot.transform.SetParent(r1Root.transform, false);
            var estateRoot = new GameObject("Ricos01_EstatePerimeter_Root");
            estateRoot.transform.SetParent(r1Root.transform, false);
            var intRoot = new GameObject("Ricos01_Integration_Root");
            intRoot.transform.SetParent(r1Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Ricos01");
            lampsRoot.transform.SetParent(r1Root.transform, false);

            int mats = 0, arch = 0, trees = 0, lamps = 0;
            const float baseY = CityPolishToolkit.SidewalkTopY;

            // 1. Bld_R_SW_CafeCheto (rot=270 -> front faces East +X)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SW_CafeCheto", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.MarbleIvory },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_RoofTar", m.RoofCharcoalTile },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_ConcreteDark", m.AwningBritishGreen },
                { "Mat_Bld_AwningWhite", m.AwningChampagne },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            arch += BuildCafeChetoRelief(
                facadesRoot, "Bld_R_SW_CafeCheto", "R1_Bistro", "BISTRO BELGRANO",
                m.PlinthCharcoal, m.CorniceLimestone, m.WalnutWood, m.SatinBrass,
                m.SignForest, m.SignBronzeTrim, new Color(0.97f, 0.94f, 0.84f),
                addRearAndEastSide: false);

            // Sendero de piedra clara desde Bistro hacia el cordón + 2 mesitas sobrias + 2 macetones
            CityPolishToolkit.CreateBox(intRoot, "R1_Bistro_Walkway", new Vector3(27.20f, baseY + 0.008f, 26.00f), new Vector3(4.55f, 0.016f, 8.60f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(intRoot, "R1_Bistro_WalkwayBorder", new Vector3(27.20f, baseY + 0.004f, 26.00f), new Vector3(4.75f, 0.008f, 8.80f), m.PlinthMarbleGray);
            arch += 2;
            PlaceBistroTableSet(intRoot, "R1_Bistro_Table0", new Vector3(26.62f, baseY, 24.30f), m.MarbleIvory, m.WroughtIron, m.WalnutWood, m.SatinBrass);
            PlaceBistroTableSet(intRoot, "R1_Bistro_Table1", new Vector3(26.62f, baseY, 26.35f), m.MarbleIvory, m.WroughtIron, m.WalnutWood, m.SatinBrass);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "R1_Bistro_Planter0", new Vector3(26.80f, baseY, 22.35f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafEmerald, 2, 1.05f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "R1_Bistro_Planter1", new Vector3(26.80f, baseY, 29.65f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafRichSun, 1, 1.05f);

            // 2. Bld_R_SW_Garita (rot=270 -> front faces East +X)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SW_Garita", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.LimestonePearl },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_PoliceBlue", m.AwningMidnightNavy },
                { "Mat_Bld_NeonCyan", m.SatinBrass },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            arch += BuildGaritaRelief(
                facadesRoot, "Bld_R_SW_Garita", "R1_Garita", "SEGURIDAD PRIVADA",
                m.PlinthCharcoal, m.CorniceLimestone, m.SignNavyGold, m.SatinBrass,
                new Color(0.96f, 0.94f, 0.86f), m.WroughtIron);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_Garita_Bollard0", new Vector3(26.30f, baseY, 36.85f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_Garita_Bollard1", new Vector3(26.30f, baseY, 39.15f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.CreateBox(intRoot, "R1_Garita_Pad", new Vector3(24.95f, baseY + 0.008f, 38.00f), new Vector3(4.90f, 0.016f, 4.10f), m.WalkwayStone);
            arch += 1;

            // 3. Mansiones R_SC (0 clones entre MansionN y MansionS)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SC_MansionN", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.TravertineWarm },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_GoldTrim", m.WroughtIron },
                { "Mat_Bld_RoofTile", m.RoofSlateBlue },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_WoodWarm", m.OakWarm },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_MetalDark", m.WroughtIron },
            });
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SC_MansionS", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.SandstoneChampagne },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_ConcreteDark", m.RoofBronzeDark },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_WoodWarm", m.WalnutWood },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_MetalDark", m.WroughtIron },
            });
            arch += BuildMansionRelief(facadesRoot, "Bld_R_SC_MansionN", "R1_MansionN", true, m);
            arch += BuildMansionRelief(facadesRoot, "Bld_R_SC_MansionS", "R1_MansionS", false, m);

            // Perímetro señorial cerrado 4 lados en R_SC: x in [42.50..58.00], z in [8.80..42.20]
            arch += BuildRscEstatePerimeter(estateRoot, s, m);

            // 4. Vegetación prolija (Ricos_Tree_4/5 reubicados fuera del porche, dentro del jardín/patio interior!)
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_4", "R1_FacetedTree_CourtyardN", 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.08f, positionOverride: new Vector3(45.80f, 0.20f, 28.60f))) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_5", "R1_FacetedTree_CourtyardS", 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.08f, positionOverride: new Vector3(54.80f, 0.20f, 22.80f))) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_AvN_4", "R1_FacetedTree_AvN4", 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 0.96f, positionOverride: new Vector3(59.25f, 0.20f, 8.15f))) trees++;

            // 2 árboles facetados en canteros de piedra en vereda Oeste de zone_ricos_01
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "R1_SidewalkTree_SW", new Vector3(28.35f, 0.20f, 14.20f), 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                createPlanter: true, matRim: m.LimestonePearl, matSoil: s.PlanterSoil, scale: 1.04f);
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "R1_SidewalkTree_NW", new Vector3(28.35f, 0.20f, 33.40f), 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                createPlanter: true, matRim: m.LimestonePearl, matSoil: s.PlanterSoil, scale: 1.02f);
            trees += 2;

            // 5. Luminarias (máx 4 PointLight LED blanco cálido sin sombras; despejando el portón y Broker en z=25.5)
            float[] eastLampZs = { 13.0f, 20.8f, 38.0f };
            for (int i = 0; i < eastLampZs.Length; i++)
            {
                if (CityPolishToolkit.SpawnBalanceLamp(
                    lampsRoot, $"Lamp_Ricos01_East_{i}", new Vector3(39.65f, baseY, eastLampZs[i]), 90f, 34.0f,
                    $"Ricos01_LampBulb_{i}", $"Ricos01_StreetLampLight_{i}",
                    m.LedBulb, RicosLampMaxIntensity, RicosLedColor, RicosLampCullDistance, RicosLampRange) != null)
                    lamps++;
            }
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Ricos01_West_0", new Vector3(28.35f, baseY, 21.5f), 270f, 34.0f,
                "Ricos01_LampBulb_3", "Ricos01_StreetLampLight_3",
                m.LedBulb, RicosLampMaxIntensity, RicosLedColor, RicosLampCullDistance, RicosLampRange) != null)
                lamps++;

            // 6. Calzada y vereda limpia (sin volantes ni basura)
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "R1_AsphaltPatch_0", new Vector3(31.85f, 0f, 17.5f), new Vector3(1.30f, 1.85f, 1f), 14f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "R1_AsphaltPatch_1", new Vector3(31.70f, 0f, 34.8f), new Vector3(1.25f, 1.70f, 1f), -18f);

            CityPolishToolkit.PlaceSewerGrate(intRoot, "R1_SewerGrate_0", new Vector3(38.16f, 0f, 11.5f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "R1_SewerGrate_1", new Vector3(38.16f, 0f, 26.8f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "R1_SewerGrate_2", new Vector3(38.16f, 0f, 40.5f));

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_ricos_01", m.WroughtIron);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_ricos_01_0", m.WroughtIron);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Ricos_NS_West", m.WroughtIron);

            // Bolardos señoriales en esquinas de vereda
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_CornerBollard_SE", new Vector3(39.35f, baseY, 7.15f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_CornerBollard_NE", new Vector3(39.35f, baseY, 43.40f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_CornerBollard_SW", new Vector3(28.65f, baseY, 7.15f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R1_CornerBollard_NW", new Vector3(28.65f, baseY, 43.40f), m.WroughtIron, m.SatinBrass);

            // 7. Reubicar Sign_Ricos flotante sobre un tótem de piedra y bronce (lejos de BusStop_Ricos x=46.22..49.78)
            var signRicos = GameObject.Find("Sign_Ricos");
            if (signRicos != null)
            {
                const float totemX = 43.20f;
                const float totemZ = 8.05f;
                const float signY = 2.02f;
                signRicos.transform.position = new Vector3(totemX, signY, totemZ);
                signRicos.transform.rotation = Quaternion.Euler(0f, 0f, 0f); // mira hacia -Z (Sur)
                EditorUtility.SetDirty(signRicos);

                CityPolishToolkit.CreateBox(intRoot, "SignRicos_TotemPlinth", new Vector3(totemX, baseY + 0.14f, totemZ + 0.08f), new Vector3(3.96f, 0.30f, 0.44f), m.PlinthCharcoal);
                CityPolishToolkit.CreateBox(intRoot, "SignRicos_TotemColL", new Vector3(totemX - 1.62f, baseY + 0.90f, totemZ + 0.08f), new Vector3(0.24f, 1.54f, 0.24f), m.LimestonePearl);
                CityPolishToolkit.CreateBox(intRoot, "SignRicos_TotemColR", new Vector3(totemX + 1.62f, baseY + 0.90f, totemZ + 0.08f), new Vector3(0.24f, 1.54f, 0.24f), m.LimestonePearl);
                CityPolishToolkit.CreateBox(intRoot, "SignRicos_TotemPanel", new Vector3(totemX, baseY + 0.92f, totemZ + 0.08f), new Vector3(3.04f, 1.30f, 0.16f), m.PlinthMarbleGray);
                CityPolishToolkit.CreateBox(intRoot, "SignRicos_TotemCap", new Vector3(totemX, signY + 0.40f, totemZ + 0.08f), new Vector3(4.02f, 0.10f, 0.38f), m.SatinBrass);
                arch += 5;

                CityPolishToolkit.UpgradeExistingWorldSign(intRoot, "Sign_Ricos", m.SignMarbleDark, m.SatinBrass, 3.84f, 0.62f, 0.039f);
            }

            return $"ZoneRicos01 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        private static int BuildRscEstatePerimeter(GameObject parent, SharedPalette s, RicosPalette m)
        {
            const float westX = 42.50f;
            const float eastX = 58.00f;
            const float southZ = 8.80f;
            const float northZ = 42.20f;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            const float wallH = 0.92f;
            const float fenceTopY = baseY + 2.18f;
            const float pillarH = 2.40f;
            int c = 0;

            // Patio y sendero de piedra interior entre ambas mansiones (por encima del césped Sidewalk_R_SC_Garden maxY=0.190)
            CityPolishToolkit.CreateBox(parent, "R1_Estate_CourtyardPatio", new Vector3(50.25f, GardenLawnTopY - 0.004f, 25.50f), new Vector3(15.20f, 0.040f, 6.20f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_CourtyardCenter", new Vector3(50.25f, GardenLawnTopY + 0.002f, 25.50f), new Vector3(5.60f, 0.040f, 5.20f), m.MarbleIvory);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_WalkN", new Vector3(50.25f, GardenLawnTopY - 0.004f, 30.20f), new Vector3(3.40f, 0.040f, 4.20f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_WalkS", new Vector3(50.25f, GardenLawnTopY - 0.004f, 20.80f), new Vector3(3.40f, 0.040f, 4.20f), m.WalkwayStone);
            c += 4;

            // Fuente/centro ornamental bajo en el patio central
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "R1_Estate_CenterPlanter", new Vector3(50.25f, GardenLawnTopY + 0.022f, 25.50f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafDeepCypress, 0, 1.45f);

            // Setos prolijos interiores bordeando las esquinas del patio
            CityPolishToolkit.CreateBox(parent, "R1_Estate_HedgeNW", new Vector3(45.90f, baseY + 0.42f, 30.40f), new Vector3(3.80f, 0.84f, 0.72f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_HedgeSW", new Vector3(45.90f, baseY + 0.42f, 20.60f), new Vector3(3.80f, 0.84f, 0.72f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_HedgeNE", new Vector3(54.60f, baseY + 0.42f, 30.40f), new Vector3(3.80f, 0.84f, 0.72f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R1_Estate_HedgeSE", new Vector3(54.60f, baseY + 0.42f, 20.60f), new Vector3(3.80f, 0.84f, 0.72f), m.HedgeTrimmed);
            c += 4;

            // LADO OESTE (hacia zone_ricos_01) con portón señorial cerrado en z=23.30..27.70
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RSC_WestS", westX, southZ, 23.30f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RSC_WestN", westX, 27.70f, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] westPillars = { southZ, 13.8f, 18.6f, 23.30f, 27.70f, 32.5f, 37.3f, northZ };
            for (int i = 0; i < westPillars.Length; i++)
            {
                bool isGate = (i == 3 || i == 4);
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RSC_W{i}", westX, westPillars[i], baseY, isGate ? 2.95f : pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            }
            c += BuildWroughtIronGateAlongZ(parent, "RSC_MainGate", westX, 23.52f, 27.48f, baseY, 2.38f, m.WroughtIron, m.SatinBrass);
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_ResidenciaBelgrano", "RESIDENCIA BELGRANO",
                new Vector3(westX - 0.14f, baseY + 2.86f, 25.50f), 270f, 3.85f, 0.48f,
                m.SignMarbleDark, m.SatinBrass, new Color(0.97f, 0.93f, 0.80f), charSize: 0.036f);

            // Macetones flanqueando el portón (lado interior y frente lateral sin invadir vereda ni Broker)
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "R1_Gate_PlanterS", new Vector3(westX + 0.65f, baseY, 22.85f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafEmerald, 1, 0.95f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "R1_Gate_PlanterN", new Vector3(westX + 0.65f, baseY, 28.15f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafEmerald, 2, 0.95f);

            // LADO ESTE (x = 58.00)
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RSC_East", eastX, southZ, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] eastPillars = { southZ, 15.5f, 22.2f, 28.8f, 35.5f, northZ };
            for (int i = 0; i < eastPillars.Length; i++)
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RSC_E{i}", eastX, eastPillars[i], baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);

            // LADO SUR (z = 8.80) y LADO NORTE (z = 42.20)
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "RSC_South", southZ, westX, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "RSC_North", northZ, westX, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] xsPillars = { 46.38f, 50.25f, 54.12f };
            for (int i = 0; i < xsPillars.Length; i++)
            {
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RSC_S{i}", xsPillars[i], southZ, baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RSC_N{i}", xsPillars[i], northZ, baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            }

            return c;
        }

        // =====================================================================
        // ZONE_RICOS_02 (Road_Ricos_NS_East x=66.5, z=54..93)
        // =====================================================================
        private static string ApplyZoneRicos02(GameObject r2Root, SharedPalette s, RicosPalette m)
        {
            var facadesRoot = new GameObject("Ricos02_Facades_Root");
            facadesRoot.transform.SetParent(r2Root.transform, false);
            var estateRoot = new GameObject("Ricos02_EstatePerimeter_Root");
            estateRoot.transform.SetParent(r2Root.transform, false);
            var vipRoot = new GameObject("Ricos02_VipBayLandmark_Root");
            vipRoot.transform.SetParent(r2Root.transform, false);
            var intRoot = new GameObject("Ricos02_Integration_Root");
            intRoot.transform.SetParent(r2Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Ricos02");
            lampsRoot.transform.SetParent(r2Root.transform, false);

            int mats = 0, arch = 0, trees = 0, lamps = 0;
            const float baseY = CityPolishToolkit.SidewalkTopY;

            // 1. Mansiones R_NE (0 clones entre MansionN y MansionS, ambas miran Oeste -X hacia zone_ricos_02)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NE_MansionN", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.MarbleIvory },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_ConcreteDark", m.RoofSlateBlue },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_WoodWarm", m.OakWarm },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_MetalDark", m.WroughtIron },
            });
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NE_MansionS", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.TravertineWarm },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_RoofTile", m.RoofBronzeDark },
                { "Mat_Bld_GoldTrim", m.WroughtIron },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_WoodWarm", m.WalnutWood },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_MetalDark", m.WroughtIron },
            });
            arch += BuildMansionRelief(facadesRoot, "Bld_R_NE_MansionN", "R2_MansionN", false, m);
            arch += BuildMansionRelief(facadesRoot, "Bld_R_NE_MansionS", "R2_MansionS", true, m);

            // Perímetro señorial cerrado 4 lados en R_NE: x in [74.10..86.80], z in [56.80..89.20]
            arch += BuildRneEstatePerimeter(estateRoot, s, m);

            // 2. Bld_R_NC_CafeCheto (rot=180 -> front faces North +Z toward VIP Bay)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NC_CafeCheto", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.LimestonePearl },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_RoofTar", m.RoofBronzeDark },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_ConcreteDark", m.AwningMidnightNavy },
                { "Mat_Bld_AwningWhite", m.AwningChampagne },
                { "Mat_Bld_HedgeGreen", m.HedgeTrimmed },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            arch += BuildCafeChetoRelief(
                facadesRoot, "Bld_R_NC_CafeCheto", "R2_Lounge", "LOUNGE DARSENA",
                m.PlinthCharcoal, m.CorniceLimestone, m.WalnutWood, m.SatinBrass,
                m.SignNavyGold, m.SignBronzeTrim, new Color(0.98f, 0.94f, 0.80f),
                addRearAndEastSide: true);

            // 3. Bld_R_NC_Garita (rot=180 -> front faces North +Z)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NC_Garita", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.SlateStone },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_PoliceBlue", m.AwningCharcoal },
                { "Mat_Bld_NeonCyan", m.SatinBrass },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            arch += BuildGaritaRelief(
                facadesRoot, "Bld_R_NC_Garita", "R2_Garita", "CONTROL VIP",
                m.PlinthCharcoal, m.CorniceLimestone, m.SignMarbleDark, m.SatinBrass,
                new Color(0.98f, 0.95f, 0.86f), m.WroughtIron);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R2_Garita_Bollard0", new Vector3(55.20f, baseY, 71.15f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(intRoot, "R2_Garita_Bollard1", new Vector3(57.80f, baseY, 71.15f), m.WroughtIron, m.SatinBrass);

            // 4. Landmark Dársena VIP + Placita cuidada al Sur de R_NC
            arch += BuildVipBayLandmark(vipRoot, s, m);
            arch += BuildRncSouthGarden(intRoot, s, m);

            // 5. Vegetación prolija (Ricos_Tree_2/3 fuera del perímetro R_NE sobre el jardín Este + Ricos_Tree_0/1)
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_2", "R2_FacetedTree_RNE_N", 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f, positionOverride: new Vector3(89.80f, 0.20f, 86.50f))) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_3", "R2_FacetedTree_RNE_S", 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f, positionOverride: new Vector3(89.80f, 0.20f, 61.50f))) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_0", "R2_FacetedTree_NW0", 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f)) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Ricos_Tree_1", "R2_FacetedTree_NW1", 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f)) trees++;

            // 2 árboles facetados en canteros en vereda Este de zone_ricos_02
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "R2_SidewalkTree_SE", new Vector3(72.10f, 0.20f, 62.50f), 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                createPlanter: true, matRim: m.LimestonePearl, matSoil: s.PlanterSoil, scale: 1.04f);
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "R2_SidewalkTree_NE", new Vector3(72.10f, 0.20f, 84.50f), 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                createPlanter: true, matRim: m.LimestonePearl, matSoil: s.PlanterSoil, scale: 1.04f);
            trees += 2;

            // 6. Luminarias (máx 4 PointLight LED blanco cálido sin sombras)
            float[] westLampZs = { 60.5f, 73.2f, 86.8f };
            for (int i = 0; i < westLampZs.Length; i++)
            {
                if (CityPolishToolkit.SpawnBalanceLamp(
                    lampsRoot, $"Lamp_Ricos02_West_{i}", new Vector3(60.90f, baseY, westLampZs[i]), 270f, 66.5f,
                    $"Ricos02_LampBulb_{i}", $"Ricos02_StreetLampLight_{i}",
                    m.LedBulb, RicosLampMaxIntensity, RicosLedColor, RicosLampCullDistance, RicosLampRange) != null)
                    lamps++;
            }
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Ricos02_East_0", new Vector3(72.10f, baseY, 68.2f), 90f, 66.5f,
                "Ricos02_LampBulb_3", "Ricos02_StreetLampLight_3",
                m.LedBulb, RicosLampMaxIntensity, RicosLedColor, RicosLampCullDistance, RicosLampRange) != null)
                lamps++;

            // 7. Calzada y vereda limpia
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "R2_AsphaltPatch_0", new Vector3(68.65f, 0f, 63.5f), new Vector3(1.30f, 1.85f, 1f), -16f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "R2_AsphaltPatch_1", new Vector3(68.80f, 0f, 82.0f), new Vector3(1.25f, 1.75f, 1f), 20f);

            // Alcantarillas en cordón Oeste (x=62.32, fuera del vano VIP z=76..84)
            CityPolishToolkit.PlaceSewerGrate(intRoot, "R2_SewerGrate_0", new Vector3(62.32f, 0f, 59.5f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "R2_SewerGrate_1", new Vector3(62.32f, 0f, 73.2f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "R2_SewerGrate_2", new Vector3(62.32f, 0f, 87.2f));

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_ricos_02", m.WroughtIron);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_ricos_02_0", m.WroughtIron);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_OneWay_Road_Ricos_NS_East", m.WroughtIron);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_VIP_Ricos_Darsena", m.WroughtIron);

            return $"ZoneRicos02 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        private static int BuildRneEstatePerimeter(GameObject parent, SharedPalette s, RicosPalette m)
        {
            const float westX = 74.10f;
            const float eastX = 86.80f;
            const float southZ = 56.80f;
            const float northZ = 89.20f;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            const float wallH = 0.88f;
            const float fenceTopY = baseY + 2.12f;
            const float pillarH = 2.34f;
            int c = 0;

            // Patio y sendero de piedra interior entre ambas mansiones (por encima del césped Sidewalk_R_NE_Garden maxY=0.190)
            CityPolishToolkit.CreateBox(parent, "R2_Estate_CourtyardPatio", new Vector3(80.45f, GardenLawnTopY - 0.004f, 73.00f), new Vector3(12.30f, 0.040f, 5.40f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R2_Estate_WalkFrontN", new Vector3(74.85f, GardenLawnTopY - 0.004f, 82.00f), new Vector3(1.40f, 0.040f, 11.40f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R2_Estate_WalkFrontS", new Vector3(74.85f, GardenLawnTopY - 0.004f, 64.00f), new Vector3(1.40f, 0.040f, 11.40f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R2_Estate_HedgeMidN", new Vector3(81.50f, baseY + 0.38f, 75.35f), new Vector3(7.60f, 0.76f, 0.65f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R2_Estate_HedgeMidS", new Vector3(81.50f, baseY + 0.38f, 70.65f), new Vector3(7.60f, 0.76f, 0.65f), m.HedgeTrimmed);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "R2_Estate_CenterPlanter", new Vector3(80.60f, GardenLawnTopY + 0.016f, 73.00f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafDeepCypress, 2, 1.15f);
            c += 5;

            // LADO OESTE (hacia zone_ricos_02) con portón central en z=70.9..75.1
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RNE_WestS", westX, southZ, 70.90f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RNE_WestN", westX, 75.10f, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] westPillars = { southZ, 61.5f, 66.2f, 70.90f, 75.10f, 79.8f, 84.5f, northZ };
            for (int i = 0; i < westPillars.Length; i++)
            {
                bool isGate = (i == 3 || i == 4);
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RNE_W{i}", westX, westPillars[i], baseY, isGate ? 2.86f : pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            }
            c += BuildWroughtIronGateAlongZ(parent, "RNE_MainGate", westX, 71.12f, 74.88f, baseY, 2.32f, m.WroughtIron, m.SatinBrass);

            // Placas identificatorias sobre las alas del frente Oeste con parantes verticales anclados al muro bajo
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_ResidenciaLasHeras", "RESIDENCIA LAS HERAS",
                new Vector3(westX - 0.14f, baseY + 2.48f, 82.00f), 270f, 3.60f, 0.44f,
                m.SignMarbleDark, m.SatinBrass, new Color(0.97f, 0.94f, 0.82f), charSize: 0.034f);
            CityPolishToolkit.CreateBox(parent, "Sign_LasHeras_PostL", new Vector3(westX - 0.02f, baseY + 1.66f, 80.75f), new Vector3(0.08f, 1.68f, 0.08f), m.WroughtIron);
            CityPolishToolkit.CreateBox(parent, "Sign_LasHeras_PostR", new Vector3(westX - 0.02f, baseY + 1.66f, 83.25f), new Vector3(0.08f, 1.68f, 0.08f), m.WroughtIron);
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_PalacioAlvear", "PALACIO ALVEAR",
                new Vector3(westX - 0.14f, baseY + 2.48f, 64.00f), 270f, 3.10f, 0.44f,
                m.SignForest, m.SatinBrass, new Color(0.97f, 0.94f, 0.82f), charSize: 0.034f);
            CityPolishToolkit.CreateBox(parent, "Sign_Alvear_PostL", new Vector3(westX - 0.02f, baseY + 1.66f, 62.95f), new Vector3(0.08f, 1.68f, 0.08f), m.WroughtIron);
            CityPolishToolkit.CreateBox(parent, "Sign_Alvear_PostR", new Vector3(westX - 0.02f, baseY + 1.66f, 65.05f), new Vector3(0.08f, 1.68f, 0.08f), m.WroughtIron);
            c += 4;

            // LADO ESTE, SUR y NORTE
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "RNE_East", eastX, southZ, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] eastPillars = { southZ, 64.9f, 73.0f, 81.1f, northZ };
            for (int i = 0; i < eastPillars.Length; i++)
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RNE_E{i}", eastX, eastPillars[i], baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);

            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "RNE_South", southZ, westX, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "RNE_North", northZ, westX, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] xPillars = { 78.33f, 82.56f };
            for (int i = 0; i < xPillars.Length; i++)
            {
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RNE_S{i}", xPillars[i], southZ, baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
                c += CityPolishToolkit.BuildEstatePillar(parent, $"RNE_N{i}", xPillars[i], northZ, baseY, pillarH, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            }
            return c;
        }

        private static int BuildVipBayLandmark(GameObject parent, SharedPalette s, RicosPalette m)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            const float wallH = 0.72f;
            const float fenceTopY = baseY + 1.62f;
            const float westX = 40.40f;
            const float eastX = 60.10f;
            const float northZ = 88.65f;
            int c = 0;

            // Borde Norte completo
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "VIP_North", northZ, westX, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            float[] northPillars = { westX, 45.32f, 50.25f, 55.18f, eastX };
            for (int i = 0; i < northPillars.Length; i++)
                c += CityPolishToolkit.BuildEstatePillar(parent, $"VIP_N{i}", northPillars[i], northZ, baseY, 1.88f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);

            // Tramos cerrados borde Oeste (vano vehicular z=75.8..84.2 queda 100% libre!)
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "VIP_WestS", westX, 71.10f, 75.50f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "VIP_WestN", westX, 84.50f, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_W_CornerS", westX, 71.10f, baseY, 1.88f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_W_GateS", westX, 75.50f, baseY, 3.05f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_W_GateN", westX, 84.50f, baseY, 3.05f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);

            // Tramos cerrados borde Este (vano vehicular z=75.8..84.2 queda 100% libre!)
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "VIP_EastS", eastX, 71.15f, 75.50f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongZ(parent, "VIP_EastN", eastX, 84.50f, northZ, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_E_CornerS", eastX, 71.15f, baseY, 1.88f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);

            // Cierres Sur (respetando CafeCheto x=42.24..50.76, Garita x=54.95..58.05, Sign_VIP_Ricos_Darsena en 50.25,71.20 y Broker en 59.50,70.50)
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "VIP_SouthW", 71.10f, westX, 42.24f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "VIP_SouthMid", 70.70f, 51.00f, 54.95f, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);
            c += CityPolishToolkit.BuildEstateFenceSegmentAlongX(parent, "VIP_SouthE", 71.15f, 58.05f, eastX, baseY, wallH, fenceTopY, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.WroughtIron);

            // Pórtico monumental acceso Este (hacia zone_ricos_02), dintel elevado y=4.60m, 0 colliders en vano vehicular!
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_Portal_S", eastX, 75.50f, baseY, 4.92f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            c += CityPolishToolkit.BuildEstatePillar(parent, "VIP_Portal_N", eastX, 84.50f, baseY, 4.92f, m.PlinthCharcoal, m.LimestonePearl, m.CorniceLimestone, m.SatinBrass);
            CityPolishToolkit.CreateBox(parent, "VIP_Portal_Beam", new Vector3(eastX, 4.62f, 80.00f), new Vector3(0.46f, 0.36f, 9.40f), m.WroughtIron);
            CityPolishToolkit.CreateBox(parent, "VIP_Portal_TrimTop", new Vector3(eastX, 4.84f, 80.00f), new Vector3(0.56f, 0.08f, 9.56f), m.SatinBrass);
            CityPolishToolkit.CreateBox(parent, "VIP_Portal_TrimBot", new Vector3(eastX, 4.42f, 80.00f), new Vector3(0.54f, 0.06f, 9.48f), m.SatinBrass);
            c += 3;

            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_DarsenaVIP_East", "DARSENA VIP",
                new Vector3(eastX + 0.24f, 4.62f, 80.00f), 90f, 4.40f, 0.68f,
                m.SignMarbleDark, m.SatinBrass, new Color(0.99f, 0.93f, 0.72f), charSize: 0.052f);
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_DarsenaVIP_West", "DARSENA VIP",
                new Vector3(eastX - 0.24f, 4.62f, 80.00f), 270f, 4.40f, 0.68f,
                m.SignMarbleDark, m.SatinBrass, new Color(0.99f, 0.93f, 0.72f), charSize: 0.052f);

            // Macetones y bolardos elegantes flanqueando las esquinas de los accesos (fuera del vano vehicular)
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "VIP_Planter_ES", new Vector3(61.15f, baseY, 74.95f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafEmerald, 0, 1.0f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "VIP_Planter_EN", new Vector3(61.15f, baseY, 85.05f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafRichSun, 1, 1.0f);
            CityPolishToolkit.PlaceOrnateBollard(parent, "VIP_Bollard_ES", new Vector3(61.55f, baseY, 75.55f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceOrnateBollard(parent, "VIP_Bollard_EN", new Vector3(61.55f, baseY, 84.45f), m.WroughtIron, m.SatinBrass);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "VIP_Planter_WS", new Vector3(39.35f, baseY, 74.95f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafEmerald, 2, 0.95f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "VIP_Planter_WN", new Vector3(39.35f, baseY, 85.05f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafRichSun, 1, 0.95f);
            return c;
        }

        private static int BuildRncSouthGarden(GameObject parent, SharedPalette s, RicosPalette m)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            // Placita manicured en la franja Sur de R_NC (por encima del césped Sidewalk_R_NC_Garden maxY=0.190)
            CityPolishToolkit.CreateBox(parent, "R2_Garden_WalkEW", new Vector3(50.00f, GardenLawnTopY - 0.004f, 59.40f), new Vector3(15.20f, 0.040f, 1.80f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R2_Garden_WalkNS", new Vector3(50.00f, GardenLawnTopY - 0.004f, 59.40f), new Vector3(1.80f, 0.040f, 7.20f), m.WalkwayStone);
            CityPolishToolkit.CreateBox(parent, "R2_Garden_CenterSquare", new Vector3(50.00f, GardenLawnTopY + 0.002f, 59.40f), new Vector3(4.20f, 0.040f, 4.20f), m.MarbleIvory);

            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(parent, "R2_Garden_Centerpiece", new Vector3(50.00f, GardenLawnTopY + 0.022f, 59.40f), m.LimestonePearl, m.SatinBrass, s.PlanterSoil, m.LeafDeepCypress, 0, 1.35f);

            // Setos geométricos bajos en las 4 esquinas
            CityPolishToolkit.CreateBox(parent, "R2_Garden_HedgeSW", new Vector3(45.20f, baseY + 0.34f, 56.95f), new Vector3(4.80f, 0.68f, 0.64f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R2_Garden_HedgeSE", new Vector3(54.80f, baseY + 0.34f, 56.95f), new Vector3(4.80f, 0.68f, 0.64f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R2_Garden_HedgeNW", new Vector3(45.20f, baseY + 0.34f, 61.85f), new Vector3(4.80f, 0.68f, 0.64f), m.HedgeTrimmed);
            CityPolishToolkit.CreateBox(parent, "R2_Garden_HedgeNE", new Vector3(54.80f, baseY + 0.34f, 61.85f), new Vector3(4.80f, 0.68f, 0.64f), m.HedgeTrimmed);

            // 2 bancos elegantes de madera y hierro en la placita
            PlaceEstateBench(parent, "R2_Garden_BenchW", new Vector3(46.80f, baseY, 59.40f), 90f, m.OakWarm, m.WroughtIron);
            PlaceEstateBench(parent, "R2_Garden_BenchE", new Vector3(53.20f, baseY, 59.40f), 270f, m.OakWarm, m.WroughtIron);
            return 7;
        }

        // =====================================================================
        // DIFERENCIACIÓN DE TORRES DE FONDO (RicosBackdrop_Root)
        // =====================================================================
        private static string ApplyBackdrop(GameObject backdropRoot, SharedPalette s, RicosPalette m)
        {
            int mats = 0, arch = 0, trees = 0;

            // SE Torres (0 clones entre Norte y Sur)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SE_TorreN", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.LimestonePearl },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_ConcreteDark", m.PlinthCharcoal },
                { "Mat_Bld_RoofTar", m.RoofSlateBlue },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_SE_TorreS", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.SandstoneChampagne },
                { "Mat_Bld_GoldTrim", m.WroughtIron },
                { "Mat_Bld_ConcreteDark", m.SlateStone },
                { "Mat_Bld_RoofTar", m.RoofBronzeDark },
                { "Mat_Bld_StoneTrim", m.TravertineWarm },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });

            // NW Torres (0 clones entre Norte y Sur)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NW_TorreN", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.TravertineWarm },
                { "Mat_Bld_GoldTrim", m.WroughtIron },
                { "Mat_Bld_ConcreteDark", m.PlinthMarbleGray },
                { "Mat_Bld_RoofTar", m.RoofCharcoalTile },
                { "Mat_Bld_StoneTrim", m.CorniceLimestone },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_R_NW_TorreS", new Dictionary<string, Material>
            {
                { "Mat_Bld_MarbleWhite", m.MarbleIvory },
                { "Mat_Bld_GoldTrim", m.SatinBrass },
                { "Mat_Bld_ConcreteDark", m.PlinthCharcoal },
                { "Mat_Bld_RoofTar", m.RoofSlateBlue },
                { "Mat_Bld_StoneTrim", m.LimestonePearl },
                { "Mat_Bld_MetalDark", m.WroughtIron },
                { "Mat_Bld_GlassLit", m.GlassLit },
                { "Mat_Bld_GlassDark", m.GlassDark },
            });

            // Romper las paredes traseras ciegas Este de NW_TorreN y NW_TorreS (visibles desde zone_ricos_02 / VIP Bay)
            arch += BuildTorreRearAccents(backdropRoot, "Bld_R_NW_TorreN", "RBG_NWTN", m);
            arch += BuildTorreRearAccents(backdropRoot, "Bld_R_NW_TorreS", "RBG_NWTS", m);
            arch += BuildTorreRearAccents(backdropRoot, "Bld_R_SE_TorreN", "RBG_SETN", m);
            arch += BuildTorreRearAccents(backdropRoot, "Bld_R_SE_TorreS", "RBG_SETS", m);

            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                backdropRoot, "Ricos_Tree_6", "RBG_FacetedTree_6", 0,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f)) trees++;
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                backdropRoot, "Ricos_Tree_7", "RBG_FacetedTree_7", 1,
                s.TreeBark, m.LeafEmerald, m.LeafRichSun, m.LeafDeepCypress, m.HedgeTrimmed,
                scale: 1.15f)) trees++;

            return $"Backdrop OK(mats={mats}, arch={arch}, trees={trees})";
        }

        // =====================================================================
        // BUILDERS DE RELIEVE 3D ESPECÍFICOS DE LOS ARQUETIPOS DE RICOS
        // =====================================================================
        private static int BuildCafeChetoRelief(
            GameObject parent,
            string bldName,
            string tag,
            string signLabel,
            Material plinthMat,
            Material corniceMat,
            Material frameMat,
            Material brassMat,
            Material signBoardMat,
            Material signTrimMat,
            Color textColor,
            bool addRearAndEastSide)
        {
            var go = GameObject.Find(bldName);
            if (go == null) return 0;

            int c = 0;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            // En Bld_CafeCheto el frente real es -go.transform.forward
            Vector3 frontDir = -go.transform.forward;
            float yawFront = Mathf.Atan2(frontDir.x, frontDir.z) * Mathf.Rad2Deg;
            float yawBack = yawFront + 180f;
            float yawRight = yawFront + 90f;
            float yawLeft = yawFront - 90f;
            Vector3 rightDir = Quaternion.Euler(0f, yawFront, 0f) * Vector3.right;

            // Centro de la fachada delantera real a partir del centro del cuerpo principal (local Z = -2.63)
            // Nota: como frente = -localForward, facing-Right = local -X y facing-Left = local +X
            Vector3 bodyFrontBase = go.transform.TransformPoint(new Vector3(0f, 0f, -2.63f));
            bodyFrontBase.y = baseY;
            Vector3 bodyBackBase = go.transform.TransformPoint(new Vector3(0f, 0f, 3.78f));
            bodyBackBase.y = baseY;
            Vector3 bodyRightBase = go.transform.TransformPoint(new Vector3(-4.10f, 0f, 0.57f));
            bodyRightBase.y = baseY;
            Vector3 bodyLeftBase = go.transform.TransformPoint(new Vector3(4.10f, 0f, 0.57f));
            bodyLeftBase.y = baseY;

            // Zócalo y cornisa delantera
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Front", bodyFrontBase, yawFront, 8.20f, 0.44f, plinthMat, corniceMat);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_Front", new Vector3(bodyFrontBase.x, 5.95f, bodyFrontBase.z), yawFront, 8.28f, corniceMat);

            // Ventanal principal (local X = -2.85..1.05 -> centro -0.90, width 3.90, y 1.06..3.06 -> centro 2.06, height 2.00)
            Vector3 winCenter = go.transform.TransformPoint(new Vector3(-0.90f, 0f, -2.68f));
            winCenter.y = 2.06f;
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"Win_{tag}_Main", winCenter, yawFront, 3.90f, 2.00f, frameMat, corniceMat);

            // Puerta principal (local X = 1.65..3.15 -> centro 2.40, width 1.50, y 0.24..2.84 -> height 2.68 desde baseY)
            Vector3 doorBase = go.transform.TransformPoint(new Vector3(2.40f, 0f, -2.66f));
            doorBase.y = baseY;
            c += CityPolishToolkit.BuildOrientedDoorFrame(parent, $"Door_{tag}", doorBase, yawFront, 1.50f, 2.68f, frameMat, corniceMat, brassMat);

            // Cartel elegante sobre la placa existente (local y=4.66 -> world y=4.66)
            Vector3 signPos = go.transform.TransformPoint(new Vector3(0f, 0f, -2.71f));
            signPos.y = 4.66f;
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, $"Sign_{tag}", signLabel, signPos, yawFront, 4.46f, 0.56f,
                signBoardMat, signTrimMat, textColor, charSize: 0.042f);

            // Laterales con zócalo, cornisa continua y marco de ventana lateral derecha (local X=-4.10, Z=+0.58)
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_L", bodyLeftBase, yawLeft, 6.41f, 0.44f, plinthMat, corniceMat);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_R", bodyRightBase, yawRight, 6.41f, 0.44f, plinthMat, corniceMat);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_L", new Vector3(bodyLeftBase.x, 5.95f, bodyLeftBase.z), yawLeft, 6.46f, corniceMat);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_R", new Vector3(bodyRightBase.x, 5.95f, bodyRightBase.z), yawRight, 6.46f, corniceMat);
            Vector3 sideWinR = go.transform.TransformPoint(new Vector3(-4.10f, 0f, 0.58f));
            sideWinR.y = 2.16f;
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"SideWinR_{tag}", sideWinR, yawRight, 1.80f, 1.40f, frameMat, corniceMat);

            if (addRearAndEastSide)
            {
                // Romper trasera ciega de Bld_R_NC_CafeCheto (vista desde Av/R_SC) y lateral Este (vista desde zone_ricos_02)
                c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Back", bodyBackBase, yawBack, 8.20f, 0.48f, plinthMat, corniceMat);
                c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_Back", new Vector3(bodyBackBase.x, 5.95f, bodyBackBase.z), yawBack, 8.28f, corniceMat);
                c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_BackMid", new Vector3(bodyBackBase.x, 3.35f, bodyBackBase.z), yawBack, 8.24f, corniceMat);

                for (int i = -1; i <= 1; i += 2)
                {
                    Vector3 panelCenter = bodyBackBase + rightDir * (i * 2.15f);
                    panelCenter.y = 2.05f;
                    CityPolishToolkit.CreateOrientedBox(parent, $"RearPanel_{tag}_{i}", panelCenter + (-frontDir) * 0.06f, Quaternion.Euler(0f, yawBack, 0f), new Vector3(1.90f, 1.85f, 0.10f), frameMat);
                    CityPolishToolkit.CreateOrientedBox(parent, $"RearPanelIn_{tag}_{i}", panelCenter + (-frontDir) * 0.09f, Quaternion.Euler(0f, yawBack, 0f), new Vector3(1.62f, 1.56f, 0.08f), signBoardMat);
                    Vector3 sconcePos = bodyBackBase + rightDir * (i * 3.45f) + Vector3.up * 3.85f + (-frontDir) * 0.10f;
                    CityPolishToolkit.CreateOrientedBox(parent, $"RearSconce_{tag}_{i}", sconcePos, Quaternion.Euler(0f, yawBack, 0f), new Vector3(0.18f, 0.34f, 0.14f), brassMat);
                    c += 3;
                }

                // Acentos arquitectónicos en lateral izquierdo (local +X, West) por completitud visual
                Vector3 sideLeftMid = bodyLeftBase;
                sideLeftMid.y = 2.15f;
                Vector3 outL = Quaternion.Euler(0f, yawLeft, 0f) * Vector3.forward;
                CityPolishToolkit.CreateOrientedBox(parent, $"SideFrame_{tag}", sideLeftMid + outL * 0.06f, Quaternion.Euler(0f, yawLeft, 0f), new Vector3(2.20f, 1.65f, 0.09f), frameMat);
                CityPolishToolkit.CreateOrientedBox(parent, $"SideFrameIn_{tag}", sideLeftMid + outL * 0.09f, Quaternion.Euler(0f, yawLeft, 0f), new Vector3(1.90f, 1.38f, 0.07f), signBoardMat);
                c += 2;
            }
            return c;
        }

        private static int BuildGaritaRelief(
            GameObject parent,
            string bldName,
            string tag,
            string signLabel,
            Material plinthMat,
            Material corniceMat,
            Material signBoardMat,
            Material signTrimMat,
            Color textColor,
            Material ironMat)
        {
            var go = GameObject.Find(bldName);
            if (go == null) return 0;

            int c = 0;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            Vector3 frontDir = -go.transform.forward;
            float yawFront = Mathf.Atan2(frontDir.x, frontDir.z) * Mathf.Rad2Deg;

            // Zócalo perimetral de piedra oscura sobre los 4 lados del cuerpo 2.60 x 2.60
            for (int side = 0; side < 4; side++)
            {
                float yaw = yawFront + side * 90f;
                Vector3 outDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 baseCenter = new Vector3(go.transform.position.x, baseY, go.transform.position.z) + outDir * 1.30f;
                c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_{side}", baseCenter, yaw, 2.62f, 0.36f, plinthMat, corniceMat);
            }

            // Placa institucional limpia montada en la cenefa del techo (1.55 desde centro)
            Vector3 signPos = new Vector3(go.transform.position.x, 2.84f, go.transform.position.z) + frontDir * 1.56f;
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, $"Sign_{tag}", signLabel, signPos, yawFront, 2.68f, 0.34f,
                signBoardMat, signTrimMat, textColor, charSize: 0.029f);

            // Remate perimetral discreto en borde superior de la marquesina
            Vector3 topCenter = new Vector3(go.transform.position.x, 3.015f, go.transform.position.z);
            CityPolishToolkit.CreateBox(parent, $"Cap_{tag}_Roof", topCenter, new Vector3(3.16f, 0.04f, 3.16f), ironMat);
            c++;
            return c;
        }

        private static int BuildMansionRelief(GameObject parent, string bldName, string tag, bool isTypeA, RicosPalette m)
        {
            var go = GameObject.Find(bldName);
            if (go == null) return 0;

            int c = 0;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            Vector3 frontDir = -go.transform.forward;
            float yawFront = Mathf.Atan2(frontDir.x, frontDir.z) * Mathf.Rad2Deg;
            float yawBack = yawFront + 180f;
            float yawRight = yawFront + 90f;
            float yawLeft = yawFront - 90f;

            // En local space de Mansion_A/B: frente = -localForward => facing-Left = local +X, facing-Right = local -X
            // Pared principal real MarbleWhite: local X in [-5.50..+5.50] (width 11.00), local Z in [-3.75..+4.45] (depth 8.20, center +0.35)
            float eaveY = isTypeA ? 8.32f : 8.92f;
            float midY = 4.42f;
            Vector3 fBase = go.transform.TransformPoint(new Vector3(0f, 0f, -3.75f)); fBase.y = baseY;
            Vector3 bBase = go.transform.TransformPoint(new Vector3(0f, 0f,  4.45f)); bBase.y = baseY;
            Vector3 lBase = go.transform.TransformPoint(new Vector3( 5.50f, 0f, 0.35f)); lBase.y = baseY;
            Vector3 rBase = go.transform.TransformPoint(new Vector3(-5.50f, 0f, 0.35f)); rBase.y = baseY;

            Material plinthMat = isTypeA ? m.PlinthCharcoal : m.PlinthMarbleGray;
            Material frameMat = isTypeA ? m.WroughtIron : m.WalnutWood;

            // Zócalos en los 4 lados
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Front", fBase, yawFront, 11.00f, 0.56f, plinthMat, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Back", bBase, yawBack, 11.00f, 0.56f, plinthMat, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_SideL", lBase, yawLeft, 8.20f, 0.56f, plinthMat, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_SideR", rBase, yawRight, 8.20f, 0.56f, plinthMat, m.CorniceLimestone);

            // Cornisas de remate bajo alero en los 4 lados + banda media
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_FrontTop", new Vector3(fBase.x, eaveY, fBase.z), yawFront, 11.10f, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_BackTop", new Vector3(bBase.x, eaveY, bBase.z), yawBack, 11.10f, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_SideLTop", new Vector3(lBase.x, eaveY, lBase.z), yawLeft, 8.30f, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_SideRTop", new Vector3(rBase.x, eaveY, rBase.z), yawRight, 8.30f, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_SideLMid", new Vector3(lBase.x, midY, lBase.z), yawLeft, 8.26f, m.CorniceLimestone);
            c += CityPolishToolkit.BuildOrientedCornice(parent, $"Cornice_{tag}_SideRMid", new Vector3(rBase.x, midY, rBase.z), yawRight, 8.26f, m.CorniceLimestone);

            // Enmarcar ventanas laterales (que en R_SC dan directo a zone_ricos_01 y eran muy planas!) + pilastras y apliques de bronce
            // Como frente = -localForward, local +X es facing-Left (yawLeft) y local -X es facing-Right (yawRight)
            float[] sideSigns = { -1f, +1f };
            for (int sIdx = 0; sIdx < sideSigns.Length; sIdx++)
            {
                float sx = sideSigns[sIdx];
                float yaw = sx > 0f ? yawLeft : yawRight;
                Vector3 outDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 rightOnFace = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
                Vector3 winBase = go.transform.TransformPoint(new Vector3(sx * 5.50f, 0f, 0.35f));

                c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"SideWinLo_{tag}_{sIdx}", new Vector3(winBase.x, 2.26f, winBase.z), yaw, 1.82f, 1.44f, frameMat, m.CorniceLimestone);
                c += CityPolishToolkit.BuildOrientedWindowFrame(parent, $"SideWinHi_{tag}_{sIdx}", new Vector3(winBase.x, 6.06f, winBase.z), yaw, 1.82f, 1.62f, frameMat, m.CorniceLimestone);

                // Pilastras y apliques clásicos flanqueando las aberturas laterales para romper paredes ciegas
                Vector3 sideCenter = sx > 0f ? lBase : rBase;
                for (int pIdx = -1; pIdx <= 1; pIdx += 2)
                {
                    Vector3 pilPos = sideCenter + rightOnFace * (pIdx * 2.55f) + outDir * 0.08f;
                    CityPolishToolkit.CreateOrientedBox(parent, $"SidePilaster_{tag}_{sIdx}_{pIdx}", new Vector3(pilPos.x, baseY + eaveY * 0.5f, pilPos.z), Quaternion.Euler(0f, yaw, 0f), new Vector3(0.28f, eaveY - 0.15f, 0.16f), m.CorniceLimestone);

                    Vector3 sconcePos = sideCenter + rightOnFace * (pIdx * 1.55f) + outDir * 0.14f;
                    CityPolishToolkit.CreateOrientedBox(parent, $"SideSconce_{tag}_{sIdx}_{pIdx}", new Vector3(sconcePos.x, 3.05f, sconcePos.z), Quaternion.Euler(0f, yaw, 0f), new Vector3(0.16f, 0.32f, 0.14f), m.SatinBrass);
                    c += 2;
                }
            }
            return c;
        }

        private static int BuildTorreRearAccents(GameObject parent, string bldName, string tag, RicosPalette m)
        {
            var go = GameObject.Find(bldName);
            if (go == null) return 0;

            int c = 0;
            // En Bld_TorreResidencial el frente es -forward; el fondo ciego está en local Z = +4.30 (4.40 en base)
            Vector3 backDir = go.transform.forward;
            float yawBack = Mathf.Atan2(backDir.x, backDir.z) * Mathf.Rad2Deg;
            Vector3 rightOnFace = Quaternion.Euler(0f, yawBack, 0f) * Vector3.right;
            Vector3 backBase = go.transform.TransformPoint(new Vector3(0f, 0f, 4.30f));
            backBase.y = CityPolishToolkit.SidewalkTopY;

            // Bandas horizontales sobrias de piedra clara para cortar la pared blanca plana
            float[] bandYs = { 3.92f, 7.60f, 11.20f, 14.80f };
            for (int i = 0; i < bandYs.Length; i++)
            {
                c += CityPolishToolkit.BuildOrientedCornice(parent, $"Band_{tag}_{i}", new Vector3(backBase.x, bandYs[i], backBase.z), yawBack, 9.28f, m.CorniceLimestone);
            }

            // 2 pilastras verticales + paños de vidrio arquitectónico oscuros (sin emisivo)
            for (int p = -1; p <= 1; p += 2)
            {
                Vector3 pilPos = backBase + rightOnFace * (p * 2.10f) + backDir * 0.08f;
                CityPolishToolkit.CreateOrientedBox(parent, $"Pil_{tag}_{p}", new Vector3(pilPos.x, 9.95f, pilPos.z), Quaternion.Euler(0f, yawBack, 0f), new Vector3(0.30f, 12.10f, 0.16f), m.PlinthMarbleGray);
                c++;
                for (int fl = 0; fl < 3; fl++)
                {
                    Vector3 accPos = backBase + rightOnFace * (p * 3.15f) + backDir * 0.06f;
                    accPos.y = 5.80f + fl * 3.60f;
                    CityPolishToolkit.CreateOrientedBox(parent, $"GlassAcc_{tag}_{p}_{fl}", accPos, Quaternion.Euler(0f, yawBack, 0f), new Vector3(1.15f, 1.65f, 0.08f), m.GlassDark);
                    c++;
                }
            }
            return c;
        }

        private static int BuildWroughtIronGateAlongZ(GameObject parent, string name, float wallX, float zA, float zB, float baseY, float height, Material ironMat, Material brassMat)
        {
            float zMid = (zA + zB) * 0.5f;
            float width = zB - zA;
            int c = 0;

            // Collider sólido invisible para impedir paso de NPCs / jugador al predio cerrado
            CityPolishToolkit.CreateBox(parent, $"{name}_Collider", new Vector3(wallX, baseY + height * 0.5f, zMid), new Vector3(0.14f, height, width), ironMat, keepCollider: true)
                .GetComponent<Renderer>().enabled = false;

            // Bastidores perimetrales e intermedio
            CityPolishToolkit.CreateBox(parent, $"{name}_TopRail", new Vector3(wallX, baseY + height - 0.06f, zMid), new Vector3(0.08f, 0.09f, width), ironMat);
            CityPolishToolkit.CreateBox(parent, $"{name}_MidRail", new Vector3(wallX, baseY + height * 0.48f, zMid), new Vector3(0.08f, 0.07f, width), ironMat);
            CityPolishToolkit.CreateBox(parent, $"{name}_BotRail", new Vector3(wallX, baseY + 0.14f, zMid), new Vector3(0.08f, 0.10f, width), ironMat);
            CityPolishToolkit.CreateBox(parent, $"{name}_CenterStile", new Vector3(wallX, baseY + height * 0.5f, zMid), new Vector3(0.09f, height, 0.10f), ironMat);
            CityPolishToolkit.CreateBox(parent, $"{name}_LockBrass", new Vector3(wallX - 0.055f, baseY + 1.12f, zMid), new Vector3(0.04f, 0.24f, 0.24f), brassMat);
            c += 6;

            int idx = 0;
            for (float z = zA + 0.18f; z < zB - 0.12f; z += 0.28f)
            {
                CityPolishToolkit.CreateBox(parent, $"{name}_Bar_{idx++}", new Vector3(wallX, baseY + height * 0.5f + 0.04f, z), new Vector3(0.036f, height + 0.08f, 0.036f), ironMat);
                c++;
            }
            return c;
        }

        private static void PlaceBistroTableSet(GameObject parent, string name, Vector3 groundPos, Material marbleMat, Material ironMat, Material woodMat, Material brassMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;

            var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            foot.name = name + "_Foot";
            foot.transform.SetParent(root.transform, false);
            foot.transform.position = groundPos + new Vector3(0f, 0.025f, 0f);
            foot.transform.localScale = new Vector3(0.42f, 0.025f, 0.42f);
            foot.GetComponent<Renderer>().sharedMaterial = ironMat;
            Object.DestroyImmediate(foot.GetComponent<Collider>());

            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stem.name = name + "_Stem";
            stem.transform.SetParent(root.transform, false);
            stem.transform.position = groundPos + new Vector3(0f, 0.37f, 0f);
            stem.transform.localScale = new Vector3(0.06f, 0.35f, 0.06f);
            stem.GetComponent<Renderer>().sharedMaterial = ironMat;
            Object.DestroyImmediate(stem.GetComponent<Collider>());

            var top = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            top.name = name + "_Top";
            top.transform.SetParent(root.transform, false);
            top.transform.position = groundPos + new Vector3(0f, 0.74f, 0f);
            top.transform.localScale = new Vector3(0.76f, 0.028f, 0.76f);
            top.GetComponent<Renderer>().sharedMaterial = marbleMat;
            Object.DestroyImmediate(top.GetComponent<Collider>());

            var rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = name + "_BrassRim";
            rim.transform.SetParent(root.transform, false);
            rim.transform.position = groundPos + new Vector3(0f, 0.725f, 0f);
            rim.transform.localScale = new Vector3(0.79f, 0.014f, 0.79f);
            rim.GetComponent<Renderer>().sharedMaterial = brassMat;
            Object.DestroyImmediate(rim.GetComponent<Collider>());

            // 2 sillas compactas frente y espalda (sobre eje Z para no invadir vereda)
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 cPos = groundPos + new Vector3(0f, 0f, side * 0.62f);
                CityPolishToolkit.CreateBox(root, $"{name}_ChairSeat_{side}", cPos + new Vector3(0f, 0.44f, 0f), new Vector3(0.38f, 0.05f, 0.38f), woodMat);
                CityPolishToolkit.CreateBox(root, $"{name}_ChairLeg_{side}", cPos + new Vector3(0f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.08f), ironMat);
                CityPolishToolkit.CreateBox(root, $"{name}_ChairBack_{side}", cPos + new Vector3(0f, 0.68f, side * 0.16f), new Vector3(0.38f, 0.42f, 0.05f), ironMat);
            }
        }

        private static void PlaceEstateBench(GameObject parent, string name, Vector3 groundPos, float yaw, Material woodMat, Material ironMat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;

            CityPolishToolkit.CreateOrientedBox(root, name + "_Seat", groundPos + new Vector3(0f, 0.44f, 0f), rot, new Vector3(1.65f, 0.07f, 0.48f), woodMat);
            CityPolishToolkit.CreateOrientedBox(root, name + "_Back", groundPos + new Vector3(0f, 0.72f, 0f) - fwd * 0.20f, rot, new Vector3(1.65f, 0.36f, 0.06f), woodMat);
            for (int s = -1; s <= 1; s += 2)
            {
                CityPolishToolkit.CreateOrientedBox(root, $"{name}_Leg_{s}", groundPos + new Vector3(0f, 0.22f, 0f) + right * (s * 0.68f), rot, new Vector3(0.09f, 0.44f, 0.44f), ironMat);
            }
        }

        // =====================================================================
        // STATIC BATCHING EN EDIFICIOS Y PROPS EXISTENTES DE RICOS
        // =====================================================================
        private static int MarkExistingRicosEnvironmentStatic()
        {
            int marked = 0;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

            string[] exactTargets =
            {
                "Bld_R_SW_CafeCheto", "Bld_R_SW_Garita",
                "Bld_R_SC_MansionN", "Bld_R_SC_MansionS",
                "Bld_R_NE_MansionN", "Bld_R_NE_MansionS",
                "Bld_R_NC_CafeCheto", "Bld_R_NC_Garita",
                "Bld_R_SE_TorreN", "Bld_R_SE_TorreS",
                "Bld_R_NW_TorreN", "Bld_R_NW_TorreS",
                "Sign_P_zone_ricos_01", "Sign_NoPark_zone_ricos_01_0", "Sign_OneWay_Road_Ricos_NS_West", "Sign_WrongWay_Road_Ricos_NS_West",
                "Sign_P_zone_ricos_02", "Sign_NoPark_zone_ricos_02_0", "Sign_OneWay_Road_Ricos_NS_East", "Sign_WrongWay_Road_Ricos_NS_East",
                "Sign_OneWay_Road_Ricos_EW_Mid", "Sign_WrongWay_Road_Ricos_EW_Mid",
                "Sign_VIP_Ricos_Darsena", "Sign_Ricos",
                "BusStop_Ricos", "Lamp_AvN_3", "Lamp_AvN_4", "Lamp_AvN_5",
            };

            foreach (var name in exactTargets)
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                var rends = go.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (rends[i].gameObject.GetComponentInParent<Rigidbody>() != null) continue;
                    GameObjectUtility.SetStaticEditorFlags(rends[i].gameObject, flags);
                    marked++;
                }
            }
            return marked;
        }

        // =====================================================================
        // PALETAS DE MATERIALES (RICOS — MÁRMOLES, TRAVERTINOS, BRONCE Y HIERRO)
        // =====================================================================
        private struct SharedPalette
        {
            public Texture2D TexPlaster;
            public Texture2D TexGranite;
            public Material TreeBark;
            public Material PlanterSoil;
        }

        private struct RicosPalette
        {
            public Material MarbleIvory, TravertineWarm, LimestonePearl, SandstoneChampagne, SlateStone;
            public Material PlinthCharcoal, PlinthMarbleGray, CorniceLimestone, WalkwayStone;
            public Material WroughtIron, SatinBrass, WalnutWood, OakWarm;
            public Material AwningBritishGreen, AwningMidnightNavy, AwningChampagne, AwningCharcoal;
            public Material RoofSlateBlue, RoofBronzeDark, RoofCharcoalTile;
            public Material SignMarbleDark, SignForest, SignNavyGold, SignBronzeTrim;
            public Material HedgeTrimmed, LeafEmerald, LeafRichSun, LeafDeepCypress;
            public Material GlassLit, GlassDark, LedBulb;
        }

        private static SharedPalette LoadSharedMaterials()
        {
            return new SharedPalette
            {
                TexPlaster = CityPolishToolkit.LoadSharedTexture("Tex_C1_PlasterStucco.png"),
                TexGranite = CityPolishToolkit.LoadSharedTexture("Tex_C1_PlinthGranite.png"),
                TreeBark = CityPolishToolkit.LoadSharedMaterial("Mat_C1_TreeBark.mat"),
                PlanterSoil = CityPolishToolkit.LoadSharedMaterial("Mat_C1_PlanterSoil.mat"),
            };
        }

        private static RicosPalette CreateDistrictMaterials(SharedPalette s)
        {
            var stuccoTile = new Vector2(2f, 2f);
            var graniteTile = new Vector2(2.5f, 1.5f);
            var stoneTex = s.TexGranite != null ? s.TexGranite : s.TexPlaster;

            return new RicosPalette
            {
                // Piedras / mármoles nobles
                MarbleIvory = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_MarbleIvory", s.TexPlaster, stuccoTile, new Color(0.93f, 0.91f, 0.87f), 0.24f),
                TravertineWarm = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_TravertineWarm", s.TexPlaster, stuccoTile, new Color(0.86f, 0.80f, 0.70f), 0.18f),
                LimestonePearl = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_LimestonePearl", s.TexPlaster, stuccoTile, new Color(0.87f, 0.86f, 0.82f), 0.16f),
                SandstoneChampagne = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_SandstoneChampagne", s.TexPlaster, stuccoTile, new Color(0.84f, 0.77f, 0.65f), 0.15f),
                SlateStone = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_SlateStone", stoneTex, graniteTile, new Color(0.32f, 0.35f, 0.39f), 0.20f),
                PlinthCharcoal = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_PlinthCharcoal", stoneTex, graniteTile, new Color(0.24f, 0.25f, 0.27f), 0.26f),
                PlinthMarbleGray = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_PlinthMarbleGray", stoneTex, graniteTile, new Color(0.56f, 0.56f, 0.54f), 0.24f),
                CorniceLimestone = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_CorniceLimestone", s.TexPlaster, stuccoTile, new Color(0.80f, 0.78f, 0.73f), 0.16f),
                WalkwayStone = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_WalkwayStone", stoneTex, new Vector2(4f, 4f), new Color(0.76f, 0.74f, 0.69f), 0.16f),

                // Metales / maderas nobles
                WroughtIron = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_WroughtIron", new Color(0.12f, 0.13f, 0.15f), 0.42f),
                SatinBrass = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_SatinBrass", new Color(0.72f, 0.58f, 0.30f), 0.58f),
                WalnutWood = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_WalnutWood", new Color(0.28f, 0.18f, 0.11f), 0.28f),
                OakWarm = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_OakWarm", new Color(0.46f, 0.31f, 0.18f), 0.26f),

                // Toldos sobrios
                AwningBritishGreen = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_AwningBritishGreen", new Color(0.11f, 0.27f, 0.19f), 0.16f),
                AwningMidnightNavy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_AwningMidnightNavy", new Color(0.11f, 0.17f, 0.28f), 0.16f),
                AwningChampagne = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_AwningChampagne", new Color(0.90f, 0.86f, 0.77f), 0.14f),
                AwningCharcoal = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_AwningCharcoal", new Color(0.18f, 0.19f, 0.22f), 0.18f),

                // Techos diferenciados
                RoofSlateBlue = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_RoofSlateBlue", new Color(0.22f, 0.27f, 0.34f), 0.22f),
                RoofBronzeDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_RoofBronzeDark", new Color(0.40f, 0.28f, 0.19f), 0.24f),
                RoofCharcoalTile = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_RoofCharcoalTile", new Color(0.19f, 0.20f, 0.22f), 0.20f),

                // Carteles elegantes
                SignMarbleDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Ricos_SignMarbleDark", stoneTex, stuccoTile, new Color(0.13f, 0.14f, 0.16f), 0.34f),
                SignForest = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_SignForest", new Color(0.10f, 0.24f, 0.17f), 0.28f),
                SignNavyGold = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_SignNavyGold", new Color(0.10f, 0.16f, 0.27f), 0.30f),
                SignBronzeTrim = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_SignBronzeTrim", new Color(0.58f, 0.44f, 0.22f), 0.50f),

                // Vegetación cuidada
                HedgeTrimmed = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_HedgeTrimmed", new Color(0.17f, 0.35f, 0.19f), 0.10f),
                LeafEmerald = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_LeafEmerald", new Color(0.18f, 0.42f, 0.22f), 0.12f),
                LeafRichSun = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_LeafRichSun", new Color(0.32f, 0.52f, 0.22f), 0.12f),
                LeafDeepCypress = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Ricos_LeafDeepCypress", new Color(0.12f, 0.29f, 0.17f), 0.11f),

                // Vidrios elegantes (calidez sutil con reflejo, no amarillo plano)
                GlassLit = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Ricos_GlassLit", s.TexPlaster, new Color(0.76f, 0.72f, 0.60f), new Color(0.28f, 0.22f, 0.12f), 0.86f),
                GlassDark = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Ricos_GlassDark", s.TexPlaster, new Color(0.18f, 0.23f, 0.28f), Color.black, 0.90f),

                // Bombilla LED blanco cálido
                LedBulb = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Ricos_LedBulb", new Color(1.0f, 0.97f, 0.90f), RicosLedColor * 3.2f),
            };
        }
    }
}
#endif
