#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Alinea todas las StreetZones (mano derecha real con laneOffsetX = -2.45),
    /// estacionados ambientales, carteles y NPCs en Neighborhood_01.unity, y viste
    /// la ciudad completa con árboles, monumento en la rotonda, faroles, paradas
    /// de colectivo, tachos, hidrantes junto a cordones rojos y flechas de carril.
    /// </summary>
    public static class Hito24CityDressingAndAlignmentBuilder
    {
        private const string DressingRootName = "Hito24_CityDressing";
        private const string MatDir = "Assets/_Project/Art/Materials/Hito21";
        private const string PropDir = "Assets/_Project/Prefabs/Buildings/Props";
        private const string VehicleDir = "Assets/_Project/Prefabs/Vehicles";

        private static readonly Vector2 Center = new Vector2(3.5f, 64f);

        [MenuItem("Cuidacoches/Fase 4/Align Traffic, Parking & Dress City")]
        public static void RunFromMenu()
        {
            BuildAll();
        }

        public static string BuildAll()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";
            if (Application.isPlaying)
                return "ABORT: Salir de Play Mode primero.";

            int alignedZones = AlignStreetZones();
            int alignedAmb = AlignAmbientParkedSpawners();
            int alignedNpcs = AlignStraySignsAndNpcs();
            int dressedProps = BuildCityDressing();

            string navMsg = BakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            return $"OK: StreetZones={alignedZones}, AmbientSlots={alignedAmb}, RelocatedPropsNpcs={alignedNpcs}, DressingObjects={dressedProps} | {navMsg}";
        }

        private static int AlignStreetZones()
        {
            // En una avenida de 12 m (cordón en +-6.0 m):
            // - Estacionado pegado al cordón derecho: offset 0 => a 4.85 m del eje central
            // - Carril de circulación/espera a la izquierda del estacionado: laneOffsetX = -2.45 => a 2.40 m del eje central!
            // Así el tránsito (2.40 m) y los estacionados (4.85 m) NUNCA se superponen ni invaden la vereda.
            var zones = Object.FindObjectsByType<StreetZone>();
            int count = 0;
            foreach (var z in zones)
            {
                var t = z.CurbOrigin;
                Undo.RecordObject(t, "Align StreetZone right-hand curb");
                Undo.RecordObject(z, "Set StreetZone laneOffsetX");

                var so = new SerializedObject(z);
                var laneProp = so.FindProperty("laneOffsetX");
                var lenProp = so.FindProperty("curbLengthMeters");

                switch (z.ZoneId)
                {
                    case "cuadra_1":
                        // Cordón OESTE de Av_NS_South, sentido SUR (yaw=180): estacionado en x=-1.35, carril en x=+1.10
                        t.position = new Vector3(-1.35f, 0f, 38.0f);
                        t.rotation = Quaternion.Euler(0f, 180f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 36f;
                        break;
                    case "cuadra_2":
                        // Cordón SUR de Av_EW_West, sentido ESTE (yaw=90): estacionado en z=59.15, carril en z=61.60
                        t.position = new Vector3(-86.0f, 0f, 59.15f);
                        t.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 34f;
                        break;
                    case "cuadra_3":
                        // Cordón ESTE de Av_NS_North, sentido NORTE (yaw=0): estacionado en x=8.35, carril en x=5.90
                        t.position = new Vector3(8.35f, 0f, 92.0f);
                        t.rotation = Quaternion.Euler(0f, 0f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 36f;
                        break;
                    case "zone_peligroso_01":
                        // Cordón SUR de Av_EW_West tramo cercano a rotonda, sentido ESTE (yaw=90)
                        t.position = new Vector3(-48.0f, 0f, 59.15f);
                        t.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 26f;
                        break;
                    case "zone_peligroso_02":
                        // Calle interna Peligroso_EW_Mid (z=12, ancho 8.5): cordón SUR en z=8.95, sentido ESTE (yaw=90)
                        t.position = new Vector3(-86.0f, 0f, 8.95f);
                        t.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.25f;
                        if (lenProp != null) lenProp.floatValue = 34f;
                        break;
                    case "zone_estadio_01":
                        // Cordón SUR de Av_EW_East tramo oeste, sentido ESTE (yaw=90)
                        t.position = new Vector3(26.0f, 0f, 59.15f);
                        t.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 30f;
                        break;
                    case "zone_estadio_02":
                        // Cordón SUR de Av_EW_East tramo este, sentido ESTE (yaw=90)
                        t.position = new Vector3(60.0f, 0f, 59.15f);
                        t.rotation = Quaternion.Euler(0f, 90f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 32f;
                        break;
                    case "zone_ricos_01":
                        // Cordón NORTE de Av_EW_East tramo este, sentido OESTE (yaw=270): estacionado en z=68.85, carril en z=66.40
                        t.position = new Vector3(92.0f, 0f, 68.85f);
                        t.rotation = Quaternion.Euler(0f, 270f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 30f;
                        break;
                    case "zone_ricos_02":
                        // Cordón NORTE de Av_EW_East tramo oeste, sentido OESTE (yaw=270)
                        t.position = new Vector3(58.0f, 0f, 68.85f);
                        t.rotation = Quaternion.Euler(0f, 270f, 0f);
                        if (laneProp != null) laneProp.floatValue = -2.45f;
                        if (lenProp != null) lenProp.floatValue = 30f;
                        break;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }

            // Alinear también DistrictActivationManagers
            var dams = Object.FindObjectsByType<DistrictActivationManager>();
            foreach (var d in dams)
            {
                Undo.RecordObject(d.transform, "Align DistrictActivationManager");
                if (d.name.Contains("urbano")) d.transform.position = new Vector3(-45f, 0f, 115f);
                else if (d.name.Contains("ricos")) d.transform.position = new Vector3(55f, 0f, 115f);
                else if (d.name.Contains("peligroso")) d.transform.position = new Vector3(-45f, 0f, 15f);
                else if (d.name.Contains("estadio")) d.transform.position = new Vector3(55f, 0f, 15f);
            }

            return count;
        }

        private static int AlignAmbientParkedSpawners()
        {
            var prefabs = LoadCarPrefabs();
            var spawners = Object.FindObjectsByType<AmbientParkedCarSpawner>();
            int slotCount = 0;

            foreach (var sp in spawners)
            {
                var so = new SerializedObject(sp);
                var slots = so.FindProperty("ambientSlots");
                var prefProp = so.FindProperty("carPrefabs");

                if (prefProp != null && prefabs.Length > 0)
                {
                    prefProp.arraySize = prefabs.Length;
                    for (int p = 0; p < prefabs.Length; p++)
                        prefProp.GetArrayElementAtIndex(p).objectReferenceValue = prefabs[p];
                }

                if (slots == null || slots.arraySize < 4)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    continue;
                }

                Vector3[] pts = null;
                float[] yaws = null;
                switch (sp.NeighborhoodId)
                {
                    case "urbano":
                        // Pegados al cordón NORTE de Av_EW_West (z=68.85, mirando Oeste 270°) — 0 superposición con carril z=66.40
                        pts = new Vector3[]
                        {
                            new Vector3(-76f, 0.02f, 68.85f),
                            new Vector3(-62f, 0.02f, 68.85f),
                            new Vector3(-46f, 0.02f, 68.85f),
                            new Vector3(-32f, 0.02f, 68.85f)
                        };
                        yaws = new float[] { 270f, 270f, 270f, 270f };
                        break;
                    case "ricos":
                        // Dentro de la Dársena VIP de Ricos (z=146, paralelos en batería mirando Sur 180°)
                        pts = new Vector3[]
                        {
                            new Vector3(50f, 0.02f, 146f),
                            new Vector3(56f, 0.02f, 146f),
                            new Vector3(62f, 0.02f, 146f),
                            new Vector3(68f, 0.02f, 146f)
                        };
                        yaws = new float[] { 180f, 180f, 180f, 180f };
                        break;
                    case "peligroso":
                        // Pegados al cordón SUR de calle interna Peligroso_EW_Mid (z=8.95, mirando Este 90°)
                        pts = new Vector3[]
                        {
                            new Vector3(-84f, 0.02f, 8.95f),
                            new Vector3(-74f, 0.02f, 8.95f),
                            new Vector3(-56f, 0.02f, 8.95f),
                            new Vector3(-46f, 0.02f, 8.95f)
                        };
                        yaws = new float[] { 90f, 90f, 90f, 90f };
                        break;
                    case "estadio":
                        // Dentro de la Playa de Parking del Estadio (entre las líneas blancas pintadas!)
                        pts = new Vector3[]
                        {
                            new Vector3(31f, 0.02f, 28.5f),
                            new Vector3(49f, 0.02f, 28.5f),
                            new Vector3(31f, 0.02f, 6.5f),
                            new Vector3(49f, 0.02f, 6.5f)
                        };
                        yaws = new float[] { 90f, 270f, 90f, 270f };
                        break;
                }

                if (pts != null)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var tr = slots.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                        if (tr == null) continue;
                        Undo.RecordObject(tr, "Align AmbientSlot");
                        tr.position = pts[i];
                        tr.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                        slotCount++;
                    }
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return slotCount;
        }

        private static int AlignStraySignsAndNpcs()
        {
            int moved = 0;

            // Reposicionar y orientar carteles de barrios (TextMeshPro lee de frente en -Z => 0° mira al Sur, 180° mira al Norte)
            MoveAndRotateIfExists("Distrito_Urbano/Sign_CafeteriaUrbana", new Vector3(-22f, 4.0f, 75f), 0f); moved++;
            MoveAndRotateIfExists("Distrito_Estadio/Sign_Estadio", new Vector3(54f, 5.0f, 52.5f), 180f); moved++;
            MoveAndRotateIfExists("Distrito_Peligroso/Sign_Peligroso", new Vector3(-54f, 5.0f, 52.5f), 180f); moved++;
            MoveAndRotateIfExists("Distrito_Peligroso/Sign_KioscoReducidor", new Vector3(-54f, 3.8f, 17.5f), 0f); moved++;
            MoveAndRotateIfExists("Distrito_Peligroso/Sign_Garito", new Vector3(-48.5f, 3.8f, 6.2f), 180f); moved++;
            MoveAndRotateIfExists("Distrito_Ricos/Sign_Ricos", new Vector3(56f, 5.0f, 75f), 0f); moved++;

            // Reposicionar Líderes y Brokers a veredas reales dentro de su barrio
            MoveIfExists("Distrito_Estadio/Lider_zone_estadio_01", new Vector3(34f, 0.2f, 55.5f)); moved++;
            MoveIfExists("Distrito_Estadio/Broker_zone_estadio_02", new Vector3(64f, 0.8f, 55.5f)); moved++;
            MoveIfExists("Distrito_Peligroso/Lider_zone_peligroso_01", new Vector3(-44f, 0.2f, 55.5f)); moved++;
            MoveIfExists("Distrito_Peligroso/Lider_zone_peligroso_02", new Vector3(-76f, 0.2f, 17f)); moved++;
            MoveIfExists("Distrito_Ricos/Broker_zone_ricos_01", new Vector3(44f, 0.8f, 72.5f)); moved++;
            MoveIfExists("Distrito_Ricos/Broker_zone_ricos_02", new Vector3(76f, 0.8f, 72.5f)); moved++;

            // Reposicionar Homeless fuera de rango (z>160) a veredas válidas
            MoveIfExists("Homeless_Population/Homeless_Ricos_1", new Vector3(36f, 0.2f, 72.5f)); moved++;
            MoveIfExists("Homeless_Population/Homeless_Ricos_2", new Vector3(72f, 0.2f, 72.5f)); moved++;
            MoveIfExists("Homeless_Population/Homeless_Estadio_1", new Vector3(26f, 0.2f, 55.5f)); moved++;
            MoveIfExists("Homeless_Population/Homeless_Estadio_2", new Vector3(58f, 0.2f, 55.5f)); moved++;
            MoveIfExists("Homeless_Population/Homeless_Peligroso_1", new Vector3(-38f, 0.2f, 55.5f)); moved++;
            MoveIfExists("Homeless_Population/Homeless_Peligroso_2", new Vector3(-68f, 0.2f, 55.5f)); moved++;

            // Reposicionar Pedestrians_Civiles que hayan quedado fuera del mapa (z>160 o dentro de edificios) sobre veredas principales
            var pedRoot = GameObject.Find("Pedestrians_Civiles");
            if (pedRoot != null)
            {
                Vector3[] sidewalkSpots =
                {
                    new Vector3(-3.8f, 0.2f, 12f), new Vector3(-3.8f, 0.2f, 28f), new Vector3(10.8f, 0.2f, 18f),
                    new Vector3(10.8f, 0.2f, 34f), new Vector3(-3.8f, 0.2f, 96f), new Vector3(-3.8f, 0.2f, 124f),
                    new Vector3(10.8f, 0.2f, 102f), new Vector3(10.8f, 0.2f, 134f), new Vector3(-30f, 0.2f, 72.2f),
                    new Vector3(-52f, 0.2f, 72.2f), new Vector3(-74f, 0.2f, 72.2f), new Vector3(-30f, 0.2f, 55.8f),
                    new Vector3(-56f, 0.2f, 55.8f), new Vector3(-78f, 0.2f, 55.8f), new Vector3(30f, 0.2f, 72.2f),
                    new Vector3(54f, 0.2f, 72.2f), new Vector3(78f, 0.2f, 72.2f), new Vector3(30f, 0.2f, 55.8f),
                    new Vector3(54f, 0.2f, 55.8f), new Vector3(78f, 0.2f, 55.8f), new Vector3(-32.5f, 0.2f, 92f),
                    new Vector3(-32.5f, 0.2f, 136f), new Vector3(41.5f, 0.2f, 92f), new Vector3(41.5f, 0.2f, 136f),
                    new Vector3(-38.5f, 0.2f, 32f), new Vector3(-38.5f, 0.2f, -12f), new Vector3(68f, 0.2f, 32f),
                    new Vector3(68f, 0.2f, -8f)
                };
                for (int i = 0; i < pedRoot.transform.childCount; i++)
                {
                    var ch = pedRoot.transform.GetChild(i);
                    Undo.RecordObject(ch, "Place pedestrian on valid sidewalk");
                    ch.position = sidewalkSpots[i % sidewalkSpots.Length];
                    moved++;
                }
            }

            // Player en Cuadra 1 mirando a la calle y la rotonda
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Undo.RecordObject(player.transform, "Place Player on Cuadra 1 sidewalk");
                player.transform.position = new Vector3(-3.8f, 0.3f, 22f);
                player.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
                moved++;
            }

            return moved;
        }

        private static int BuildCityDressing()
        {
            var old = GameObject.Find(DressingRootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var root = new GameObject(DressingRootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Hito 24 City Dressing");

            var gPlaza = CreateGroup(root, "01_RoundaboutMonument_And_Plaza");
            var gTrees = CreateGroup(root, "02_Trees_And_Greenery");
            var gProps = CreateGroup(root, "03_StreetFurniture_Lights_BusStops");
            var gSidewalks = CreateGroup(root, "04_NS_Sidewalks_And_LaneArrows");
            var gParked = CreateGroup(root, "05_ExtraCurbAndLotParkedCars");
            var gPerimeter = CreateGroup(root, "06_OuterPerimeterFraming");

            // Prefabs reales del proyecto
            var pfLamp = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_PosteLuz.prefab");
            var pfTrash = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_TachoBasura.prefab");
            var pfBench = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_BancoParque.prefab");
            var pfBusStop = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_ParadaColectivo.prefab");
            var carPrefabs = LoadCarPrefabs();

            // Materiales URP Lit
            Material matStone = GetOrCreateMat("Mat_H24_Stone", new Color(0.74f, 0.72f, 0.68f));
            Material matMonument = GetOrCreateMat("Mat_H24_Monument", new Color(0.84f, 0.80f, 0.72f));
            Material matBronze = GetOrCreateMat("Mat_H24_Bronze", new Color(0.45f, 0.36f, 0.22f));
            Material matTrunk = GetOrCreateMat("Mat_H24_TreeTrunk", new Color(0.38f, 0.26f, 0.16f));
            Material matLeafUrbano = GetOrCreateMat("Mat_H24_LeafUrbano", new Color(0.20f, 0.50f, 0.22f));
            Material matLeafRich = GetOrCreateMat("Mat_H24_LeafRich", new Color(0.14f, 0.42f, 0.24f));
            Material matLeafLight = GetOrCreateMat("Mat_H24_LeafLight", new Color(0.28f, 0.58f, 0.26f));
            Material matHydrant = GetOrCreateMat("Mat_H24_HydrantRed", new Color(0.88f, 0.14f, 0.14f));
            Material matWhite = GetOrCreateMat("Mat_H21_WhitePaint", new Color(0.92f, 0.94f, 0.96f));
            Material matSidewalk = GetOrCreateMat("Mat_H21_Sidewalk", new Color(0.56f, 0.58f, 0.60f));
            Material matCurbGray = GetOrCreateMat("Mat_H21_Curb_Gray", new Color(0.62f, 0.64f, 0.67f));
            Material matPerimeterGrass = GetOrCreateMat("Mat_H24_OuterGrass", new Color(0.20f, 0.32f, 0.20f));

            int count = 0;

            // ==================== 1. MONUMENTO CENTRAL EN LA ROTONDA ====================
            CreateBox(gPlaza, "Monument_Base1", new Vector3(Center.x, 0.45f, Center.y), new Vector3(4.6f, 0.6f, 4.6f), matStone);
            CreateBox(gPlaza, "Monument_Base2", new Vector3(Center.x, 0.95f, Center.y), new Vector3(3.2f, 0.5f, 3.2f), matStone);
            CreateBox(gPlaza, "Monument_Obelisk", new Vector3(Center.x, 4.6f, Center.y), new Vector3(1.35f, 6.8f, 1.35f), matMonument);
            CreateBox(gPlaza, "Monument_TopCap", new Vector3(Center.x, 8.2f, Center.y), new Vector3(1.6f, 0.5f, 1.6f), matBronze);
            count += 4;

            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                Vector3 treePos = new Vector3(Center.x + Mathf.Cos(a) * 5.6f, 0.18f, Center.y + Mathf.Sin(a) * 5.6f);
                count += CreateStylizedTree(gTrees, $"Plaza_Tree_{i}", treePos, 1.05f, matTrunk, matLeafUrbano, matLeafLight);

                float b = (i * 90f) * Mathf.Deg2Rad;
                Vector3 benchPos = new Vector3(Center.x + Mathf.Cos(b) * 4.2f, 0.19f, Center.y + Mathf.Sin(b) * 4.2f);
                count += PlacePrefab(gPlaza, $"Plaza_Bench_{i}", pfBench, benchPos, i * 90f);

                Vector3 lampPos = new Vector3(Center.x + Mathf.Cos(a) * 7.2f, 0.18f, Center.y + Mathf.Sin(a) * 7.2f);
                count += PlacePrefab(gProps, $"Plaza_Lamp_{i}", pfLamp, lampPos, -(i * 90f + 45f));
            }

            // ==================== 2. FAROLES, TACHOS, PARADAS DE COLECTIVO E HIDRANTES ====================
            // Prop_PosteLuz y Prop_ParadaColectivo tienen el frente/brazo hacia -Z local:
            // => Vereda Norte mirando Sur (calzada): yaw = 0°
            // => Vereda Sur mirando Norte (calzada): yaw = 180°
            // => Vereda Oeste mirando Este (calzada): yaw = 270°
            // => Vereda Este mirando Oeste (calzada): yaw = 90°
            // Posiciones X seguras sobre veredas (NUNCA dentro de bocacalles!)
            float[] ewNorthX = { -84f, -74f, -58f, -40f, -24f, 28f, 50f, 68f, 88f };
            for (int i = 0; i < ewNorthX.Length; i++)
            {
                float x = ewNorthX[i];
                count += PlacePrefab(gProps, $"Lamp_EW_N_{i}", pfLamp, new Vector3(x, 0.16f, 71.1f), 0f);
                if (i % 2 == 0)
                    count += PlacePrefab(gProps, $"Trash_EW_N_{i}", pfTrash, new Vector3(x + 2.4f, 0.16f, 71.5f), 0f);
            }

            float[] ewSouthX = { -84f, -78f, -62f, -46f, -24f, 28f, 50f, 68f, 88f };
            for (int i = 0; i < ewSouthX.Length; i++)
            {
                float x = ewSouthX[i];
                count += PlacePrefab(gProps, $"Lamp_EW_S_{i}", pfLamp, new Vector3(x, 0.16f, 56.9f), 180f);
                if (i % 2 == 0)
                    count += PlacePrefab(gProps, $"Trash_EW_S_{i}", pfTrash, new Vector3(x - 2.4f, 0.16f, 56.5f), 180f);
            }

            // Árboles en vereda garantizados en mitad de cuadra (lejos de todas las bocacalles)
            float[] treeNorthX = { -80f, -55f, -43f, -21f, 32f, 53f, 65f, 92f };
            for (int i = 0; i < treeNorthX.Length; i++)
                count += CreateStylizedTree(gTrees, $"Tree_EW_N_{i}", new Vector3(treeNorthX[i], 0.16f, 72.1f), 0.90f, matTrunk, treeNorthX[i] > 0f ? matLeafRich : matLeafUrbano, matLeafLight);

            float[] treeSouthX = { -81f, -58f, -49f, -21f, 32f, 53f, 76f, 92f };
            for (int i = 0; i < treeSouthX.Length; i++)
                count += CreateStylizedTree(gTrees, $"Tree_EW_S_{i}", new Vector3(treeSouthX[i], 0.16f, 55.9f), 0.88f, matTrunk, matLeafUrbano, matLeafLight);

            // A lo largo de Av_NS_North y Av_NS_South (evitando la bocacalle z=111.7..120.3)
            float[] nsZ = { -26f, -6f, 16f, 34f, 94f, 108f, 128f, 150f };
            for (int i = 0; i < nsZ.Length; i++)
            {
                float z = nsZ[i];
                count += PlacePrefab(gProps, $"Lamp_NS_W_{i}", pfLamp, new Vector3(-3.6f, 0.16f, z), 270f);
                count += PlacePrefab(gProps, $"Lamp_NS_E_{i}", pfLamp, new Vector3(10.6f, 0.16f, z), 90f);
                if (i % 2 == 1)
                {
                    count += PlacePrefab(gProps, $"Trash_NS_W_{i}", pfTrash, new Vector3(-4.0f, 0.16f, z + 2.2f), 0f);
                    count += PlacePrefab(gProps, $"Trash_NS_E_{i}", pfTrash, new Vector3(11.0f, 0.16f, z - 2.2f), 180f);
                }
                if (z == 94f || z == 128f || z == 150f || z == -26f)
                {
                    count += CreateStylizedTree(gTrees, $"Tree_NS_W_{i}", new Vector3(-4.6f, 0.16f, z + 5.5f), 0.88f, matTrunk, matLeafUrbano, matLeafLight);
                    count += CreateStylizedTree(gTrees, $"Tree_NS_E_{i}", new Vector3(11.6f, 0.16f, z + 5.5f), 0.92f, matTrunk, z > 90f ? matLeafRich : matLeafUrbano, matLeafLight);
                }
            }

            // 4 Paradas de colectivo ORIENTADAS HACIA LA CALLE (0° Norte mira al Sur, 180° Sur mira al Norte) sobre manzanas reales
            count += PlacePrefab(gProps, "BusStop_Urbano", pfBusStop, new Vector3(-49f, 0.16f, 72.1f), 0f);
            count += PlacePrefab(gProps, "BusStop_Ricos", pfBusStop, new Vector3(58f, 0.16f, 72.1f), 0f);
            count += PlacePrefab(gProps, "BusStop_Peligroso", pfBusStop, new Vector3(-54f, 0.16f, 55.9f), 180f);
            count += PlacePrefab(gProps, "BusStop_Estadio", pfBusStop, new Vector3(58f, 0.16f, 55.9f), 180f);

            // Hidrantes rojos junto a cada cordón rojo (explican visualmente por qué esos 1-2 lugares son prohibidos)
            Vector3[] hydrants =
            {
                new Vector3(-88f, 0.16f, 70.7f),
                new Vector3(-21f, 0.16f, 70.7f),
                new Vector3(28f, 0.16f, 70.7f),
                new Vector3(-88f, 0.16f, 57.3f),
                new Vector3(-59f, 0.16f, 57.3f),
                new Vector3(63f, 0.16f, 57.3f),
                new Vector3(95f, 0.16f, 57.3f)
            };
            for (int i = 0; i < hydrants.Length; i++)
            {
                count += CreateFireHydrant(gProps, $"Hydrant_{i}", hydrants[i], matHydrant);
            }

            // ==================== 3. ÁRBOLES EN PLAZA URBANO + JARDINES DE RICOS ====================
            Vector3[] urbanoPlazaTrees =
            {
                new Vector3(-89.5f, 0.18f, 105f), new Vector3(-84.5f, 0.18f, 105f),
                new Vector3(-89.5f, 0.18f, 81f), new Vector3(-84.5f, 0.18f, 81f),
                new Vector3(-90.5f, 0.18f, 93f)
            };
            for (int i = 0; i < urbanoPlazaTrees.Length; i++)
                count += CreateStylizedTree(gTrees, $"UrbanoPlaza_Tree_{i}", urbanoPlazaTrees[i], 0.95f, matTrunk, matLeafUrbano, matLeafLight);

            Vector3[] ricosTrees =
            {
                new Vector3(17.5f, 0.18f, 155f), new Vector3(33.5f, 0.18f, 155f),
                new Vector3(17.5f, 0.18f, 125f), new Vector3(33.5f, 0.18f, 125f),
                new Vector3(85.5f, 0.18f, 155f), new Vector3(97.5f, 0.18f, 125f),
                new Vector3(50f, 0.18f, 106f), new Vector3(69f, 0.18f, 106f),
                new Vector3(50f, 0.18f, 80f), new Vector3(69f, 0.18f, 80f),
                new Vector3(85.5f, 0.18f, 106f), new Vector3(97.5f, 0.18f, 80f)
            };
            for (int i = 0; i < ricosTrees.Length; i++)
                count += CreateStylizedTree(gTrees, $"RicosGarden_Tree_{i}", ricosTrees[i], 1.15f, matTrunk, matLeafRich, matLeafLight);

            // ==================== 4. VEREDAS N-S SEGMENTADAS (dejando abierta bocacalle z=111.7..120.3) + FLECHAS ====================
            // Tramo Sur de Av_NS_North (z=86..111.7)
            CreateBox(gSidewalks, "Sidewalk_AvNS_N1_W", new Vector3(-4.0f, 0.08f, 98.85f), new Vector3(3.0f, 0.16f, 25.7f), matSidewalk);
            CreateBox(gSidewalks, "Sidewalk_AvNS_N1_E", new Vector3(11.0f, 0.08f, 98.85f), new Vector3(3.0f, 0.16f, 25.7f), matSidewalk);
            CreateBox(gSidewalks, "Curb_AvNS_N1_W", new Vector3(-2.65f, 0.10f, 98.85f), new Vector3(0.32f, 0.18f, 25.7f), matCurbGray);
            CreateBox(gSidewalks, "Curb_AvNS_N1_E", new Vector3(9.65f, 0.10f, 98.85f), new Vector3(0.32f, 0.18f, 25.7f), matCurbGray);
            // Tramo Norte de Av_NS_North (z=120.3..160.5)
            CreateBox(gSidewalks, "Sidewalk_AvNS_N2_W", new Vector3(-4.0f, 0.08f, 140.4f), new Vector3(3.0f, 0.16f, 40.2f), matSidewalk);
            CreateBox(gSidewalks, "Sidewalk_AvNS_N2_E", new Vector3(11.0f, 0.08f, 140.4f), new Vector3(3.0f, 0.16f, 40.2f), matSidewalk);
            CreateBox(gSidewalks, "Curb_AvNS_N2_W", new Vector3(-2.65f, 0.10f, 140.4f), new Vector3(0.32f, 0.18f, 40.2f), matCurbGray);
            CreateBox(gSidewalks, "Curb_AvNS_N2_E", new Vector3(9.65f, 0.10f, 140.4f), new Vector3(0.32f, 0.18f, 40.2f), matCurbGray);

            CreateBox(gSidewalks, "Sidewalk_AvNS_SouthExt_W", new Vector3(-4.0f, 0.08f, -23f), new Vector3(3.0f, 0.16f, 22f), matSidewalk);
            CreateBox(gSidewalks, "Sidewalk_AvNS_SouthExt_E", new Vector3(11.0f, 0.08f, -23f), new Vector3(3.0f, 0.16f, 22f), matSidewalk);
            count += 10;

            // Flechas blancas pintadas en los carriles (mano derecha!) para que el jugador lea de inmediato cada sentido
            count += CreateLaneArrow(gSidewalks, "Arrow_W_Eastbound", new Vector3(-42f, 0.035f, 61.60f), 90f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_W_Westbound", new Vector3(-42f, 0.035f, 66.40f), 270f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_E_Eastbound", new Vector3(50f, 0.035f, 61.60f), 90f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_E_Westbound", new Vector3(50f, 0.035f, 66.40f), 270f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_S_Northbound", new Vector3(5.90f, 0.035f, 20f), 0f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_S_Southbound", new Vector3(1.10f, 0.035f, 20f), 180f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_N_Northbound", new Vector3(5.90f, 0.035f, 118f), 0f, matWhite);
            count += CreateLaneArrow(gSidewalks, "Arrow_N_Southbound", new Vector3(1.10f, 0.035f, 118f), 180f, matWhite);

            // ==================== 5. AUTOS ESTACIONADOS PROLIJAMENTE EN CALLES INTERNAS Y PLAYA ESTADIO ====================
            if (carPrefabs.Length > 0)
            {
                // Posiciones 100% pegadas a cordones o dentro de cajones de estacionamiento (nunca en carriles de circulación)
                var parkedDefs = new (Vector3 pos, float yaw)[]
                {
                    // Playa de estacionamiento Estadio (2 filas ordenadas entre líneas blancas)
                    (new Vector3(31f, 0.02f, 36f), 90f),
                    (new Vector3(49f, 0.02f, 36f), 270f),
                    (new Vector3(31f, 0.02f, 17.5f), 90f),
                    (new Vector3(49f, 0.02f, 17.5f), 270f),
                    (new Vector3(31f, 0.02f, -4.5f), 90f),
                    (new Vector3(49f, 0.02f, -4.5f), 270f),
                    // Urbano calles internas (pegados a cordón)
                    (new Vector3(-35.5f, 0.02f, 92f), 180f),
                    (new Vector3(-35.5f, 0.02f, 104f), 180f),
                    (new Vector3(-29.5f, 0.02f, 136f), 0f),
                    (new Vector3(-69.5f, 0.02f, 134f), 180f),
                    (new Vector3(-52f, 0.02f, 118.9f), 270f),
                    (new Vector3(-78f, 0.02f, 113.1f), 90f),
                    // Ricos calles internas (prolijos)
                    (new Vector3(44.5f, 0.02f, 94f), 0f),
                    (new Vector3(38.5f, 0.02f, 138f), 180f),
                    (new Vector3(60f, 0.02f, 118.9f), 270f),
                    // Peligroso calle interna NS
                    (new Vector3(-41.5f, 0.02f, 34f), 180f),
                    (new Vector3(-35.5f, 0.02f, -12f), 0f)
                };

                for (int i = 0; i < parkedDefs.Length; i++)
                {
                    var pf = carPrefabs[i % carPrefabs.Length];
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, gParked.transform);
                    if (go == null) continue;
                    go.name = $"CurbParkedCar_{i:00}";
                    go.transform.position = parkedDefs[i].pos;
                    go.transform.rotation = Quaternion.Euler(0f, parkedDefs[i].yaw, 0f);
                    var ai = go.GetComponent<CarAIController>();
                    if (ai != null) Object.DestroyImmediate(ai);
                    var ind = go.GetComponent<CarParkingIndicator>();
                    if (ind != null) Object.DestroyImmediate(ind);
                    count++;
                }
            }

            // ==================== 6. MARCO PERIMETRAL VERDE Y ARBOLADO FUERA DEL ANILLO ====================
            // Evita mirar al vacío gris al llegar a los bordes del anillo exterior
            CreateBox(gPerimeter, "Perimeter_Park_N", new Vector3(Center.x, -0.05f, 184f), new Vector3(260f, 0.16f, 20f), matPerimeterGrass);
            CreateBox(gPerimeter, "Perimeter_Park_S", new Vector3(Center.x, -0.05f, -56f), new Vector3(260f, 0.16f, 20f), matPerimeterGrass);
            CreateBox(gPerimeter, "Perimeter_Park_W", new Vector3(-118f, -0.05f, Center.y), new Vector3(20f, 0.16f, 250f), matPerimeterGrass);
            CreateBox(gPerimeter, "Perimeter_Park_E", new Vector3(125f, -0.05f, Center.y), new Vector3(20f, 0.16f, 250f), matPerimeterGrass);
            count += 4;

            for (float x = -104f; x <= 112f; x += 18f)
            {
                count += CreateStylizedTree(gPerimeter, $"PerimTree_N_{x:0}", new Vector3(x, 0.03f, 179f), 1.25f, matTrunk, matLeafRich, matLeafUrbano);
                count += CreateStylizedTree(gPerimeter, $"PerimTree_S_{x:0}", new Vector3(x, 0.03f, -51f), 1.25f, matTrunk, matLeafRich, matLeafUrbano);
            }
            for (float z = -34f; z <= 162f; z += 18f)
            {
                count += CreateStylizedTree(gPerimeter, $"PerimTree_W_{z:0}", new Vector3(-113f, 0.03f, z), 1.25f, matTrunk, matLeafRich, matLeafUrbano);
                count += CreateStylizedTree(gPerimeter, $"PerimTree_E_{z:0}", new Vector3(120f, 0.03f, z), 1.25f, matTrunk, matLeafRich, matLeafUrbano);
            }

            return count;
        }

        private static int CreateStylizedTree(GameObject parent, string name, Vector3 pos, float scale, Material trunkMat, Material leafMat1, Material leafMat2)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent.transform, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            trunk.transform.localScale = new Vector3(0.45f, 1.4f, 0.45f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;
            var tc = trunk.GetComponent<Collider>();
            if (tc != null) Object.DestroyImmediate(tc);

            var crown1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown1.name = "CrownMain";
            crown1.transform.SetParent(tree.transform, false);
            crown1.transform.localPosition = new Vector3(0f, 3.6f, 0f);
            crown1.transform.localScale = new Vector3(2.8f, 2.4f, 2.8f);
            crown1.GetComponent<Renderer>().sharedMaterial = leafMat1;
            var c1 = crown1.GetComponent<Collider>();
            if (c1 != null) Object.DestroyImmediate(c1);

            var crown2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crown2.name = "CrownTop";
            crown2.transform.SetParent(tree.transform, false);
            crown2.transform.localPosition = new Vector3(0.35f, 4.6f, -0.2f);
            crown2.transform.localScale = new Vector3(1.8f, 1.6f, 1.8f);
            crown2.GetComponent<Renderer>().sharedMaterial = leafMat2;
            var c2 = crown2.GetComponent<Collider>();
            if (c2 != null) Object.DestroyImmediate(c2);

            return 1;
        }

        private static int CreateFireHydrant(GameObject parent, string name, Vector3 pos, Material redMat)
        {
            var h = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            h.name = name;
            h.transform.SetParent(parent.transform, false);
            h.transform.position = pos + Vector3.up * 0.42f;
            h.transform.localScale = new Vector3(0.32f, 0.42f, 0.32f);
            h.GetComponent<Renderer>().sharedMaterial = redMat;
            var c = h.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            return 1;
        }

        private static int CreateLaneArrow(GameObject parent, string name, Vector3 pos, float yaw, Material mat)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var shaft = CreateNoColliderBox(root, "Shaft", new Vector3(0f, 0f, -0.5f), new Vector3(0.34f, 0.02f, 2.2f), mat);
            CreateNoColliderBox(root, "HeadL", new Vector3(-0.32f, 0f, 0.72f), new Vector3(0.32f, 0.02f, 1.0f), mat).transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
            CreateNoColliderBox(root, "HeadR", new Vector3(0.32f, 0f, 0.72f), new Vector3(0.32f, 0.02f, 1.0f), mat).transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
            return shaft != null ? 1 : 0;
        }

        private static GameObject CreateNoColliderBox(GameObject parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
            return go;
        }

        private static GameObject CreateBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static int PlacePrefab(GameObject parent, string name, GameObject prefab, Vector3 pos, float yaw)
        {
            if (prefab == null) return 0;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            if (inst == null) return 0;
            inst.name = name;
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return 1;
        }

        private static void MoveIfExists(string path, Vector3 pos)
        {
            var go = GameObject.Find(path);
            if (go == null) return;
            Undo.RecordObject(go.transform, "Relocate " + go.name);
            go.transform.position = pos;
        }

        private static void MoveAndRotateIfExists(string path, Vector3 pos, float yaw)
        {
            var go = GameObject.Find(path);
            if (go == null) return;
            Undo.RecordObject(go.transform, "Relocate and rotate " + go.name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private static GameObject CreateGroup(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        private static GameObject[] LoadCarPrefabs()
        {
            var list = new List<GameObject>();
            string[] names = { "Car_Compact", "Car_Sedan", "Car_SUV", "Car_Fiorino" };
            for (int i = 0; i < names.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{VehicleDir}/{names[i]}.prefab");
                if (pf != null) list.Add(pf);
            }
            return list.ToArray();
        }

        private static Material GetOrCreateMat(string name, Color color)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", color);
                return existing;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.14f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static string BakeNavMesh()
        {
            var navGo = GameObject.Find("NavMeshSurface_Neighborhood");
            if (navGo == null) return "No NavMeshSurface";
            foreach (var comp in navGo.GetComponents<Component>())
            {
                if (comp == null) continue;
                var m = comp.GetType().GetMethod("BuildNavMesh");
                if (m != null)
                {
                    m.Invoke(comp, null);
                    return "NavMesh baked";
                }
            }
            return "No BuildNavMesh method";
        }
    }
}
#endif
