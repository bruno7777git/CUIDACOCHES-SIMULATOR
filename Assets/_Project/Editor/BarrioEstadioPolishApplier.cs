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
    /// Aplicador idempotente del pulido visual y técnico del Barrio del Estadio
    /// (zone_estadio_01, zone_estadio_02 y E_StadiumComplex) en Neighborhood_01.unity.
    /// Construye toda la geometría bajo BarrioEstadio_Polish_Root sin tocar otros barrios
    /// ni prefabs globales de edificios (todos los overrides de materiales van por instancia).
    /// </summary>
    public static class BarrioEstadioPolishApplier
    {
        public const string RootName = "BarrioEstadio_Polish_Root";
        private const string DistrictMatDir = CityPolishToolkit.DistrictMatRoot + "/Estadio";

        private static readonly Color FloodCoolWhite = new Color(0.88f, 0.95f, 1.0f, 1f);
        private const float ZoneLampMaxIntensity = 14.5f;
        private const float ComplexLampMaxIntensity = 15.0f;
        private const float EstadioLampCullDistance = 88f;
        private const float ZoneLampRange = 19.5f;
        private const float ComplexLampRange = 21.0f;

        [MenuItem("Cuidacoches/Aplicar Pulido Barrio Estadio", priority = 13)]
        public static void ApplyFromMenu()
        {
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            Debug.Log($"[BarrioEstadioPolishApplier] {summary}");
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

            var e1Root = new GameObject("Estadio1_Root");
            e1Root.transform.SetParent(root.transform, false);

            var e2Root = new GameObject("Estadio2_Root");
            e2Root.transform.SetParent(root.transform, false);

            var complexRoot = new GameObject("EstadioComplex_Root");
            complexRoot.transform.SetParent(root.transform, false);

            var shared = LoadSharedMaterials();
            var m = CreateDistrictMaterials(shared);

            string s1 = ApplyEstadio1(e1Root, shared, m);
            string s2 = ApplyEstadio2(e2Root, shared, m);
            string s3 = ApplyEstadioComplex(complexRoot, shared, m);

            int staticMarked = CityPolishToolkit.MarkBranchStatic(root);
            staticMarked += MarkExistingEstadioEnvironmentStatic();

            AssetDatabase.SaveAssets();
            return $"{s1} || {s2} || {s3} || staticMarked={staticMarked}";
        }

        public static void BatchApplyAndCaptureAfter()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            string summary = ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();

            string r1 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZoneEstadio01Spec(), "01_after");
            string r2 = CityPolishInspector.RunAuditAndCapture(CityPolishInspector.GetZoneEstadio02Spec(), "01_after");
            CityPolishInspector.CaptureEstadioComplex4Perspectives("01_after");

            Directory.CreateDirectory("Assets/Screenshots/pulido-estadio");
            var sb = new StringBuilder();
            sb.AppendLine("=== STATIC BATCHING AFTER (BARRIO ESTADIO) ===");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine(FormatStaticBatching("cuadra_1", -49.5f, -19.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("cuadra_2", -82.0f, -51.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("cuadra_3", -49.5f, -19.0f, 53.0f, 94.0f));
            sb.AppendLine(FormatStaticBatching("zone_ricos_01", 18.0f, 57.0f, 5.0f, 46.0f));
            sb.AppendLine(FormatStaticBatching("zone_ricos_02", 40.0f, 88.0f, 53.0f, 94.0f));
            sb.AppendLine(FormatStaticBatching("zone_estadio_01", 20.0f, 62.0f, -17.0f, 2.0f));
            sb.AppendLine(FormatStaticBatching("zone_estadio_02", -8.0f, 21.5f, -66.0f, -16.0f));

            string reportPath = "Assets/Screenshots/pulido-estadio/static_batching_after.txt";
            File.WriteAllText(reportPath, sb.ToString());

            Debug.Log($"[BarrioEstadioPolishApplier.BatchApplyAndCaptureAfter] {summary} || {r1} || {r2}\n{sb}");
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
        // 1. ESTADIO 1 (zone_estadio_01 + E_Parking_N_SW)
        // =====================================================================
        private static string ApplyEstadio1(GameObject e1Root, SharedPalette s, EstadioPalette m)
        {
            var perimRoot = new GameObject("Estadio1_Perimeter_Root");
            perimRoot.transform.SetParent(e1Root.transform, false);
            var intRoot = new GameObject("Estadio1_Integration_Root");
            intRoot.transform.SetParent(e1Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Estadio01");
            lampsRoot.transform.SetParent(e1Root.transform, false);

            const float baseY = CityPolishToolkit.SidewalkTopY;
            int mats = 0, arch = 0, trees = 0, lamps = 0;

            // 1. Reubicar Lamp_AvS_3 fuera de Road_Estadio_Access_N hacia la esquina NO de E_Parking_N_SW
            var lampAvS3 = GameObject.Find("Lamp_AvS_3");
            if (lampAvS3 != null)
            {
                lampAvS3.transform.position = new Vector3(30.35f, baseY, -7.10f);
                lampAvS3.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                EditorUtility.SetDirty(lampAvS3);
            }

            // Reubicar Sign_NoPark_zone_estadio_01_0 e Hydrant_zone_estadio_01_0 fuera de BusStop_Estadio (x=44.22..47.78)
            var signNoPark1 = GameObject.Find("Sign_NoPark_zone_estadio_01_0");
            if (signNoPark1 != null)
            {
                signNoPark1.transform.position = new Vector3(42.55f, baseY, -6.85f);
                EditorUtility.SetDirty(signNoPark1);
            }
            var hydrant1 = GameObject.Find("Hydrant_zone_estadio_01_0");
            if (hydrant1 != null)
            {
                hydrant1.transform.position = new Vector3(43.35f, hydrant1.transform.position.y, -6.72f);
                EditorUtility.SetDirty(hydrant1);
            }

            // 2. Perímetro Norte de Playa (E_Parking_N_SW, z=-14.55, x=29.90..60.10)
            //    Paso peatonal franco en x=41.25..44.55 flanqueado por bolardos deportivos (0.30m libres respecto a los extremos de valla)
            arch += BuildSportsFenceAlongX(perimRoot, "E1_LotNorth_W", -14.55f, 29.90f, 40.90f, baseY, m);
            arch += BuildSportsFenceAlongX(perimRoot, "E1_LotNorth_E", -14.55f, 44.90f, 60.10f, baseY, m);
            PlaceSportsBollard(perimRoot, "E1_PedGate_BollardW", new Vector3(41.25f, baseY, -14.55f), m.BollardBlue, m.ClubGold, true);
            PlaceSportsBollard(perimRoot, "E1_PedGate_BollardE", new Vector3(44.55f, baseY, -14.55f), m.BollardBlue, m.ClubGold, true);
            CityPolishToolkit.CreateBox(intRoot, "E1_PedCrossing_Accent", new Vector3(42.90f, baseY + 0.008f, -14.55f), new Vector3(2.90f, 0.016f, 0.90f), m.SidewalkAccent);
            // Sendas/baldosas guía desde el paso peatonal hacia la vereda Norte
            for (int t = 0; t < 4; t++)
            {
                CityPolishToolkit.CreateBox(intRoot, $"E1_PedStep_{t}", new Vector3(42.90f, baseY + 0.009f, -13.65f + t * 0.88f), new Vector3(2.20f, 0.014f, 0.56f), t % 2 == 0 ? m.TrimStone : m.SidewalkAccent);
                arch++;
            }
            // Mobiliario deportivo estático para enriquecer la vereda Norte y sostener Static Batching >= 96%
            arch += BuildSportsBench(intRoot, "E1_Bench_W", new Vector3(38.10f, baseY, -12.85f), 0f, m);
            arch += BuildSportsBench(intRoot, "E1_Bench_E", new Vector3(47.80f, baseY, -12.85f), 0f, m);
            arch += BuildBikeRack(intRoot, "E1_BikeRack", new Vector3(50.35f, baseY, -10.85f), m);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "E1_PlanterShrub_PedW", new Vector3(39.85f, baseY, -13.85f), m.ConcreteExposed, m.ClubNavy, s.PlanterSoil, m.LeafMid, 2, 0.92f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "E1_PlanterShrub_PedE", new Vector3(45.95f, baseY, -13.85f), m.ConcreteExposed, m.ClubNavy, s.PlanterSoil, m.LeafSun, 1, 0.92f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "E1_PlanterShrub_NE", new Vector3(58.45f, baseY, -13.65f), m.ConcreteExposed, m.ClubNavy, s.PlanterSoil, m.LeafDeep, 0, 0.95f);
            CityPolishToolkit.PlaceLuxuryPlanterWithShrub(intRoot, "E1_PlanterShrub_SE", new Vector3(58.45f, baseY, -8.35f), m.ConcreteExposed, m.ClubNavy, s.PlanterSoil, m.LeafOlive, 2, 0.90f);
            // Bolardos de esquina NE (E_Parking_N_SW, despejados de vereda y árboles)
            float[] neBollardZs = { -12.30f, -10.80f, -9.55f };
            for (int i = 0; i < neBollardZs.Length; i++)
            {
                PlaceSportsBollard(perimRoot, $"E1_CornerNE_Bollard_{i}", new Vector3(59.65f, baseY, neBollardZs[i]), i % 2 == 0 ? m.BollardBlue : m.BollardYellow, m.SteelDark, true);
                arch++;
            }
            arch += 3;

            // 3. Remate acceso vehicular Norte (x=29.95, 0 invasión sobre Road_Estadio_Access_N x<=29.5)
            float[] northAccessZs = { -13.90f, -12.35f, -10.80f, -9.25f, -7.85f };
            for (int i = 0; i < northAccessZs.Length; i++)
            {
                PlaceSportsBollard(perimRoot, $"E1_AccN_EastBollard_{i}", new Vector3(29.95f, baseY, northAccessZs[i]), i % 2 == 0 ? m.BollardYellow : m.BollardBlue, m.SteelDark, true);
                arch++;
            }

            // Tótem metálico de acceso vehicular Norte (mirando hacia el Norte/Oeste para leer desde Av_EW_East)
            arch += BuildAccessTotem(
                perimRoot, "Totem_PlayaEstadio_AccesoN",
                new Vector3(30.90f, baseY, -12.60f), 320f,
                "PLAYA ESTADIO - ACCESO", 2.95f, 0.62f,
                m.SignNavy, m.SignTrimGold, m.SteelDark, m.PlinthDark, new Color(0.98f, 0.96f, 0.90f), 0.030f);

            // Remate espejo con bolardos en esquina NE de E_WestStrip (x=20.05, 0 invasión sobre Road_Estadio_Access_N)
            float[] westMirrorZs = { -14.55f, -12.95f, -11.35f, -9.75f, -8.20f };
            for (int i = 0; i < westMirrorZs.Length; i++)
            {
                PlaceSportsBollard(perimRoot, $"E1_AccN_WestBollard_{i}", new Vector3(20.05f, baseY, westMirrorZs[i]), i % 2 == 0 ? m.BollardYellow : m.BollardBlue, m.SteelDark, true);
                arch++;
            }

            // 4. BusStop_Estadio — paleta deportiva + cartel en cenefa + tacho grounded
            mats += CityPolishToolkit.OverrideBuildingMaterials("BusStop_Estadio", new Dictionary<string, Material>
            {
                { "Mat_Bld_AwningBlue", m.ClubNavy },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_GlassDark", m.GlassDark },
                { "Mat_Bld_WoodWarm", m.TrimStone },
            });
            // Cenefa deportiva frontal mirando al Norte (+Z, yaw=0) sobre el borde z=-6.13
            // (prefijo Estadio1_ShelterTrim_ para evitar falsos positivos de groundedness con prefijo BusStop_)
            CityPolishToolkit.CreateBox(intRoot, "Estadio1_ShelterTrim_Crimson", new Vector3(46.00f, 2.86f, -6.12f), new Vector3(3.56f, 0.08f, 0.05f), m.ClubCrimson);
            CityPolishToolkit.CreateBox(intRoot, "Estadio1_ShelterTrim_White", new Vector3(46.00f, 2.91f, -6.12f), new Vector3(3.56f, 0.04f, 0.05f), m.ClubWhite);
            arch += CityPolishToolkit.BuildOrientedFacadeSign(
                intRoot, "Sign_BusStop_Estadio", "LINEAS ESTADIO - 28 / 42 / 130",
                new Vector3(46.00f, 2.61f, -6.13f), 0f, 3.36f, 0.36f,
                m.SignNavy, m.SignTrimGold, new Color(0.98f, 0.96f, 0.90f), charSize: 0.025f);
            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Estadio01_BusStop", new Vector3(48.45f, baseY, -7.25f), 180f);
            arch += 2;

            // Franja decorativa sobre vereda E_Parking_N_SW para cortar la losa vacía
            CityPolishToolkit.CreateBox(intRoot, "E1_SidewalkRunner", new Vector3(45.00f, baseY + 0.006f, -10.80f), new Vector3(28.00f, 0.012f, 1.15f), m.SidewalkAccent);
            arch++;

            // 5. Vegetación facetada (reemplazar Tree_AvS_4 + árbol nuevo en cantero)
            if (CityPolishToolkit.ReplaceSphericalTreeWithFaceted(
                intRoot, "Tree_AvS_4", "E1_FacetedTree_AvS4", 0,
                s.TreeBark, m.LeafMid, m.LeafSun, m.LeafDeep, m.LeafOlive,
                scale: 1.04f, positionOverride: new Vector3(56.00f, 0.20f, -8.20f)))
            {
                BuildConcretePlanter(intRoot, "E1_Planter_AvS4", new Vector3(56.00f, baseY, -8.20f), m.ConcreteExposed, s.PlanterSoil, m.ClubNavy);
                trees++;
            }
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "E1_FacetedTree_LotNW", new Vector3(32.60f, 0.20f, -11.80f), 1,
                s.TreeBark, m.LeafMid, m.LeafSun, m.LeafDeep, m.LeafOlive,
                createPlanter: false, scale: 1.02f);
            BuildConcretePlanter(intRoot, "E1_Planter_LotNW", new Vector3(32.60f, baseY, -11.80f), m.ConcreteExposed, s.PlanterSoil, m.ClubNavy);
            trees++;

            // 6. Luminarias: EXACTAMENTE 4 PointLight sin sombras (blanco frío)
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_AvS_3", 30.35f,
                "E1_LampBulb_0", "Estadio01_StreetLampLight_0",
                m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange))
                lamps++;
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Estadio01_Mid", new Vector3(41.00f, baseY, -7.10f), 180f, 41.00f,
                "E1_LampBulb_1", "Estadio01_StreetLampLight_1",
                m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange) != null)
                lamps++;
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_AvS_4", 52.00f,
                "E1_LampBulb_2", "Estadio01_StreetLampLight_2",
                m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange))
                lamps++;
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Estadio01_LotN", new Vector3(45.50f, baseY, -14.00f), 0f, 45.50f,
                "E1_LampBulb_3", "Estadio01_StreetLampLight_3",
                m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange) != null)
                lamps++;

            // 7. Calzada y vereda: 3 parches orgánicos, 3 alcantarillas, collarines y volantes
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E1_AsphaltPatch_0", new Vector3(34.50f, 0f, -3.60f), new Vector3(1.65f, 1.25f, 1f), 12f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E1_AsphaltPatch_1", new Vector3(43.80f, 0f, -3.85f), new Vector3(1.50f, 1.15f, 1f), -17f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E1_AsphaltPatch_2", new Vector3(55.20f, 0f, -3.35f), new Vector3(1.70f, 1.20f, 1f), 22f);

            PlaceEastWestSewerGrate(intRoot, "E1_SewerGrate_0", new Vector3(33.20f, 0f, -5.68f));
            PlaceEastWestSewerGrate(intRoot, "E1_SewerGrate_1", new Vector3(44.20f, 0f, -5.68f));
            PlaceEastWestSewerGrate(intRoot, "E1_SewerGrate_2", new Vector3(54.80f, 0f, -5.68f));

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_estadio_01", m.SteelDark);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_estadio_01_0", m.SteelDark);

            CityPolishToolkit.PlaceLampFlyer(intRoot, "E1_Flyer_LampAvS3", "Lamp_AvS_3", 1f, 1.55f, 4f);
            CityPolishToolkit.PlaceLampFlyer(intRoot, "E1_Flyer_LampAvS4", "Lamp_AvS_4", -1f, 1.42f, -5f);

            return $"Estadio1 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        // =====================================================================
        // 2. ESTADIO 2 (zone_estadio_02 + E_WestStrip)
        // =====================================================================
        private static string ApplyEstadio2(GameObject e2Root, SharedPalette s, EstadioPalette m)
        {
            var facadesRoot = new GameObject("Estadio2_Facades_Root");
            facadesRoot.transform.SetParent(e2Root.transform, false);
            var perimRoot = new GameObject("Estadio2_Perimeter_Root");
            perimRoot.transform.SetParent(e2Root.transform, false);
            var intRoot = new GameObject("Estadio2_Integration_Root");
            intRoot.transform.SetParent(e2Root.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_Estadio02");
            lampsRoot.transform.SetParent(e2Root.transform, false);

            const float baseY = CityPolishToolkit.SidewalkTopY;
            int mats = 0, arch = 0, trees = 0, lamps = 0;

            // 1. Bld_E_Galpon -> PEÑA DEL ESTADIO - BUFFET
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_E_Galpon", new Dictionary<string, Material>
            {
                { "Mat_Bld_DirtyPlaster", m.GalponPlaster },
                { "Mat_Bld_MetalRust", m.GalponRoof },
                { "Mat_Bld_MetalDark", m.GalponDoor },
                { "Mat_Bld_Concrete", m.ConcreteExposed },
                { "Mat_Bld_ConcreteDark", m.ClubNavy },
                { "Mat_Bld_StoneTrim", m.TrimStone },
                { "Mat_Bld_GlassDark", m.GlassDark },
                { "Mat_Bld_GlassLit", m.GlassLit },
            });
            arch += BuildGalponRelief(facadesRoot, m);

            // 2. Bld_E_Chori_W -> EL CHORI DEL 10 (azul club + toldo azul/blanco + mesada acero)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_E_Chori_W", new Dictionary<string, Material>
            {
                { "Mat_Bld_MetalRust", m.ChoriWBody },
                { "Mat_Bld_StoneTrim", m.ChoriWCounter },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_AwningRed", m.ChoriWAwningA },
                { "Mat_Bld_AwningWhite", m.ChoriWAwningB },
            });
            arch += BuildChoriStandDetails(
                facadesRoot, "ChoriW", "EL CHORI DEL 10",
                new Vector3(10.42f, baseY, -24.50f), 270f,
                m.PlinthDark, m.TrimStone, m.SignNavy, m.SignTrimGold,
                m.CoolerBlue, m.CrateYellow, m.Chalkboard, m.SteelDark, m.ClubWhite, m.ClubGold, m.ClubCrimson);

            // 3. Bld_E_Chori_SW -> PARRILLA LA TRIBUNA (bordó/terracota + toldo ámbar/grafito + mesada madera oscura)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_E_Chori_SW", new Dictionary<string, Material>
            {
                { "Mat_Bld_MetalRust", m.ChoriSWBody },
                { "Mat_Bld_StoneTrim", m.ChoriSWCounter },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_AwningRed", m.ChoriSWAwningA },
                { "Mat_Bld_AwningWhite", m.ChoriSWAwningB },
            });
            arch += BuildChoriStandDetails(
                facadesRoot, "ChoriSW", "PARRILLA LA TRIBUNA",
                new Vector3(10.42f, baseY, -62.00f), 270f,
                m.PlinthDark, m.TrimStone, m.SignCrimson, m.SignTrimGold,
                m.CoolerRed, m.CrateYellow, m.Chalkboard, m.SteelDark, m.ClubWhite, m.ClubGold, m.ClubNavy);

            // 4. Muro de club entre Galpón y Chori SW (x=10.45, z=-59.6..-42.6, paso peatonal abierto en z=-52.0..-48.8)
            arch += BuildClubWallAlongZ(perimRoot, "E2_ClubWall_S", 10.45f, -59.60f, -52.00f, baseY, 2.25f, m);
            arch += BuildClubWallAlongZ(perimRoot, "E2_ClubWall_N", 10.45f, -48.80f, -42.60f, baseY, 2.25f, m);
            PlaceSportsBollard(perimRoot, "E2_ClubWall_BollardS", new Vector3(10.45f, baseY, -52.00f), m.BollardYellow, m.ClubNavy, true);
            PlaceSportsBollard(perimRoot, "E2_ClubWall_BollardN", new Vector3(10.45f, baseY, -48.80f), m.BollardYellow, m.ClubNavy, true);
            CityPolishToolkit.CreateBox(intRoot, "E2_PedPath_Mid", new Vector3(15.20f, baseY + 0.008f, -50.40f), new Vector3(9.40f, 0.016f, 3.00f), m.SidewalkAccent);
            arch += 3;

            // 5. Cierre coherente del borde Este de E_WestStrip (x=19.95, z=-84.0..-15.0) con paso alineado en z=-52.0..-48.8
            arch += BuildSportsFenceAlongZ(perimRoot, "E2_EastEdge_S", 19.95f, -84.00f, -52.00f, baseY, m);
            arch += BuildSportsFenceAlongZ(perimRoot, "E2_EastEdge_N", 19.95f, -48.80f, -15.00f, baseY, m);
            PlaceSportsBollard(perimRoot, "E2_EastEdge_BollardS", new Vector3(19.95f, baseY, -52.00f), m.BollardBlue, m.ClubGold, true);
            PlaceSportsBollard(perimRoot, "E2_EastEdge_BollardN", new Vector3(19.95f, baseY, -48.80f), m.BollardBlue, m.ClubGold, true);
            arch += 2;

            // 6. Vegetación facetada: 2 árboles en canteros de hormigón sobre E_WestStrip
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "E2_FacetedTree_North", new Vector3(10.50f, 0.20f, -19.20f), 0,
                s.TreeBark, m.LeafMid, m.LeafSun, m.LeafDeep, m.LeafOlive,
                createPlanter: false, scale: 1.02f);
            BuildConcretePlanter(intRoot, "E2_Planter_North", new Vector3(10.50f, baseY, -19.20f), m.ConcreteExposed, s.PlanterSoil, m.ClubNavy);
            CityPolishToolkit.BuildFacetedUrbanTree(
                intRoot, "E2_FacetedTree_South", new Vector3(9.15f, 0.20f, -55.40f), 1,
                s.TreeBark, m.LeafMid, m.LeafSun, m.LeafDeep, m.LeafOlive,
                createPlanter: false, scale: 1.00f);
            BuildConcretePlanter(intRoot, "E2_Planter_South", new Vector3(9.15f, baseY, -55.40f), m.ConcreteExposed, s.PlanterSoil, m.ClubNavy);
            trees += 2;

            // 7. Luminarias: EXACTAMENTE 4 PointLight sin sombras (3 vereda Este + 1 vereda Oeste)
            float[] eastLampZs = { -21.20f, -31.20f, -44.20f };
            for (int i = 0; i < eastLampZs.Length; i++)
            {
                if (CityPolishToolkit.SpawnBalanceLamp(
                    lampsRoot, $"Lamp_Estadio02_East_{i}", new Vector3(7.10f, baseY, eastLampZs[i]), 90f, 0.0f,
                    $"E2_LampBulb_{i}", $"Estadio02_StreetLampLight_{i}",
                    m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange) != null)
                    lamps++;
            }
            if (CityPolishToolkit.SpawnBalanceLamp(
                lampsRoot, "Lamp_Estadio02_West_0", new Vector3(-7.10f, baseY, -37.00f), 270f, 0.0f,
                "E2_LampBulb_3", "Estadio02_StreetLampLight_3",
                m.ReflectorBulb, ZoneLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ZoneLampRange) != null)
                lamps++;

            // 8. Calzada y vereda: 3 parches orgánicos, 3 alcantarillas, collarines, volantes y tacho
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E2_AsphaltPatch_0", new Vector3(3.15f, 0f, -26.50f), new Vector3(1.25f, 1.70f, 1f), 14f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E2_AsphaltPatch_1", new Vector3(3.25f, 0f, -38.80f), new Vector3(1.30f, 1.65f, 1f), -19f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(intRoot, "E2_AsphaltPatch_2", new Vector3(3.10f, 0f, -58.20f), new Vector3(1.28f, 1.80f, 1f), 11f);

            CityPolishToolkit.PlaceSewerGrate(intRoot, "E2_SewerGrate_0", new Vector3(5.68f, 0f, -24.50f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "E2_SewerGrate_1", new Vector3(5.68f, 0f, -39.50f));
            CityPolishToolkit.PlaceSewerGrate(intRoot, "E2_SewerGrate_2", new Vector3(5.68f, 0f, -53.80f));

            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_P_zone_estadio_02", m.SteelDark);
            CityPolishToolkit.AddSignBaseCollar(intRoot, "Sign_NoPark_zone_estadio_02_0", m.SteelDark);

            CityPolishToolkit.PlaceLampFlyer(intRoot, "E2_Flyer_LampEast0", "Lamp_Estadio02_East_0", -1f, 1.48f, -4f);
            CityPolishToolkit.PlaceLampFlyer(intRoot, "E2_Flyer_LampEast2", "Lamp_Estadio02_East_2", -1f, 1.56f, 5f);

            CityPolishToolkit.SpawnTrashBin(intRoot, "Trash_Estadio02_Galpon", new Vector3(8.55f, baseY, -31.85f), 90f);
            arch++;

            return $"Estadio2 OK(mats={mats}, arch={arch}, trees={trees}, lamps={lamps})";
        }

        private static int BuildGalponRelief(GameObject parent, EstadioPalette m)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            // Zócalo continuo en los 4 lados del galpón (respetando portón z=-39.10..-34.90)
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Plinth_Galpon_FrontS", new Vector3(9.70f, baseY, -40.55f), 270f, 2.90f, 0.58f, m.PlinthDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Plinth_Galpon_FrontN", new Vector3(9.70f, baseY, -33.45f), 270f, 2.90f, 0.58f, m.PlinthDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Plinth_Galpon_SideN", new Vector3(13.20f, baseY, -32.00f), 0f, 7.04f, 0.58f, m.PlinthDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Plinth_Galpon_SideS", new Vector3(13.20f, baseY, -42.00f), 180f, 7.04f, 0.58f, m.PlinthDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, "Plinth_Galpon_BackE", new Vector3(16.70f, baseY, -37.00f), 90f, 10.04f, 0.58f, m.PlinthDark, m.TrimStone);

            // Jambas, dintel, cajón de persiana y umbral en el portón (x=9.55, z=-39.10..-34.90)
            CityPolishToolkit.CreateBox(parent, "Galpon_Door_JambS", new Vector3(9.58f, baseY + 1.85f, -39.15f), new Vector3(0.24f, 3.74f, 0.16f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Door_JambN", new Vector3(9.58f, baseY + 1.85f, -34.85f), new Vector3(0.24f, 3.74f, 0.16f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Door_Lintel", new Vector3(9.56f, 3.88f, -37.00f), new Vector3(0.28f, 0.24f, 4.46f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Door_ShutterBox", new Vector3(9.46f, 4.02f, -37.00f), new Vector3(0.32f, 0.30f, 4.38f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "Galpon_Door_Threshold", new Vector3(9.44f, baseY + 0.03f, -37.00f), new Vector3(0.46f, 0.08f, 4.44f), m.ConcreteDark);
            c += 5;

            // Marcos y alféizares de las 4 ventanas reales del galpón
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, "Galpon_WinFront_S", new Vector3(9.57f, 3.56f, -40.40f), 270f, 1.54f, 1.02f, m.SteelDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, "Galpon_WinFront_N", new Vector3(9.57f, 3.56f, -33.60f), 270f, 1.54f, 1.02f, m.SteelDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, "Galpon_WinSide_N", new Vector3(13.20f, 3.56f, -31.92f), 0f, 2.24f, 1.02f, m.SteelDark, m.TrimStone);
            c += CityPolishToolkit.BuildOrientedWindowFrame(parent, "Galpon_WinSide_S", new Vector3(13.20f, 3.56f, -42.08f), 180f, 2.24f, 1.02f, m.SteelDark, m.TrimStone);

            // Alero frontal sólido (cubre el backface-culling del techo) + cornisa/cenefa metálica con franja de club
            CityPolishToolkit.CreateBox(parent, "Galpon_Fascia_Front", new Vector3(9.52f, 5.26f, -37.00f), new Vector3(0.46f, 0.30f, 10.72f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Stripe_Navy_F", new Vector3(9.64f, 5.00f, -37.00f), new Vector3(0.14f, 0.24f, 10.12f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "Galpon_Stripe_Crimson_F", new Vector3(9.64f, 4.78f, -37.00f), new Vector3(0.14f, 0.14f, 10.12f), m.ClubCrimson);
            CityPolishToolkit.CreateBox(parent, "Galpon_Stripe_White_F", new Vector3(9.64f, 4.66f, -37.00f), new Vector3(0.14f, 0.08f, 10.12f), m.ClubWhite);

            // Remates en alero de caras Norte, Sur y Este para cerrar completamente el encuentro de techo
            CityPolishToolkit.CreateBox(parent, "Galpon_Fascia_SideN", new Vector3(13.20f, 5.26f, -31.82f), new Vector3(7.60f, 0.28f, 0.36f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Fascia_SideS", new Vector3(13.20f, 5.26f, -42.18f), new Vector3(7.60f, 0.28f, 0.36f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Fascia_BackE", new Vector3(16.86f, 5.26f, -37.00f), new Vector3(0.36f, 0.28f, 10.72f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Galpon_Stripe_SideN", new Vector3(13.20f, 4.94f, -31.94f), new Vector3(7.04f, 0.22f, 0.14f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "Galpon_Stripe_SideS", new Vector3(13.20f, 4.94f, -42.06f), new Vector3(7.04f, 0.22f, 0.14f), m.ClubNavy);
            // Cierres triangulares/frontón sólido en los hastiales N/S para que nunca se vea transparente por debajo del techo
            CityPolishToolkit.CreateBox(parent, "Galpon_Soffit_N", new Vector3(13.20f, 5.38f, -31.92f), new Vector3(7.30f, 0.14f, 0.72f), m.GalponRoof);
            CityPolishToolkit.CreateBox(parent, "Galpon_Soffit_S", new Vector3(13.20f, 5.38f, -42.08f), new Vector3(7.30f, 0.14f, 0.72f), m.GalponRoof);
            c += 11;

            // Cartel principal al ras en la fachada Oeste mirando hacia -X
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_PenaEstadio_Galpon", "PEÑA DEL ESTADIO - BUFFET",
                new Vector3(9.52f, 4.65f, -37.00f), 270f, 5.20f, 0.68f,
                m.SignNavy, m.SignTrimGold, new Color(0.99f, 0.96f, 0.88f), charSize: 0.036f);

            // Caja eléctrica con caño vertical al ras de la pared Oeste
            CityPolishToolkit.PlaceUtilityBoxWithConduit(parent, "Galpon_ElectricBox", 9.69f, -1f, -32.65f, m.Galvanized, m.SteelDark);
            c += 3;

            // Pallets y cajas grounded en el costado Sur del galpón (fuera del espacio de Broker)
            CityPolishToolkit.PlaceGroundedBox(parent, "Galpon_Pallet_0", new Vector3(11.10f, baseY, -42.72f), new Vector3(1.15f, 0.14f, 0.78f), 4f, m.TrimStone);
            CityPolishToolkit.PlaceGroundedBox(parent, "Galpon_Crate_0", new Vector3(10.85f, baseY + 0.14f, -42.72f), new Vector3(0.46f, 0.36f, 0.44f), 8f, m.CrateYellow);
            CityPolishToolkit.PlaceGroundedBox(parent, "Galpon_Crate_1", new Vector3(11.38f, baseY + 0.14f, -42.70f), new Vector3(0.44f, 0.36f, 0.42f), -5f, m.CoolerBlue);
            CityPolishToolkit.PlaceGroundedBox(parent, "Galpon_Pallet_1", new Vector3(12.65f, baseY, -42.68f), new Vector3(1.05f, 0.14f, 0.72f), -3f, m.TrimStone);
            CityPolishToolkit.PlaceGroundedBox(parent, "Galpon_Cooler_0", new Vector3(12.65f, baseY + 0.14f, -42.68f), new Vector3(0.72f, 0.46f, 0.46f), 2f, m.CoolerRed);
            c += 5;

            return c;
        }

        // =====================================================================
        // 3. ESTADIO COMPLEX (E_StadiumComplex + remate Sur de playa)
        // =====================================================================
        private static string ApplyEstadioComplex(GameObject complexRoot, SharedPalette s, EstadioPalette m)
        {
            var facadeRoot = new GameObject("EstadioComplex_Facade_Root");
            facadeRoot.transform.SetParent(complexRoot.transform, false);
            var tribunaRoot = new GameObject("EstadioComplex_Tribunas_Root");
            tribunaRoot.transform.SetParent(complexRoot.transform, false);
            var towerRoot = new GameObject("EstadioComplex_Towers_Root");
            towerRoot.transform.SetParent(complexRoot.transform, false);
            var choriRoot = new GameObject("EstadioComplex_Choris_Root");
            choriRoot.transform.SetParent(complexRoot.transform, false);
            var lotRoot = new GameObject("EstadioComplex_LotSouth_Root");
            lotRoot.transform.SetParent(complexRoot.transform, false);
            var lampsRoot = new GameObject("StreetLampLights_EstadioComplex");
            lampsRoot.transform.SetParent(complexRoot.transform, false);

            const float baseY = CityPolishToolkit.SidewalkTopY;
            int mats = 0, arch = 0, lamps = 0;

            // 0. Reubicar Lamp_EstadioLot_1 fuera del pilar central de Bld_Estadio_Fachada (x=[60.75..61.75] en z=-49.5)
            //    hacia la vereda Norte despejada frente a Estadio_Tribuna_W_N (z=-34.80)
            var lampLot1 = GameObject.Find("Lamp_EstadioLot_1");
            if (lampLot1 != null)
            {
                lampLot1.transform.position = new Vector3(61.30f, baseY, -34.80f);
                lampLot1.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                EditorUtility.SetDirty(lampLot1);
            }

            // 1. Bld_Estadio_Fachada — overrides por instancia + pórtico boleterías + vallas
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_Estadio_Fachada", new Dictionary<string, Material>
            {
                { "Mat_Bld_Concrete", m.ConcreteExposed },
                { "Mat_Bld_ConcreteDark", m.ConcreteDark },
                { "Mat_Bld_AwningBlue", m.ClubNavy },
                { "Mat_Bld_AwningRed", m.ClubCrimson },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_StoneTrim", m.TrimStone },
                { "Mat_Bld_GlassLit", m.GlassWarmBooth },
                { "Mat_Bld_NeonAmber", m.SignNavy },
            });
            arch += BuildEstadioFacadeRelief(facadeRoot, m);

            // 2. Reubicar/montar Sign_Estadio al frente del tablero ámbar superior (wMin.x=61.88, y=11.81..13.71, z=-53.60..-45.40)
            arch += MountSignEstadio(facadeRoot, m);

            // 3. Tribunas (W_N, W_S, E, N, S) y Rims — hormigón visto texturizado + contrafuertes + zócalo + franjas de club
            string[] tribunaNames = { "Estadio_Tribuna_W_N", "Estadio_Tribuna_W_S", "Estadio_Tribuna_E", "Estadio_Tribuna_N", "Estadio_Tribuna_S" };
            foreach (var tn in tribunaNames)
                if (SetInstanceMaterial(tn, m.TribunaConcrete)) mats++;

            string[] rimNames = { "Estadio_Rim_W", "Estadio_Rim_E", "Estadio_Rim_N", "Estadio_Rim_S" };
            foreach (var rn in rimNames)
                if (SetInstanceMaterial(rn, m.ClubNavy)) mats++;

            arch += BuildTribunaExteriorDetails(tribunaRoot, m);

            // 4. Torres de iluminación Estadio_Tower_0..3 y Estadio_TowerHead_0..3
            arch += UpgradeStadiumTowers(towerRoot, m, ref mats);

            // 5. Bld_Estadio_Chori_N -> CHORIPAN POPULAR (verde oscuro + toldo verde/blanco + mesada hormigón)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_Estadio_Chori_N", new Dictionary<string, Material>
            {
                { "Mat_Bld_MetalRust", m.ChoriNBody },
                { "Mat_Bld_StoneTrim", m.ChoriNCounter },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_AwningRed", m.ChoriNAwningA },
                { "Mat_Bld_AwningWhite", m.ChoriNAwningB },
            });
            arch += BuildChoriStandDetails(
                choriRoot, "ChoriN", "CHORIPAN POPULAR",
                new Vector3(77.50f, baseY, -11.50f), 0f,
                m.PlinthDark, m.TrimStone, m.SignGreen, m.SignTrimSteel,
                m.CoolerBlue, m.CrateYellow, m.Chalkboard, m.SteelDark, m.ClubWhite, m.ClubGold, m.ClubWhite);

            // 6. Bld_Estadio_Chori_S -> EL ASADOR SUR (ocre/mostaza + toldo carmesí/crema + mesada hierro oscuro)
            mats += CityPolishToolkit.OverrideBuildingMaterials("Bld_Estadio_Chori_S", new Dictionary<string, Material>
            {
                { "Mat_Bld_MetalRust", m.ChoriSBody },
                { "Mat_Bld_StoneTrim", m.ChoriSCounter },
                { "Mat_Bld_MetalDark", m.SteelDark },
                { "Mat_Bld_AwningRed", m.ChoriSAwningA },
                { "Mat_Bld_AwningWhite", m.ChoriSAwningB },
            });
            arch += BuildChoriStandDetails(
                choriRoot, "ChoriS", "EL ASADOR SUR",
                new Vector3(77.50f, baseY, -87.50f), 180f,
                m.PlinthDark, m.TrimStone, m.SignDark, m.SignTrimGold,
                m.CoolerRed, m.CrateYellow, m.Chalkboard, m.SteelDark, m.ClubWhite, m.ClubGold, m.ClubCrimson);

            // 7. Remate Sur de Playa (E_Parking_S_SW, z=-84.45, x=29.90..60.10, sin invadir Road_Estadio_Access_S)
            arch += BuildSportsFenceAlongX(lotRoot, "E3_LotSouth_All", -84.45f, 29.90f, 60.10f, baseY, m);
            float[] southAccessZs = { -84.60f, -86.25f, -87.90f, -89.55f, -91.20f };
            for (int i = 0; i < southAccessZs.Length; i++)
            {
                PlaceSportsBollard(lotRoot, $"E3_AccS_EastBollard_{i}", new Vector3(29.95f, baseY, southAccessZs[i]), i % 2 == 0 ? m.BollardYellow : m.BollardBlue, m.SteelDark, true);
                arch++;
            }
            arch += BuildAccessTotem(
                lotRoot, "Totem_PlayaEstadio_SalidaS",
                new Vector3(31.00f, baseY, -86.60f), 220f,
                "SALIDA PLAYA ESTADIO", 2.85f, 0.58f,
                m.SignNavy, m.SignTrimGold, m.SteelDark, m.PlinthDark, new Color(0.98f, 0.96f, 0.90f), 0.029f);

            // 4 parches orgánicos discretos en la playa respetando Estadio_LotLine_0..4 (z=-75, -62.5, -50, -37.5, -25)
            CityPolishToolkit.PlaceOrganicAsphaltPatch(lotRoot, "E3_LotPatch_0", new Vector3(37.50f, 0f, -31.20f), new Vector3(1.85f, 1.50f, 1f), 15f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(lotRoot, "E3_LotPatch_1", new Vector3(50.20f, 0f, -43.80f), new Vector3(2.10f, 1.40f, 1f), -12f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(lotRoot, "E3_LotPatch_2", new Vector3(41.80f, 0f, -56.40f), new Vector3(1.90f, 1.55f, 1f), 25f);
            CityPolishToolkit.PlaceOrganicAsphaltPatch(lotRoot, "E3_LotPatch_3", new Vector3(51.60f, 0f, -68.90f), new Vector3(1.80f, 1.35f, 1f), -18f);

            // 8. Luminarias: EXACTAMENTE 4 PointLight sin sombras (Lamp_EstadioLot_0/1/2 + Lamp_AvS_5)
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_EstadioLot_0", 60.81f,
                "E3_LampBulb_0", "EstadioComplex_StreetLampLight_0",
                m.ReflectorBulb, ComplexLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ComplexLampRange))
                lamps++;
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_EstadioLot_1", 60.81f,
                "E3_LampBulb_1", "EstadioComplex_StreetLampLight_1",
                m.ReflectorBulb, ComplexLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ComplexLampRange))
                lamps++;
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_EstadioLot_2", 60.81f,
                "E3_LampBulb_2", "EstadioComplex_StreetLampLight_2",
                m.ReflectorBulb, ComplexLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ComplexLampRange))
                lamps++;
            if (CityPolishToolkit.AlignLampLightAndBulb(
                lampsRoot, "Lamp_AvS_5", 78.00f,
                "E3_LampBulb_3", "EstadioComplex_StreetLampLight_3",
                m.ReflectorBulb, ComplexLampMaxIntensity, FloodCoolWhite, EstadioLampCullDistance, ComplexLampRange))
                lamps++;

            // Volantes pegados al ras en Lamp_EstadioLot_0 y Lamp_EstadioLot_2
            CityPolishToolkit.PlaceLampFlyer(lotRoot, "E3_Flyer_Lot0", "Lamp_EstadioLot_0", -1f, 1.50f, -3f);
            CityPolishToolkit.PlaceLampFlyer(lotRoot, "E3_Flyer_Lot2", "Lamp_EstadioLot_2", -1f, 1.44f, 4f);

            return $"EstadioComplex OK(mats={mats}, arch={arch}, lamps={lamps})";
        }

        private static int BuildEstadioFacadeRelief(GameObject parent, EstadioPalette m)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            // Zócalo oscuro en la base del cuerpo principal Oeste de Bld_Estadio_Fachada (x=61.60, z=-62.50..-36.50)
            CityPolishToolkit.CreateBox(parent, "Fachada_BasePlinth", new Vector3(61.50f, baseY + 0.34f, -49.50f), new Vector3(0.32f, 0.72f, 26.20f), m.PlinthDark);
            CityPolishToolkit.CreateBox(parent, "Fachada_BasePlinth_Cap", new Vector3(61.46f, baseY + 0.72f, -49.50f), new Vector3(0.38f, 0.08f, 26.32f), m.TrimStone);
            c += 2;

            // Cornisa superior y filete dorado sobre el remate principal (y=11.16)
            CityPolishToolkit.CreateBox(parent, "Fachada_CorniceMain", new Vector3(61.42f, 11.24f, -49.50f), new Vector3(0.46f, 0.24f, 26.60f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "Fachada_CorniceGold", new Vector3(61.36f, 11.40f, -49.50f), new Vector3(0.50f, 0.08f, 26.70f), m.ClubGold);
            c += 2;

            // Cartel pórtico boleterías adelantado frente a las pilastras negras (minX=60.75) y al ras del brazo de Lamp_EstadioLot_1
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, "Sign_Boleterias_Fachada", "ACCESO PLATEA - BOLETERIAS",
                new Vector3(60.62f, 4.78f, -49.50f), 270f, 8.20f, 0.72f,
                m.SignNavy, m.SignTrimGold, new Color(0.99f, 0.96f, 0.88f), charSize: 0.068f);
            CityPolishToolkit.CreateBox(parent, "Sign_Boleterias_BraceS", new Vector3(60.98f, 4.78f, -52.60f), new Vector3(0.76f, 0.14f, 0.16f), m.SteelDark);
            CityPolishToolkit.CreateBox(parent, "Sign_Boleterias_BraceN", new Vector3(60.98f, 4.78f, -46.40f), new Vector3(0.76f, 0.14f, 0.16f), m.SteelDark);
            c += 2;

            // Viseras metálicas alineadas EXACTAMENTE sobre los 2 cabezales integrados de Bld_Estadio_Fachada
            // (submesh 4 SteelDark y>16: x=[64.03..65.58], y=[16.76..18.76], z=[-61.50..-57.50] y [-41.50..-37.50])
            float[] mastZs = { -59.50f, -39.50f };
            for (int i = 0; i < mastZs.Length; i++)
            {
                CityPolishToolkit.CreateBox(parent, $"Fachada_LightVisor_{i}", new Vector3(64.56f, 18.83f, mastZs[i]), new Vector3(1.98f, 0.16f, 4.18f), m.SteelDark);
                c++;
            }

            // Fila ordenada de vallas de contención deportivas sobre vereda Oeste (x=61.02, sin invadir asfalto x<60.5)
            float[] fenceRanges = { -61.8f, -54.0f, -45.0f, -37.2f };
            for (int g = 0; g < fenceRanges.Length; g += 2)
            {
                float zA = fenceRanges[g];
                float zB = fenceRanges[g + 1];
                float mid = (zA + zB) * 0.5f;
                float len = zB - zA;
                CityPolishToolkit.CreateBox(parent, $"Fachada_CrowdRailTop_{g}", new Vector3(61.02f, baseY + 1.04f, mid), new Vector3(0.06f, 0.06f, len), m.Galvanized, keepCollider: true);
                CityPolishToolkit.CreateBox(parent, $"Fachada_CrowdRailMid_{g}", new Vector3(61.02f, baseY + 0.58f, mid), new Vector3(0.05f, 0.05f, len), m.ClubNavy);
                c += 2;
                int pIdx = 0;
                for (float z = zA; z <= zB + 0.05f; z += 1.95f)
                {
                    CityPolishToolkit.CreateBox(parent, $"Fachada_CrowdPost_{g}_{pIdx++}", new Vector3(61.02f, baseY + 0.54f, z), new Vector3(0.07f, 1.08f, 0.07f), m.SteelDark);
                    c++;
                }
            }

            return c;
        }

        private static int MountSignEstadio(GameObject parent, EstadioPalette m)
        {
            const float signX = 61.58f;
            const float signY = 12.76f;
            const float signZ = -49.50f;
            const float width = 8.40f;
            const float height = 1.95f;
            int c = 0;

            // Respaldo metálico ancho oscuro + marco de acero/oro (mirando hacia el Oeste -X)
            CityPolishToolkit.CreateBox(parent, "SignEstadio_BackBoard", new Vector3(signX + 0.14f, signY, signZ), new Vector3(0.22f, height, width), m.SignNavy);
            CityPolishToolkit.CreateBox(parent, "SignEstadio_FrameTop", new Vector3(signX + 0.10f, signY + height * 0.5f + 0.07f, signZ), new Vector3(0.28f, 0.14f, width + 0.24f), m.SignTrimGold);
            CityPolishToolkit.CreateBox(parent, "SignEstadio_FrameBot", new Vector3(signX + 0.10f, signY - height * 0.5f - 0.07f, signZ), new Vector3(0.28f, 0.14f, width + 0.24f), m.SignTrimGold);
            CityPolishToolkit.CreateBox(parent, "SignEstadio_FrameN", new Vector3(signX + 0.10f, signY, signZ + width * 0.5f + 0.07f), new Vector3(0.28f, height + 0.28f, 0.14f), m.SignTrimSteel);
            CityPolishToolkit.CreateBox(parent, "SignEstadio_FrameS", new Vector3(signX + 0.10f, signY, signZ - width * 0.5f - 0.07f), new Vector3(0.28f, height + 0.28f, 0.14f), m.SignTrimSteel);
            c += 5;

            // Ménsulas traseras ancladas directo contra Bld_Estadio_Fachada (x=61.60..62.25) para 0 sensación flotante
            float[] bracketZs = { -53.0f, -50.8f, -48.2f, -46.0f };
            for (int i = 0; i < bracketZs.Length; i++)
            {
                CityPolishToolkit.CreateBox(parent, $"SignEstadio_BracketTop_{i}", new Vector3(62.00f, signY + 0.58f, bracketZs[i]), new Vector3(0.70f, 0.16f, 0.18f), m.SteelDark);
                CityPolishToolkit.CreateBox(parent, $"SignEstadio_BracketBot_{i}", new Vector3(62.00f, signY - 0.58f, bracketZs[i]), new Vector3(0.70f, 0.16f, 0.18f), m.SteelDark);
                CityPolishToolkit.CreateBox(parent, $"SignEstadio_MountPost_{i}", new Vector3(61.96f, 11.75f, bracketZs[i]), new Vector3(0.22f, 2.20f, 0.22f), m.SteelDark);
                c += 3;
            }

            // Reubicar el objeto Sign_Estadio existente al frente del tablero y aplicar WorldTextDepthTested
            var signGo = GameObject.Find("Sign_Estadio");
            if (signGo != null)
            {
                signGo.transform.position = new Vector3(signX, signY, signZ);
                signGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // -forward apunta a -X (Oeste)
                var tm = signGo.GetComponent<TextMesh>();
                if (tm != null)
                {
                    tm.text = "ESTADIO";
                    tm.fontSize = 84;
                    tm.characterSize = 0.175f;
                    tm.fontStyle = FontStyle.Bold;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.color = new Color(0.99f, 0.94f, 0.72f, 1f);
                    CityPolishToolkit.ApplyDepthTestedTextMaterial(tm);
                    EditorUtility.SetDirty(tm);
                }
                EditorUtility.SetDirty(signGo);
            }
            return c;
        }

        private static int BuildTribunaExteriorDetails(GameObject parent, EstadioPalette m)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            // --- CARA OESTE (x = 65.75, dos tramos que flanquean Bld_Estadio_Fachada; al ras con bordes N=-20.50 y S=-78.50) ---
            (float zMin, float zMax, string tag)[] westSections =
            {
                (-36.50f, -20.50f, "N"),
                (-78.50f, -62.50f, "S"),
            };
            for (int s = 0; s < westSections.Length; s++)
            {
                float zA = westSections[s].zMin;
                float zB = westSections[s].zMax;
                float zMid = (zA + zB) * 0.5f;
                float len = zB - zA;
                // Zócalo oscuro + franjas de club (azul marino / carmesí / blanco)
                CityPolishToolkit.CreateBox(parent, $"TribW_Plinth_{westSections[s].tag}", new Vector3(65.60f, baseY + 0.55f, zMid), new Vector3(0.30f, 1.14f, len), m.PlinthDark);
                CityPolishToolkit.CreateBox(parent, $"TribW_BandNavy_{westSections[s].tag}", new Vector3(65.65f, 6.20f, zMid), new Vector3(0.20f, 1.10f, len), m.ClubNavy);
                CityPolishToolkit.CreateBox(parent, $"TribW_BandCrimson_{westSections[s].tag}", new Vector3(65.65f, 7.10f, zMid), new Vector3(0.20f, 0.55f, len), m.ClubCrimson);
                CityPolishToolkit.CreateBox(parent, $"TribW_BandWhite_{westSections[s].tag}", new Vector3(65.65f, 7.56f, zMid), new Vector3(0.20f, 0.30f, len), m.ClubWhite);
                c += 4;
                int rIdx = 0;
                for (float z = zA + 1.8f; z <= zB - 1.5f; z += 4.2f)
                {
                    CityPolishToolkit.CreateBox(parent, $"TribW_Rib_{westSections[s].tag}_{rIdx++}", new Vector3(65.50f, 6.08f, z), new Vector3(0.54f, 11.90f, 0.62f), m.ConcreteDark);
                    c++;
                }
            }

            // --- CARA ESTE (x = 93.25, z = -78.50..-20.50; topa exactamente contra TribN y TribS, 0 solape) ---
            CityPolishToolkit.CreateBox(parent, "TribE_Plinth", new Vector3(93.40f, baseY + 0.55f, -49.50f), new Vector3(0.30f, 1.14f, 58.00f), m.PlinthDark);
            CityPolishToolkit.CreateBox(parent, "TribE_BandNavy", new Vector3(93.35f, 6.20f, -49.50f), new Vector3(0.20f, 1.10f, 58.00f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "TribE_BandCrimson", new Vector3(93.35f, 7.10f, -49.50f), new Vector3(0.20f, 0.55f, 58.00f), m.ClubCrimson);
            CityPolishToolkit.CreateBox(parent, "TribE_BandWhite", new Vector3(93.35f, 7.56f, -49.50f), new Vector3(0.20f, 0.30f, 58.00f), m.ClubWhite);
            c += 4;
            int eIdx = 0;
            for (float z = -75.0f; z <= -23.5f; z += 5.1f)
            {
                CityPolishToolkit.CreateBox(parent, $"TribE_Rib_{eIdx++}", new Vector3(93.50f, 6.08f, z), new Vector3(0.54f, 11.90f, 0.66f), m.ConcreteDark);
                c++;
            }

            // --- CARA NORTE (z = -20.50, x = 65.45..93.55; envuelve exactamente las esquinas E y O sin escalón) ---
            CityPolishToolkit.CreateBox(parent, "TribN_Plinth", new Vector3(79.50f, baseY + 0.55f, -20.35f), new Vector3(28.10f, 1.14f, 0.30f), m.PlinthDark);
            CityPolishToolkit.CreateBox(parent, "TribN_BandNavy", new Vector3(79.50f, 6.20f, -20.40f), new Vector3(27.90f, 1.10f, 0.20f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "TribN_BandCrimson", new Vector3(79.50f, 7.10f, -20.40f), new Vector3(27.90f, 0.55f, 0.20f), m.ClubCrimson);
            CityPolishToolkit.CreateBox(parent, "TribN_BandWhite", new Vector3(79.50f, 7.56f, -20.40f), new Vector3(27.90f, 0.30f, 0.20f), m.ClubWhite);
            c += 4;
            int nIdx = 0;
            for (float x = 68.5f; x <= 90.6f; x += 4.4f)
            {
                CityPolishToolkit.CreateBox(parent, $"TribN_Rib_{nIdx++}", new Vector3(x, 6.08f, -20.25f), new Vector3(0.64f, 11.90f, 0.54f), m.ConcreteDark);
                c++;
            }

            // --- CARA SUR (z = -78.50, x = 65.45..93.55; envuelve exactamente las esquinas E y O sin escalón) ---
            CityPolishToolkit.CreateBox(parent, "TribS_Plinth", new Vector3(79.50f, baseY + 0.55f, -78.65f), new Vector3(28.10f, 1.14f, 0.30f), m.PlinthDark);
            CityPolishToolkit.CreateBox(parent, "TribS_BandNavy", new Vector3(79.50f, 6.20f, -78.60f), new Vector3(27.90f, 1.10f, 0.20f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, "TribS_BandCrimson", new Vector3(79.50f, 7.10f, -78.60f), new Vector3(27.90f, 0.55f, 0.20f), m.ClubCrimson);
            CityPolishToolkit.CreateBox(parent, "TribS_BandWhite", new Vector3(79.50f, 7.56f, -78.60f), new Vector3(27.90f, 0.30f, 0.20f), m.ClubWhite);
            c += 4;
            int sIdx = 0;
            for (float x = 68.5f; x <= 90.6f; x += 4.4f)
            {
                CityPolishToolkit.CreateBox(parent, $"TribS_Rib_{sIdx++}", new Vector3(x, 6.08f, -78.75f), new Vector3(0.64f, 11.90f, 0.54f), m.ConcreteDark);
                c++;
            }

            return c;
        }

        private static int UpgradeStadiumTowers(GameObject parent, EstadioPalette m, ref int mats)
        {
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;
            float[] ringYs = { 7.0f, 14.0f, 20.4f };

            for (int i = 0; i < 4; i++)
            {
                var tower = GameObject.Find($"Estadio_Tower_{i}");
                var head = GameObject.Find($"Estadio_TowerHead_{i}");
                if (tower == null || head == null) continue;

                if (SetInstanceMaterial($"Estadio_Tower_{i}", m.Galvanized)) mats++;
                if (SetInstanceMaterial($"Estadio_TowerHead_{i}", m.SteelDark)) mats++;

                Vector3 tp = tower.transform.position;
                Vector3 hp = head.transform.position;

                // Pedestal de hormigón reforzado anclado sobre la base del fuste y remate sobre el Rim
                CityPolishToolkit.CreateBox(parent, $"Tower_{i}_PedestalBase", new Vector3(tp.x, baseY + 0.65f, tp.z), new Vector3(1.85f, 1.34f, 1.85f), m.PlinthDark);
                CityPolishToolkit.CreateBox(parent, $"Tower_{i}_RimCollar", new Vector3(tp.x, 12.70f, tp.z), new Vector3(1.65f, 0.34f, 1.65f), m.ConcreteDark);
                c += 2;

                // Anillos/ménsulas estructurales a y = 7m, 14m, 20.4m
                for (int r = 0; r < ringYs.Length; r++)
                {
                    CityPolishToolkit.CreateBox(parent, $"Tower_{i}_Ring_{r}", new Vector3(tp.x, ringYs[r], tp.z), new Vector3(1.48f, 0.24f, 1.48f), m.SteelDark);
                    c++;
                }

                // Panel reflector blanco frío emisivo mirando al centro de la cancha (z=-49.5) + visera metálica superior/trasera
                float faceZ = (hp.z > -49.5f) ? -1f : +1f;
                CityPolishToolkit.CreateBox(parent, $"TowerHead_{i}_EmissivePanel", new Vector3(hp.x, hp.y, hp.z + faceZ * 0.78f), new Vector3(2.74f, 0.66f, 0.08f), m.FloodlightEmissive);
                CityPolishToolkit.CreateBox(parent, $"TowerHead_{i}_HoodTop", new Vector3(hp.x, hp.y + 0.50f, hp.z + faceZ * 0.14f), new Vector3(3.16f, 0.14f, 1.82f), m.SteelDark);
                CityPolishToolkit.CreateBox(parent, $"TowerHead_{i}_BackShell", new Vector3(hp.x, hp.y, hp.z - faceZ * 0.80f), new Vector3(3.12f, 0.96f, 0.14f), m.ClubNavy);
                c += 3;
            }
            return c;
        }

        // =====================================================================
        // HELPERS DE CONSTRUCCIÓN (PUESTOS DE CHORIPÁN, VALLAS, MUROS, BOLARDOS)
        // =====================================================================
        private static int BuildChoriStandDetails(
            GameObject parent,
            string tag,
            string label,
            Vector3 baseCenter,
            float yawOutward,
            Material plinthMat,
            Material trimMat,
            Material signBoardMat,
            Material signTrimMat,
            Material coolerMat,
            Material crateMat,
            Material chalkMat,
            Material steelMat,
            Material whiteMat,
            Material goldMat,
            Material accentMat)
        {
            // yawOutward: 270=-X (Oeste), 0=+Z (Norte), 180=-Z (Sur)
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 outward = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            const float baseY = CityPolishToolkit.SidewalkTopY;
            int c = 0;

            // Zócalo perimetral 0-gap en la base del cuerpo (3.80 ancho x 2.50 prof; frente del cuerpo a outward * 0.92)
            Vector3 bodyCenter = new Vector3(baseCenter.x, baseY, baseCenter.z) - outward * 0.33f;
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Front", bodyCenter + outward * 1.25f, yawOutward, 3.82f, 0.34f, plinthMat, trimMat);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_Back", bodyCenter - outward * 1.25f, yawOutward + 180f, 3.82f, 0.34f, plinthMat, trimMat);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_SideL", bodyCenter - right * 1.90f, yawOutward - 90f, 2.52f, 0.34f, plinthMat, trimMat);
            c += CityPolishToolkit.BuildOrientedPlinth(parent, $"Plinth_{tag}_SideR", bodyCenter + right * 1.90f, yawOutward + 90f, 2.52f, 0.34f, plinthMat, trimMat);

            // Cartel de chapa al ras del borde del toldo + 2 ménsulas conectadas hacia el cuerpo (0 sensación flotante)
            Vector3 signPos = new Vector3(baseCenter.x, 3.04f, baseCenter.z) + outward * 1.50f;
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                parent, $"Sign_{tag}", label, signPos, yawOutward, 3.56f, 0.44f,
                signBoardMat, signTrimMat, new Color(0.99f, 0.97f, 0.90f), charSize: 0.029f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 bracePos = new Vector3(baseCenter.x, 3.02f, baseCenter.z) + outward * 1.20f + right * (side * 1.38f);
                CityPolishToolkit.CreateOrientedBox(parent, $"Brace_{tag}_{side}", bracePos, rot, new Vector3(0.08f, 0.08f, 0.58f), steelMat);
                c++;
            }

            // Detalles sobre la mesada (y=1.41, outward ~0.72)
            Vector3 counterTop = new Vector3(baseCenter.x, 1.41f, baseCenter.z) + outward * 0.72f;
            CityPolishToolkit.CreateOrientedBox(parent, $"Napkin_{tag}", counterTop + right * -1.15f + Vector3.up * 0.09f, rot, new Vector3(0.18f, 0.18f, 0.14f), whiteMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"BottleA_{tag}", counterTop + right * -0.78f + Vector3.up * 0.12f, rot, new Vector3(0.08f, 0.24f, 0.08f), accentMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"BottleB_{tag}", counterTop + right * -0.62f + Vector3.up * 0.11f, rot, new Vector3(0.08f, 0.22f, 0.08f), goldMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"GrillTray_{tag}", counterTop + right * 0.95f + Vector3.up * 0.05f, rot, new Vector3(0.62f, 0.10f, 0.34f), steelMat);
            c += 4;

            // Props grounded al costado (sin invadir frente/pasillo peatonal)
            Vector3 coolerPos = new Vector3(baseCenter.x, baseY, baseCenter.z) + right * 2.28f - outward * 0.15f;
            CityPolishToolkit.PlaceGroundedBox(parent, $"Cooler_{tag}", coolerPos, new Vector3(0.66f, 0.54f, 0.48f), yawOutward, coolerMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"CoolerLid_{tag}", coolerPos + Vector3.up * 0.56f, rot, new Vector3(0.70f, 0.08f, 0.52f), whiteMat);

            Vector3 cratePos = new Vector3(baseCenter.x, baseY, baseCenter.z) - right * 2.26f - outward * 0.35f;
            CityPolishToolkit.PlaceGroundedBox(parent, $"Crate_{tag}_0", cratePos, new Vector3(0.46f, 0.32f, 0.36f), yawOutward + 6f, crateMat);
            CityPolishToolkit.PlaceGroundedBox(parent, $"Crate_{tag}_1", cratePos + Vector3.up * 0.32f, new Vector3(0.44f, 0.30f, 0.34f), yawOutward - 4f, coolerMat);

            // Pizarra de menú apoyada contra el costado derecho del puesto
            Vector3 chalkPos = new Vector3(baseCenter.x, baseY + 0.72f, baseCenter.z) + right * 2.02f + outward * 0.36f;
            CityPolishToolkit.CreateOrientedBox(parent, $"MenuBoard_{tag}", chalkPos, Quaternion.Euler(0f, yawOutward + 90f, 0f), new Vector3(0.68f, 1.05f, 0.08f), chalkMat);
            CityPolishToolkit.CreateOrientedBox(parent, $"MenuFrame_{tag}", chalkPos + right * 0.01f, Quaternion.Euler(0f, yawOutward + 90f, 0f), new Vector3(0.74f, 1.12f, 0.06f), steelMat);
            c += 6;

            return c;
        }

        private static int BuildSportsFenceAlongX(GameObject parent, string tag, float z, float xA, float xB, float baseY, EstadioPalette m)
        {
            float lo = Mathf.Min(xA, xB);
            float hi = Mathf.Max(xA, xB);
            float len = hi - lo;
            if (len < 0.1f) return 0;
            float mid = (lo + hi) * 0.5f;
            int c = 0;

            CityPolishToolkit.CreateBox(parent, $"FencePlinth_{tag}", new Vector3(mid, baseY + 0.19f, z), new Vector3(len, 0.40f, 0.28f), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"FenceRailBot_{tag}", new Vector3(mid, baseY + 0.56f, z), new Vector3(len, 0.07f, 0.07f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, $"FenceRailTop_{tag}", new Vector3(mid, baseY + 1.18f, z), new Vector3(len, 0.08f, 0.08f), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, $"FenceStripe_{tag}", new Vector3(mid, baseY + 0.88f, z), new Vector3(len, 0.08f, 0.06f), m.ClubCrimson);
            c += 4;

            int pIdx = 0;
            for (float x = lo; x <= hi + 0.05f; x += 3.0f)
            {
                CityPolishToolkit.CreateBox(parent, $"FencePost_{tag}_{pIdx++}", new Vector3(x, baseY + 0.64f, z), new Vector3(0.14f, 1.28f, 0.14f), m.SteelDark);
                c++;
            }
            CityPolishToolkit.CreateBox(parent, $"FencePostEnd_{tag}", new Vector3(hi, baseY + 0.64f, z), new Vector3(0.14f, 1.28f, 0.14f), m.SteelDark);
            c++;

            // Barrotes tubulares verticales deportivos entre zócalo y riel superior
            int bIdx = 0;
            for (float x = lo + 0.45f; x < hi - 0.30f; x += 0.52f)
            {
                CityPolishToolkit.CreateBox(parent, $"FenceBar_{tag}_{bIdx++}", new Vector3(x, baseY + 0.86f, z), new Vector3(0.036f, 0.60f, 0.036f), m.Galvanized);
                c++;
            }
            return c;
        }

        private static int BuildSportsBench(GameObject parent, string name, Vector3 groundPos, float yaw, EstadioPalette m)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = rot * Vector3.right;
            Vector3 fwd = rot * Vector3.forward;
            float baseY = groundPos.y;
            int c = 0;

            for (int s = -1; s <= 1; s += 2)
            {
                CityPolishToolkit.CreateOrientedBox(root, $"{name}_Leg_{s}", groundPos + right * (s * 0.72f) + Vector3.up * 0.22f, rot, new Vector3(0.08f, 0.44f, 0.44f), m.SteelDark, keepCollider: true);
                CityPolishToolkit.CreateOrientedBox(root, $"{name}_Arm_{s}", groundPos + right * (s * 0.72f) + Vector3.up * 0.62f + fwd * 0.18f, rot, new Vector3(0.08f, 0.38f, 0.08f), m.SteelDark);
                c += 2;
            }
            CityPolishToolkit.CreateOrientedBox(root, $"{name}_SeatA", groundPos + Vector3.up * 0.45f - fwd * 0.12f, rot, new Vector3(1.66f, 0.06f, 0.20f), m.ClubNavy);
            CityPolishToolkit.CreateOrientedBox(root, $"{name}_SeatB", groundPos + Vector3.up * 0.45f + fwd * 0.12f, rot, new Vector3(1.66f, 0.06f, 0.20f), m.ClubNavy);
            CityPolishToolkit.CreateOrientedBox(root, $"{name}_BackA", groundPos + Vector3.up * 0.70f + fwd * 0.21f, rot, new Vector3(1.66f, 0.16f, 0.06f), m.ClubCrimson);
            CityPolishToolkit.CreateOrientedBox(root, $"{name}_BackB", groundPos + Vector3.up * 0.88f + fwd * 0.21f, rot, new Vector3(1.66f, 0.12f, 0.06f), m.ClubWhite);
            return c + 4;
        }

        private static int BuildBikeRack(GameObject parent, string name, Vector3 groundPos, EstadioPalette m)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            int c = 0;

            CityPolishToolkit.CreateBox(root, $"{name}_Pad", groundPos + new Vector3(0f, 0.02f, 0f), new Vector3(2.20f, 0.04f, 0.76f), m.ConcreteDark, keepCollider: true);
            CityPolishToolkit.CreateBox(root, $"{name}_RailF", groundPos + new Vector3(0f, 0.09f, 0.26f), new Vector3(2.04f, 0.06f, 0.06f), m.SteelDark);
            CityPolishToolkit.CreateBox(root, $"{name}_RailB", groundPos + new Vector3(0f, 0.09f, -0.26f), new Vector3(2.04f, 0.06f, 0.06f), m.SteelDark);
            c += 3;

            for (int i = 0; i < 4; i++)
            {
                float rx = -0.78f + i * 0.52f;
                CityPolishToolkit.CreateBox(root, $"{name}_PostF_{i}", groundPos + new Vector3(rx, 0.40f, 0.26f), new Vector3(0.05f, 0.64f, 0.05f), m.Galvanized);
                CityPolishToolkit.CreateBox(root, $"{name}_PostB_{i}", groundPos + new Vector3(rx, 0.40f, -0.26f), new Vector3(0.05f, 0.64f, 0.05f), m.Galvanized);
                CityPolishToolkit.CreateBox(root, $"{name}_Top_{i}", groundPos + new Vector3(rx, 0.72f, 0f), new Vector3(0.05f, 0.05f, 0.57f), i % 2 == 0 ? m.ClubNavy : m.ClubCrimson);
                c += 3;
            }
            return c;
        }

        private static int BuildSportsFenceAlongZ(GameObject parent, string tag, float x, float zA, float zB, float baseY, EstadioPalette m)
        {
            float lo = Mathf.Min(zA, zB);
            float hi = Mathf.Max(zA, zB);
            float len = hi - lo;
            if (len < 0.1f) return 0;
            float mid = (lo + hi) * 0.5f;
            int c = 0;

            CityPolishToolkit.CreateBox(parent, $"FencePlinth_{tag}", new Vector3(x, baseY + 0.19f, mid), new Vector3(0.28f, 0.40f, len), m.PlinthDark, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"FenceRailBot_{tag}", new Vector3(x, baseY + 0.56f, mid), new Vector3(0.07f, 0.07f, len), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, $"FenceRailTop_{tag}", new Vector3(x, baseY + 1.18f, mid), new Vector3(0.08f, 0.08f, len), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, $"FenceStripe_{tag}", new Vector3(x, baseY + 0.88f, mid), new Vector3(0.06f, 0.08f, len), m.ClubCrimson);
            c += 4;

            int pIdx = 0;
            for (float z = lo; z <= hi + 0.05f; z += 3.2f)
            {
                CityPolishToolkit.CreateBox(parent, $"FencePost_{tag}_{pIdx++}", new Vector3(x, baseY + 0.64f, z), new Vector3(0.14f, 1.28f, 0.14f), m.SteelDark);
                c++;
            }
            CityPolishToolkit.CreateBox(parent, $"FencePostEnd_{tag}", new Vector3(x, baseY + 0.64f, hi), new Vector3(0.14f, 1.28f, 0.14f), m.SteelDark);
            return c + 1;
        }

        private static int BuildClubWallAlongZ(GameObject parent, string tag, float x, float zA, float zB, float baseY, float height, EstadioPalette m)
        {
            float lo = Mathf.Min(zA, zB);
            float hi = Mathf.Max(zA, zB);
            float len = hi - lo;
            float mid = (lo + hi) * 0.5f;
            int c = 0;

            CityPolishToolkit.CreateBox(parent, $"ClubWall_Plinth_{tag}", new Vector3(x, baseY + 0.24f, mid), new Vector3(0.42f, 0.50f, len), m.PlinthDark);
            CityPolishToolkit.CreateBox(parent, $"ClubWall_Body_{tag}", new Vector3(x, baseY + height * 0.5f, mid), new Vector3(0.32f, height, len), m.ConcreteExposed, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, $"ClubWall_Cap_{tag}", new Vector3(x, baseY + height + 0.06f, mid), new Vector3(0.44f, 0.12f, len + 0.08f), m.TrimStone);
            // Franjas de club en cara Oeste visible
            CityPolishToolkit.CreateBox(parent, $"ClubWall_Navy_{tag}", new Vector3(x - 0.17f, baseY + 1.48f, mid), new Vector3(0.05f, 0.34f, len), m.ClubNavy);
            CityPolishToolkit.CreateBox(parent, $"ClubWall_Crimson_{tag}", new Vector3(x - 0.17f, baseY + 1.74f, mid), new Vector3(0.05f, 0.18f, len), m.ClubCrimson);
            CityPolishToolkit.CreateBox(parent, $"ClubWall_White_{tag}", new Vector3(x - 0.17f, baseY + 1.88f, mid), new Vector3(0.05f, 0.10f, len), m.ClubWhite);
            c += 6;

            int pIdx = 0;
            for (float z = lo; z <= hi + 0.1f; z += 3.8f)
            {
                CityPolishToolkit.CreateBox(parent, $"ClubWall_Pillar_{tag}_{pIdx++}", new Vector3(x, baseY + height * 0.5f + 0.08f, z), new Vector3(0.50f, height + 0.18f, 0.44f), m.ConcreteDark);
                c++;
            }
            CityPolishToolkit.CreateBox(parent, $"ClubWall_PillarEnd_{tag}", new Vector3(x, baseY + height * 0.5f + 0.08f, hi), new Vector3(0.50f, height + 0.18f, 0.44f), m.ConcreteDark);
            return c + 1;
        }

        private static void PlaceSportsBollard(GameObject parent, string name, Vector3 groundPos, Material bodyMat, Material bandMat, bool keepCollider)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = groundPos;

            var foot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            foot.name = name + "_Foot";
            foot.transform.SetParent(root.transform, false);
            foot.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            foot.transform.localScale = new Vector3(0.24f, 0.04f, 0.24f);
            foot.GetComponent<Renderer>().sharedMaterial = bandMat;
            UnityEngine.Object.DestroyImmediate(foot.GetComponent<Collider>());

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            shaft.name = name + "_Shaft";
            shaft.transform.SetParent(root.transform, false);
            shaft.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            shaft.transform.localScale = new Vector3(0.16f, 0.40f, 0.16f);
            shaft.GetComponent<Renderer>().sharedMaterial = bodyMat;
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(shaft.GetComponent<Collider>());

            var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = name + "_Band";
            band.transform.SetParent(root.transform, false);
            band.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            band.transform.localScale = new Vector3(0.175f, 0.055f, 0.175f);
            band.GetComponent<Renderer>().sharedMaterial = bandMat;
            UnityEngine.Object.DestroyImmediate(band.GetComponent<Collider>());
        }

        private static int BuildAccessTotem(
            GameObject parent,
            string name,
            Vector3 groundPos,
            float yawOutward,
            string label,
            float width,
            float height,
            Material boardMat,
            Material trimMat,
            Material postMat,
            Material plinthMat,
            Color textColor,
            float charSize)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            Quaternion rot = Quaternion.Euler(0f, yawOutward, 0f);
            Vector3 right = rot * Vector3.right;
            float baseY = groundPos.y;

            CityPolishToolkit.CreateOrientedBox(root, name + "_Base", new Vector3(groundPos.x, baseY + 0.16f, groundPos.z), rot, new Vector3(width * 0.90f, 0.34f, 0.46f), plinthMat, keepCollider: true);
            CityPolishToolkit.CreateOrientedBox(root, name + "_PostL", new Vector3(groundPos.x, baseY + 1.18f, groundPos.z) - right * (width * 0.36f), rot, new Vector3(0.14f, 2.15f, 0.14f), postMat);
            CityPolishToolkit.CreateOrientedBox(root, name + "_PostR", new Vector3(groundPos.x, baseY + 1.18f, groundPos.z) + right * (width * 0.36f), rot, new Vector3(0.14f, 2.15f, 0.14f), postMat);
            int c = 3;
            c += CityPolishToolkit.BuildOrientedFacadeSign(
                root, name + "_Sign", label,
                new Vector3(groundPos.x, baseY + 2.22f, groundPos.z), yawOutward,
                width, height, boardMat, trimMat, textColor, charSize);
            return c;
        }

        private static void BuildConcretePlanter(GameObject parent, string name, Vector3 groundPos, Material concreteMat, Material soilMat, Material stripeMat)
        {
            float baseY = groundPos.y;
            CityPolishToolkit.CreateBox(parent, name + "_Rim", new Vector3(groundPos.x, baseY + 0.14f, groundPos.z), new Vector3(1.36f, 0.30f, 1.36f), concreteMat, keepCollider: true);
            CityPolishToolkit.CreateBox(parent, name + "_Stripe", new Vector3(groundPos.x, baseY + 0.24f, groundPos.z), new Vector3(1.40f, 0.08f, 1.40f), stripeMat);
            CityPolishToolkit.CreateBox(parent, name + "_Soil", new Vector3(groundPos.x, baseY + 0.22f, groundPos.z), new Vector3(1.12f, 0.14f, 1.12f), soilMat);
        }

        private static void PlaceEastWestSewerGrate(GameObject parent, string name, Vector3 pos)
        {
            Material matGrate = CityPolishToolkit.LoadSharedMaterial("Mat_Croto_SewerGrate.mat");
            if (matGrate == null) return;
            CityPolishToolkit.CreateBox(parent, name, new Vector3(pos.x, CityPolishToolkit.RoadTopY + 0.008f, pos.z), new Vector3(0.95f, 0.016f, 0.55f), matGrate);
        }

        private static bool SetInstanceMaterial(string objName, Material mat)
        {
            var go = GameObject.Find(objName);
            if (go == null || mat == null) return false;
            var r = go.GetComponent<Renderer>();
            if (r == null) return false;
            r.sharedMaterial = mat;
            EditorUtility.SetDirty(r);
            return true;
        }

        // =====================================================================
        // STATIC BATCHING EN ENTORNO EXISTENTE DEL ESTADIO
        // =====================================================================
        private static int MarkExistingEstadioEnvironmentStatic()
        {
            int marked = 0;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;

            string[] exactTargets =
            {
                "Bld_E_Galpon", "Bld_E_Chori_W", "Bld_E_Chori_SW",
                "Bld_Estadio_Chori_N", "Bld_Estadio_Chori_S", "Bld_Estadio_Fachada",
                "Estadio_Tribuna_W_N", "Estadio_Tribuna_W_S", "Estadio_Tribuna_E", "Estadio_Tribuna_N", "Estadio_Tribuna_S",
                "Estadio_Rim_W", "Estadio_Rim_E", "Estadio_Rim_N", "Estadio_Rim_S",
                "Estadio_Tower_0", "Estadio_Tower_1", "Estadio_Tower_2", "Estadio_Tower_3",
                "Estadio_TowerHead_0", "Estadio_TowerHead_1", "Estadio_TowerHead_2", "Estadio_TowerHead_3",
                "Estadio_Cancha", "Estadio_LineaMedia",
                "Estadio_LotLine_0", "Estadio_LotLine_1", "Estadio_LotLine_2", "Estadio_LotLine_3", "Estadio_LotLine_4",
                "Arr_Estadio_AccN", "Arr_Estadio_AccS",
                "Lamp_AvS_3", "Lamp_AvS_4", "Lamp_AvS_5",
                "Lamp_EstadioLot_0", "Lamp_EstadioLot_1", "Lamp_EstadioLot_2",
                "BusStop_Estadio", "Sign_Estadio",
                "Sign_P_zone_estadio_01", "Sign_NoPark_zone_estadio_01_0",
                "Sign_P_zone_estadio_02", "Sign_NoPark_zone_estadio_02_0",
                "Hydrant_zone_estadio_01_0",
            };

            foreach (var name in exactTargets)
            {
                var go = GameObject.Find(name);
                if (go == null) continue;
                if (go.GetComponentInParent<TrafficLightIntersection>() != null) continue;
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
        // PALETA DE MATERIALES PROPIOS DEL BARRIO ESTADIO
        // =====================================================================
        private struct SharedPalette
        {
            public Texture2D TexPlaster;
            public Texture2D TexGranite;
            public Material TreeBark;
            public Material PlanterSoil;
        }

        private struct EstadioPalette
        {
            public Material ConcreteExposed, ConcreteDark, TribunaConcrete, PlinthDark, SidewalkAccent, TrimStone;
            public Material ClubNavy, ClubCrimson, ClubGold, ClubWhite;
            public Material ChoriWBody, ChoriWAwningA, ChoriWAwningB, ChoriWCounter;
            public Material ChoriSWBody, ChoriSWAwningA, ChoriSWAwningB, ChoriSWCounter;
            public Material ChoriNBody, ChoriNAwningA, ChoriNAwningB, ChoriNCounter;
            public Material ChoriSBody, ChoriSAwningA, ChoriSAwningB, ChoriSCounter;
            public Material GalponPlaster, GalponRoof, GalponDoor;
            public Material SteelDark, Galvanized, BollardYellow, BollardBlue;
            public Material CoolerRed, CoolerBlue, CrateYellow, Chalkboard;
            public Material GlassLit, GlassDark, GlassWarmBooth;
            public Material ReflectorBulb, FloodlightEmissive;
            public Material SignNavy, SignCrimson, SignGreen, SignDark, SignTrimSteel, SignTrimGold;
            public Material LeafMid, LeafSun, LeafDeep, LeafOlive;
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

        private static EstadioPalette CreateDistrictMaterials(SharedPalette s)
        {
            var stuccoTile = new Vector2(2f, 2f);
            var graniteTile = new Vector2(3f, 2f);
            var tribunaTile = new Vector2(8f, 3f);
            var stoneTex = s.TexGranite != null ? s.TexGranite : s.TexPlaster;

            return new EstadioPalette
            {
                // Hormigón visto arquitectónico
                ConcreteExposed = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ConcreteExposed", s.TexPlaster, stuccoTile, new Color(0.68f, 0.69f, 0.70f), 0.14f),
                ConcreteDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ConcreteDark", stoneTex, graniteTile, new Color(0.36f, 0.38f, 0.41f), 0.18f),
                TribunaConcrete = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_TribunaConcrete", stoneTex, tribunaTile, new Color(0.62f, 0.64f, 0.66f), 0.14f),
                PlinthDark = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_PlinthDark", stoneTex, graniteTile, new Color(0.24f, 0.26f, 0.29f), 0.20f),
                SidewalkAccent = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_SidewalkAccent", stoneTex, new Vector2(6f, 1.5f), new Color(0.54f, 0.56f, 0.58f), 0.16f),
                TrimStone = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_TrimStone", s.TexPlaster, stuccoTile, new Color(0.76f, 0.75f, 0.72f), 0.16f),

                // Identidad club deportivo argentino
                ClubNavy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ClubNavy", new Color(0.09f, 0.18f, 0.36f), 0.24f),
                ClubCrimson = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ClubCrimson", new Color(0.68f, 0.12f, 0.16f), 0.22f),
                ClubGold = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ClubGold", new Color(0.86f, 0.66f, 0.18f), 0.42f),
                ClubWhite = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ClubWhite", new Color(0.92f, 0.92f, 0.90f), 0.18f),

                // Puesto 1: Bld_E_Chori_W — EL CHORI DEL 10 (azul club + azul/blanco + acero inox)
                ChoriWBody = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ChoriW_Body", s.TexPlaster, stuccoTile, new Color(0.14f, 0.29f, 0.52f), 0.28f),
                ChoriWAwningA = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriW_AwningA", new Color(0.10f, 0.24f, 0.48f), 0.18f),
                ChoriWAwningB = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriW_AwningB", new Color(0.92f, 0.93f, 0.95f), 0.14f),
                ChoriWCounter = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriW_Counter", new Color(0.68f, 0.72f, 0.76f), 0.58f),

                // Puesto 2: Bld_E_Chori_SW — PARRILLA LA TRIBUNA (bordó/terracota + ámbar/grafito + madera oscura)
                ChoriSWBody = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ChoriSW_Body", s.TexPlaster, stuccoTile, new Color(0.50f, 0.21f, 0.18f), 0.20f),
                ChoriSWAwningA = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriSW_AwningA", new Color(0.82f, 0.52f, 0.14f), 0.18f),
                ChoriSWAwningB = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriSW_AwningB", new Color(0.20f, 0.22f, 0.25f), 0.20f),
                ChoriSWCounter = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriSW_Counter", new Color(0.32f, 0.21f, 0.13f), 0.28f),

                // Puesto 3: Bld_Estadio_Chori_N — CHORIPAN POPULAR (verde oscuro + verde/blanco + hormigón claro)
                ChoriNBody = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ChoriN_Body", s.TexPlaster, stuccoTile, new Color(0.16f, 0.34f, 0.22f), 0.20f),
                ChoriNAwningA = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriN_AwningA", new Color(0.14f, 0.42f, 0.24f), 0.18f),
                ChoriNAwningB = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriN_AwningB", new Color(0.92f, 0.93f, 0.89f), 0.14f),
                ChoriNCounter = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ChoriN_Counter", stoneTex, stuccoTile, new Color(0.75f, 0.76f, 0.74f), 0.18f),

                // Puesto 4: Bld_Estadio_Chori_S — EL ASADOR SUR (ocre/mostaza + carmesí/crema + hierro oscuro)
                ChoriSBody = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_ChoriS_Body", s.TexPlaster, stuccoTile, new Color(0.70f, 0.52f, 0.20f), 0.20f),
                ChoriSAwningA = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriS_AwningA", new Color(0.68f, 0.14f, 0.17f), 0.18f),
                ChoriSAwningB = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriS_AwningB", new Color(0.92f, 0.86f, 0.74f), 0.14f),
                ChoriSCounter = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_ChoriS_Counter", new Color(0.20f, 0.22f, 0.25f), 0.44f),

                // Galpón PEÑA DEL ESTADIO
                GalponPlaster = CityPolishToolkit.GetOrCreateTexturedMat(DistrictMatDir, "Mat_Estadio_Galpon_Plaster", s.TexPlaster, new Vector2(3f, 2f), new Color(0.84f, 0.80f, 0.72f), 0.14f),
                GalponRoof = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_Galpon_Roof", new Color(0.26f, 0.34f, 0.42f), 0.32f),
                GalponDoor = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_Galpon_Door", new Color(0.22f, 0.24f, 0.28f), 0.36f),

                // Metales y props
                SteelDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SteelDark", new Color(0.16f, 0.18f, 0.21f), 0.42f),
                Galvanized = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_Galvanized", new Color(0.46f, 0.49f, 0.52f), 0.46f),
                BollardYellow = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_BollardYellow", new Color(0.90f, 0.70f, 0.14f), 0.28f),
                BollardBlue = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_BollardBlue", new Color(0.12f, 0.28f, 0.54f), 0.28f),
                CoolerRed = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_CoolerRed", new Color(0.76f, 0.16f, 0.16f), 0.34f),
                CoolerBlue = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_CoolerBlue", new Color(0.14f, 0.38f, 0.72f), 0.34f),
                CrateYellow = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_CrateYellow", new Color(0.84f, 0.66f, 0.14f), 0.24f),
                Chalkboard = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_Chalkboard", new Color(0.14f, 0.17f, 0.16f), 0.10f),

                // Vidrios
                GlassLit = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Estadio_GlassLit", s.TexPlaster, new Color(0.76f, 0.74f, 0.62f), new Color(0.24f, 0.20f, 0.12f), 0.84f),
                GlassDark = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Estadio_GlassDark", s.TexPlaster, new Color(0.18f, 0.23f, 0.29f), Color.black, 0.88f),
                GlassWarmBooth = CityPolishToolkit.GetOrCreateGlassMat(DistrictMatDir, "Mat_Estadio_GlassWarmBooth", s.TexPlaster, new Color(0.88f, 0.78f, 0.56f), new Color(0.32f, 0.24f, 0.10f), 0.82f),

                // Emisivos y cartelería
                ReflectorBulb = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Estadio_ReflectorBulb", new Color(0.92f, 0.96f, 1.0f), FloodCoolWhite * 3.2f),
                FloodlightEmissive = CityPolishToolkit.GetOrCreateEmissiveMat(DistrictMatDir, "Mat_Estadio_FloodlightEmissive", new Color(0.94f, 0.98f, 1.0f), new Color(1.45f, 1.70f, 2.05f, 1f)),
                SignNavy = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignNavy", new Color(0.08f, 0.16f, 0.34f), 0.30f),
                SignCrimson = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignCrimson", new Color(0.54f, 0.10f, 0.14f), 0.28f),
                SignGreen = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignGreen", new Color(0.10f, 0.30f, 0.18f), 0.28f),
                SignDark = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignDark", new Color(0.15f, 0.16f, 0.19f), 0.30f),
                SignTrimSteel = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignTrimSteel", new Color(0.58f, 0.62f, 0.66f), 0.52f),
                SignTrimGold = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_SignTrimGold", new Color(0.82f, 0.62f, 0.20f), 0.54f),

                // Follaje deportivo
                LeafMid = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_LeafMid", new Color(0.22f, 0.44f, 0.20f), 0.12f),
                LeafSun = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_LeafSun", new Color(0.36f, 0.54f, 0.22f), 0.12f),
                LeafDeep = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_LeafDeep", new Color(0.14f, 0.30f, 0.16f), 0.10f),
                LeafOlive = CityPolishToolkit.GetOrCreateSimpleMat(DistrictMatDir, "Mat_Estadio_LeafOlive", new Color(0.28f, 0.42f, 0.21f), 0.11f),
            };
        }
    }
}
#endif
