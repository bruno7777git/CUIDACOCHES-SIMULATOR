#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Builder maestro 100% idempotente para reconstruir Neighborhood_01.unity a partir
    /// de la única fuente de verdad matemática CityLayoutSpec.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class CityParametricBuilder
    {
        private const string RootName = "CityParametric_Root";
        private const string WaypointRootName = "Hito22_RoadWaypointGraph";
        private const string MatDir = "Assets/_Project/Art/Materials/Hito21";
        private const string TexDir = "Assets/_Project/Art/Textures/Hito21";
        private const string PrefabDir = "Assets/_Project/Prefabs/Buildings";
        private const string PropDir = "Assets/_Project/Prefabs/Buildings/Props";
        private const string VehicleDir = "Assets/_Project/Prefabs/Vehicles";

        private const float RoadTopY = 0.015f;
        private const float PaintY = 0.032f;
        private const float SidewalkTopY = 0.16f;
        private const float CurbHeight = 0.18f;
        private const float CurbThickness = 0.32f;

        private struct LocalBoundsCache
        {
            public Vector3 Center;
            public Vector3 Extents;
            public bool Valid;
        }

        private static readonly Dictionary<GameObject, LocalBoundsCache> BoundsCache = new Dictionary<GameObject, LocalBoundsCache>();

        [MenuItem("Cuidacoches/Rebuild Mapa Parametrico", priority = 30)]
        public static void BuildFromMenu()
        {
            string result = Build();
            Debug.Log($"[CityParametricBuilder] {result}");
        }

        public static void RebuildFromBatch()
        {
            const string scenePath = "Assets/_Project/Scenes/Neighborhood_01.unity";
            EditorSettings.serializationMode = SerializationMode.ForceText;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            string result = Build();
            Debug.Log($"[CityParametricBuilder] {result}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.ForceReserializeAssets(new[] { scenePath }, ForceReserializeAssetsOptions.ReserializeAssets);
            AssetDatabase.SaveAssets();
        }

        public static string Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";
            if (Application.isPlaying)
                return "ABORT: Salir de Play Mode antes de reconstruir la ciudad.";

            BoundsCache.Clear();
            EnsureFolder(MatDir);
            EnsureFolder(TexDir);

            // 1. Texturas PNG procedurales legibles para carteles viales
            GenerateSignTextures();

            // 2. Desactivar capas visuales viejas manteniendo intactos hooks de tests (Building_Left_0)
            int disabledLegacy = DisableLegacyVisualLayers();

            // 3. Reemplazar raíz previa para idempotencia total
            DestroyIfExists(RootName);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Rebuild Parametric City");

            var grpGround = CreateGroup(root, "00_Ground_And_Perimeter");
            var grpRoads = CreateGroup(root, "01_Roads");
            var grpRoundabout = CreateGroup(root, "02_Roundabout");
            var grpSidewalks = CreateGroup(root, "03_Sidewalks_And_Blocks");
            var grpCurbs = CreateGroup(root, "04_Curbs_ColorCoded");
            var grpMarkings = CreateGroup(root, "05_RoadMarkings");
            var grpBuildings = CreateGroup(root, "06_Buildings");
            var grpDressing = CreateGroup(root, "07_SidewalkDressing");
            var grpSigns = CreateGroup(root, "08_VerticalSigns");
            var grpLights = CreateGroup(root, "09_TrafficLights");

            // Materiales
            Material matGround = GetOrCreateMat("Mat_Param_BaseGround", new Color(0.18f, 0.22f, 0.18f), 0.08f);
            Material matOuterGrass = GetOrCreateMat("Mat_H24_OuterGrass", new Color(0.20f, 0.34f, 0.20f), 0.10f);
            Material matAsphalt = GetOrCreateMat("Mat_H21_Asphalt", new Color(0.16f, 0.17f, 0.20f), 0.12f);
            Material matSwComercial = GetOrCreateMat("Mat_H21_Sidewalk", new Color(0.58f, 0.59f, 0.60f), 0.14f);
            Material matSwRicos = GetOrCreateMat("Mat_Param_Sw_Ricos", new Color(0.68f, 0.68f, 0.66f), 0.22f);
            Material matSwPeligroso = GetOrCreateMat("Mat_H21_Sw_Peligroso", new Color(0.42f, 0.40f, 0.39f), 0.10f);
            Material matSwEstadio = GetOrCreateMat("Mat_Param_Sw_Estadio", new Color(0.56f, 0.54f, 0.50f), 0.14f);
            Material matGrass = GetOrCreateMat("Mat_H21_PlazaGrass", new Color(0.22f, 0.46f, 0.26f), 0.10f);
            Material matRichGarden = GetOrCreateMat("Mat_H21_RichGarden", new Color(0.18f, 0.38f, 0.26f), 0.10f);
            Material matYellow = GetOrCreateMat("Mat_H21_YellowLine", new Color(0.95f, 0.78f, 0.18f), 0.18f);
            Material matWhite = GetOrCreateMat("Mat_H21_WhitePaint", new Color(0.92f, 0.94f, 0.96f), 0.18f);
            Material matCurbGray = GetOrCreateMat("Mat_H21_Curb_Gray", new Color(0.62f, 0.64f, 0.67f), 0.14f);
            Material matCurbYellow = GetOrCreateMat("Mat_H21_Curb_Yellow", new Color(0.95f, 0.76f, 0.14f), 0.18f);
            Material matCurbRed = GetOrCreateMat("Mat_H21_Curb_Red", new Color(0.86f, 0.20f, 0.20f), 0.18f);
            Material matCurbVip = GetOrCreateMat("Mat_H21_Curb_VIP", new Color(0.16f, 0.68f, 0.42f), 0.18f);
            Material matPole = GetOrCreateMat("Mat_H21_MetalPole", new Color(0.24f, 0.26f, 0.29f), 0.42f);
            Material matHydrant = GetOrCreateMat("Mat_H24_HydrantRed", new Color(0.88f, 0.14f, 0.14f), 0.35f);
            Material matTrunk = GetOrCreateMat("Mat_H24_TreeTrunk", new Color(0.38f, 0.26f, 0.16f), 0.08f);
            Material matLeafUrbano = GetOrCreateMat("Mat_H24_LeafUrbano", new Color(0.20f, 0.50f, 0.22f), 0.10f);
            Material matLeafRich = GetOrCreateMat("Mat_H24_LeafRich", new Color(0.14f, 0.42f, 0.24f), 0.12f);
            Material matLeafLight = GetOrCreateMat("Mat_H24_LeafLight", new Color(0.28f, 0.58f, 0.26f), 0.10f);
            Material matPlanter = GetOrCreateMat("Mat_Param_PlanterSoil", new Color(0.30f, 0.23f, 0.17f), 0.06f);
            Material matCafeWood = GetOrCreateMat("Mat_Param_CafeWood", new Color(0.55f, 0.38f, 0.22f), 0.20f);
            Material matChalkboard = GetOrCreateMat("Mat_Param_Chalkboard", new Color(0.16f, 0.19f, 0.17f), 0.10f);
            Material matStone = GetOrCreateMat("Mat_H24_Stone", new Color(0.74f, 0.72f, 0.68f), 0.16f);
            Material matMonument = GetOrCreateMat("Mat_H24_Monument", new Color(0.84f, 0.80f, 0.72f), 0.18f);
            Material matBronze = GetOrCreateMat("Mat_H24_Bronze", new Color(0.45f, 0.36f, 0.22f), 0.45f);
            Material matPitch = GetOrCreateMat("Mat_H21_StadiumPitch", new Color(0.18f, 0.48f, 0.28f), 0.12f);
            Material matStadiumWall = GetOrCreateMat("Mat_H21_StadiumWall", new Color(0.56f, 0.46f, 0.28f), 0.14f);
            Material matStadiumRim = GetOrCreateMat("Mat_H21_StadiumRim", new Color(0.84f, 0.70f, 0.24f), 0.22f);
            Material matRoof = GetOrCreateMat("Mat_H21_Roof", new Color(0.26f, 0.28f, 0.31f), 0.15f);

            // Materiales con texturas de carteles viales
            Material matSignP = GetOrCreateSignMat("Mat_Sign_P", $"{TexDir}/Sign_P.png");
            Material matSignNoPark = GetOrCreateSignMat("Mat_Sign_NoPark", $"{TexDir}/Sign_NoPark.png");
            Material matSignOneWay = GetOrCreateSignMat("Mat_Sign_OneWay", $"{TexDir}/Sign_OneWay.png");
            Material matSignWrongWay = GetOrCreateSignMat("Mat_Sign_WrongWay", $"{TexDir}/Sign_WrongWay.png");
            Material matSignVip = GetOrCreateSignMat("Mat_Sign_VIP", $"{TexDir}/Sign_VIP.png");

            // 4. Suelo base + marco verde perimetral arbolado
            BuildBaseGroundAndPerimeter(grpGround, matGround, matOuterGrass, matTrunk, matLeafRich, matLeafUrbano);

            // 5. Calzadas (todas nombradas Road_*) y rotonda central
            BuildRoadsAndRoundabout(grpRoads, grpRoundabout, grpDressing, matAsphalt, matCurbYellow, matGrass, matStone, matMonument, matBronze, matTrunk, matLeafUrbano, matLeafLight);

            // 6. Manzanas / veredas (todas nombradas Sidewalk_*, con chaflanes exactos en la rotonda)
            var blocks = CityLayoutSpec.GetAllBlocks();
            BuildBlocksAndSidewalks(grpSidewalks, blocks, matSwComercial, matSwRicos, matSwPeligroso, matSwEstadio, matGrass, matRichGarden);

            // 7. Cordones 3D rodeando cada manzana (sincronizados con StreetZone.specialZones + hidrantes rojos)
            var zoneSpecs = CityLayoutSpec.GetAllStreetZones();
            int hydrantsPlaced = BuildColorCodedCurbsAndHydrants(grpCurbs, grpDressing, blocks, zoneSpecs, matCurbGray, matCurbYellow, matCurbRed, matCurbVip, matHydrant);

            // 8. Pintura horizontal en el 100% de las calles
            BuildRoadMarkings(grpMarkings, matYellow, matWhite, matCurbVip);

            // 9. Semáforos en las 4 esquinas de la rotonda (Lamp_* está en +Z local, sobre cordón junto a cada senda peatonal)
            var lightNW = CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_NW", new Vector3(-6.90f, 0.16f, 15.30f), 0f, matPole);
            var lightNE = CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_NE", new Vector3(15.30f, 0.16f, 6.90f), 90f, matPole);
            var lightSW = CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_SW", new Vector3(-15.30f, 0.16f, -6.90f), 270f, matPole);
            var lightSE = CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_SE", new Vector3(6.90f, 0.16f, -15.30f), 180f, matPole);

            // 10. Cartelería vertical con texturas PNG legibles
            BuildVerticalSigns(grpSigns, zoneSpecs, matPole, matSignP, matSignNoPark, matSignOneWay, matSignWrongWay, matSignVip);

            // 11. Edificios 3D reales 1:1 alineados a la línea municipal (Comercial dentro de Environment_Buildings3D)
            int commercialBldCount = BuildBuildings(grpBuildings, grpDressing, matPitch, matWhite, matStadiumWall, matStadiumRim, matRoof, matYellow, matCafeWood, matChalkboard);

            // 12. Vestido de veredas por barrio (árboles en canteros, faroles, tachos, paradas, bolardos)
            int propsCount = BuildSidewalkDressing(grpDressing, matTrunk, matLeafUrbano, matLeafRich, matLeafLight, matPlanter, matPole, matStone);

            // 13. Configurar StreetZones (con specialZones sincronizados!) y DistrictActivationManagers
            int syncedZones = SyncStreetZonesAndDistricts(zoneSpecs);

            // 14. Reubicar TODOS los interactuables, interiores, campamento, NPCs y autos ambientales
            int relocated = RelocateAllInteractablesAndNpcs();

            // 15. Reconstruir grafo vial Hito22 incluyendo calles internas (franja libre -2.15 m) y target=24 autos
            string graphMsg = BuildRoadWaypointGraph(lightNW, lightNE, lightSW, lightSE);

            // 16. Actualizar límites de TopDownMinimapUI en escena si existe
            UpdateSceneMinimapBounds();

            // 17. Rebakear NavMeshSurface_Neighborhood por reflexión
            string navMsg = BakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            return $"OK: CityParametric_Root construido | disabledLegacy={disabledLegacy} | Bld3D_Comercial={commercialBldCount} | hydrants={hydrantsPlaced} | props={propsCount} | zones={syncedZones} | relocated={relocated} | {graphMsg} | {navMsg}";
        }

        // =========================================================================
        // 1. Texturas PNG procedurales de carteles viales
        // =========================================================================
        private static void GenerateSignTextures()
        {
            WriteSignPng($"{TexDir}/Sign_P.png", DrawSignP);
            WriteSignPng($"{TexDir}/Sign_NoPark.png", DrawSignNoPark);
            WriteSignPng($"{TexDir}/Sign_OneWay.png", DrawSignOneWay);
            WriteSignPng($"{TexDir}/Sign_WrongWay.png", DrawSignWrongWay);
            WriteSignPng($"{TexDir}/Sign_VIP.png", DrawSignVip);
            AssetDatabase.Refresh();
        }

        private static void WriteSignPng(string assetPath, Action<Texture2D> drawer)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            drawer(tex);
            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        }

        private static void FillTex(Texture2D tex, Color c)
        {
            int w = tex.width, h = tex.height;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    tex.SetPixel(x, y, c);
        }

        private static void FillRectTex(Texture2D tex, int x0, int y0, int x1, int y1, Color c)
        {
            x0 = Mathf.Clamp(x0, 0, tex.width - 1);
            x1 = Mathf.Clamp(x1, 0, tex.width - 1);
            y0 = Mathf.Clamp(y0, 0, tex.height - 1);
            y1 = Mathf.Clamp(y1, 0, tex.height - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    tex.SetPixel(x, y, c);
        }

        private static void FillCircleTex(Texture2D tex, float cx, float cy, float r, Color c)
        {
            float r2 = r * r;
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    if (dx * dx + dy * dy <= r2) tex.SetPixel(x, y, c);
                }
        }

        private static void DrawSignP(Texture2D tex)
        {
            Color blue = new Color(0.08f, 0.30f, 0.78f, 1f);
            Color white = Color.white;
            FillTex(tex, blue);
            FillRectTex(tex, 4, 4, 123, 10, white);
            FillRectTex(tex, 4, 117, 123, 123, white);
            FillRectTex(tex, 4, 4, 10, 123, white);
            FillRectTex(tex, 117, 4, 123, 123, white);
            // Letra P clara
            FillRectTex(tex, 38, 22, 54, 104, white);
            FillRectTex(tex, 38, 88, 84, 104, white);
            FillRectTex(tex, 38, 56, 84, 70, white);
            FillRectTex(tex, 74, 62, 92, 98, white);
        }

        private static void DrawSignNoPark(Texture2D tex)
        {
            Color red = new Color(0.84f, 0.14f, 0.14f, 1f);
            Color white = new Color(0.97f, 0.97f, 0.97f, 1f);
            Color black = new Color(0.10f, 0.10f, 0.12f, 1f);
            FillTex(tex, white);
            FillCircleTex(tex, 64, 64, 60, red);
            FillCircleTex(tex, 64, 64, 46, white);
            // Letra E
            FillRectTex(tex, 44, 34, 56, 94, black);
            FillRectTex(tex, 44, 82, 84, 94, black);
            FillRectTex(tex, 44, 58, 78, 70, black);
            FillRectTex(tex, 44, 34, 84, 46, black);
            // Barra diagonal roja
            for (int y = 18; y <= 110; y++)
            {
                int cx = 128 - y;
                FillRectTex(tex, cx - 6, y - 4, cx + 6, y + 4, red);
            }
        }

        private static void DrawSignOneWay(Texture2D tex)
        {
            Color bg = new Color(0.08f, 0.16f, 0.34f, 1f);
            Color white = Color.white;
            FillTex(tex, bg);
            FillRectTex(tex, 4, 4, 123, 10, white);
            FillRectTex(tex, 4, 117, 123, 123, white);
            FillRectTex(tex, 4, 4, 10, 123, white);
            FillRectTex(tex, 117, 4, 123, 123, white);
            // Flecha vertical apuntando hacia arriba (+Y -> adelante en la dirección de marcha)
            FillRectTex(tex, 52, 20, 76, 82, white);
            for (int i = 0; i < 38; i++)
            {
                int half = Mathf.RoundToInt((38 - i) * 0.95f);
                FillRectTex(tex, 64 - half, 72 + i, 64 + half, 72 + i, white);
            }
        }

        private static void DrawSignWrongWay(Texture2D tex)
        {
            Color red = new Color(0.84f, 0.12f, 0.12f, 1f);
            FillTex(tex, Color.white);
            FillCircleTex(tex, 64, 64, 60, red);
            FillRectTex(tex, 20, 50, 108, 78, Color.white);
        }

        private static void DrawSignVip(Texture2D tex)
        {
            Color green = new Color(0.08f, 0.52f, 0.28f, 1f);
            Color white = Color.white;
            FillTex(tex, green);
            FillRectTex(tex, 4, 4, 123, 10, white);
            FillRectTex(tex, 4, 117, 123, 123, white);
            FillRectTex(tex, 4, 4, 10, 123, white);
            FillRectTex(tex, 117, 4, 123, 123, white);
            // V
            for (int y = 36; y <= 92; y++)
            {
                float t = (y - 36f) / 56f;
                int xl = Mathf.RoundToInt(Mathf.Lerp(32f, 20f, t));
                int xr = Mathf.RoundToInt(Mathf.Lerp(32f, 44f, t));
                FillRectTex(tex, xl - 4, y, xl + 4, y, white);
                FillRectTex(tex, xr - 4, y, xr + 4, y, white);
            }
            // I
            FillRectTex(tex, 58, 36, 70, 92, white);
            // P
            FillRectTex(tex, 82, 36, 92, 92, white);
            FillRectTex(tex, 82, 82, 108, 92, white);
            FillRectTex(tex, 82, 60, 108, 70, white);
            FillRectTex(tex, 100, 64, 110, 88, white);
        }

        // =========================================================================
        // 2. Desactivación segura de capas viejas
        // =========================================================================
        private static int DisableLegacyVisualLayers()
        {
            int count = 0;

            string[] legacyRoots =
            {
                "Hito21_RoadNetwork",
                "Hito21_MasterCityBlocks",
                "Hito24_CityDressing",
                "Hito21_Urbano_BlockFillers",
                "Hito21_DenseCityBlocks"
            };
            foreach (var name in legacyRoots)
            {
                var go = GameObject.Find(name);
                if (go != null && go.activeSelf)
                {
                    Undo.RecordObject(go, "Disable legacy city root");
                    go.SetActive(false);
                    count++;
                }
            }

            // WorldExpansion_Fase4: ocultar todo (las mallas/cubos viejos ya no se usan)
            var exp = GameObject.Find("WorldExpansion_Fase4");
            if (exp != null)
            {
                for (int i = 0; i < exp.transform.childCount; i++)
                {
                    var ch = exp.transform.GetChild(i).gameObject;
                    if (ch.activeSelf)
                    {
                        Undo.RecordObject(ch, "Disable legacy WorldExpansion child");
                        ch.SetActive(false);
                        count++;
                    }
                }
            }

            // Districts_LifeAndBuildings3D y contenedores Distrito_*: desactivar mallas/cubos viejos, preservar interactuables/NPCs/zonas
            string[] districtContainers = { "Districts_LifeAndBuildings3D", "Distrito_Urbano", "Distrito_Estadio", "Distrito_Peligroso", "Distrito_Ricos" };
            foreach (var cname in districtContainers)
            {
                var cgo = GameObject.Find(cname);
                if (cgo == null) continue;
                for (int i = 0; i < cgo.transform.childCount; i++)
                {
                    var ch = cgo.transform.GetChild(i).gameObject;
                    string n = ch.name;
                    if (n.Contains("StreetZone") || n.Contains("Spawner") || n.Contains("Lider")
                        || n.Contains("Broker") || n.Contains("Garito_Interior") || n.Contains("Sign_")
                        || n.Contains("Shop_") || n.Contains("Comisaria") || n.Contains("Defender")
                        || n.Contains("KioscoReducidor") || n.Contains("Radio"))
                        continue;
                    if (ch.activeSelf)
                    {
                        Undo.RecordObject(ch, "Disable replaced district visual");
                        ch.SetActive(false);
                        count++;
                    }
                }
            }

            // Environment_Cuadra1: mantener Building_Left_0 activo pero con MeshRenderer y BoxCollider desactivados
            // (requerido por SceneVisualSwapIntegrityTests), y desactivar el resto de geometría vieja.
            var cuadra1 = GameObject.Find("Environment_Cuadra1");
            if (cuadra1 != null)
            {
                cuadra1.SetActive(true);
                for (int i = 0; i < cuadra1.transform.childCount; i++)
                {
                    var ch = cuadra1.transform.GetChild(i).gameObject;
                    if (ch.name == "Building_Left_0")
                    {
                        ch.SetActive(true);
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false;
                        var bc = ch.GetComponent<BoxCollider>();
                        if (bc != null) bc.enabled = false;
                        count++;
                    }
                    else
                    {
                        if (ch.activeSelf)
                        {
                            Undo.RecordObject(ch, "Disable legacy Environment_Cuadra1 child");
                            ch.SetActive(false);
                            count++;
                        }
                    }
                }
            }

            // Desactivar geometría/colliders fantasma heredados en Environment_Hito6, World_Hito3 y TrafficLightIntersection_Corner
            string[] legacySceneObjects =
            {
                "CityWorldRoot/Environment_Hito6/Boliche_Neon_Body",
                "CityWorldRoot/Environment_Hito6/Boliche_Neon_Sign",
                "CityWorldRoot/Environment_Hito6/Boliche_Neon_SignCyan",
                "CityWorldRoot/Environment_Hito6/Comisaria_BeaconBlue",
                "CityWorldRoot/Environment_Hito6/Comisaria_BeaconRed",
                "CityWorldRoot/World_Hito3/Plaza_Ground",
                "CityWorldRoot/TrafficLightIntersection_Corner"
            };
            foreach (var path in legacySceneObjects)
            {
                var legacyGo = GameObject.Find(path);
                if (legacyGo != null && legacyGo.activeSelf)
                {
                    Undo.RecordObject(legacyGo, "Disable legacy ghost object");
                    legacyGo.SetActive(false);
                    count++;
                }
            }

            return count;
        }

        // =========================================================================
        // 3. Suelo base + marco verde perimetral arbolado
        // =========================================================================
        private static void BuildBaseGroundAndPerimeter(GameObject parent, Material matGround, Material matOuterGrass, Material matTrunk, Material matLeaf1, Material matLeaf2)
        {
            CreateBox(parent, "Ground_CityBase", new Vector3(0f, -0.22f, 0f), new Vector3(300f, 0.2f, 300f), matGround, hasCollider: true);

            float ox = CityLayoutSpec.OuterBoundX;
            float oz = CityLayoutSpec.OuterBoundZ;
            const float parkW = 24f;
            CreateBox(parent, "OuterPark_North", new Vector3(0f, -0.04f, oz + parkW * 0.5f), new Vector3((ox + parkW) * 2f, 0.14f, parkW), matOuterGrass, true);
            CreateBox(parent, "OuterPark_South", new Vector3(0f, -0.04f, -oz - parkW * 0.5f), new Vector3((ox + parkW) * 2f, 0.14f, parkW), matOuterGrass, true);
            CreateBox(parent, "OuterPark_West", new Vector3(-ox - parkW * 0.5f, -0.04f, 0f), new Vector3(parkW, 0.14f, oz * 2f), matOuterGrass, true);
            CreateBox(parent, "OuterPark_East", new Vector3(ox + parkW * 0.5f, -0.04f, 0f), new Vector3(parkW, 0.14f, oz * 2f), matOuterGrass, true);

            for (float x = -ox; x <= ox; x += 18f)
            {
                CreateStylizedTree(parent, $"PerimTree_N_{x:0}", new Vector3(x, 0.03f, oz + 8f), 1.25f, matTrunk, matLeaf1, matLeaf2);
                CreateStylizedTree(parent, $"PerimTree_S_{x:0}", new Vector3(x, 0.03f, -oz - 8f), 1.25f, matTrunk, matLeaf1, matLeaf2);
            }
            for (float z = -oz + 16f; z <= oz - 16f; z += 18f)
            {
                CreateStylizedTree(parent, $"PerimTree_W_{z:0}", new Vector3(-ox - 8f, 0.03f, z), 1.25f, matTrunk, matLeaf1, matLeaf2);
                CreateStylizedTree(parent, $"PerimTree_E_{z:0}", new Vector3(ox + 8f, 0.03f, z), 1.25f, matTrunk, matLeaf1, matLeaf2);
            }
        }

        // =========================================================================
        // 4. Calzadas (Road_*) y Rotonda Central
        // =========================================================================
        private static void BuildRoadsAndRoundabout(
            GameObject grpRoads,
            GameObject grpRoundabout,
            GameObject grpDressing,
            Material matAsphalt,
            Material matCurbYellow,
            Material matGrass,
            Material matStone,
            Material matMonument,
            Material matBronze,
            Material matTrunk,
            Material matLeafUrbano,
            Material matLeafLight)
        {
            var roads = CityLayoutSpec.GetAllRoads();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                float yOffset;
                if (r.Kind == RoadKind.Avenue || r.Kind == RoadKind.Ring)
                {
                    bool isNS = r.Name.Contains("_NS_") || r.Name.EndsWith("_West") || r.Name.EndsWith("_East");
                    bool isRingEW = r.Kind == RoadKind.Ring && (r.Name.EndsWith("_North") || r.Name.EndsWith("_South"));
                    yOffset = (!isRingEW && isNS) ? 0.001f : 0f;
                    if (r.Name == "Road_Av_EW_West" || r.Name == "Road_Av_EW_East") yOffset = 0f;
                }
                else if (r.Kind == RoadKind.InternalOneWay)
                {
                    bool isNS = r.OneWay == OneWayDirection.North || r.OneWay == OneWayDirection.South;
                    yOffset = isNS ? -0.002f : -0.003f;
                }
                else
                {
                    yOffset = -0.004f;
                }
                CreateBox(
                    grpRoads,
                    r.Name,
                    new Vector3(r.CenterX, RoadTopY - 0.1f + yOffset, r.CenterZ),
                    new Vector3(r.WidthX, 0.2f, r.DepthZ),
                    matAsphalt,
                    hasCollider: true);
            }

            // Accesos asfaltados hacia la Dársena VIP de Ricos (z ∈ [76..84])
            var vip = CityLayoutSpec.VipBayRect;
            CreateBox(grpRoads, "Road_Ricos_VIP_Bay_ApronW", new Vector3((38.5f + vip.xMin) * 0.5f, RoadTopY - 0.1f - 0.004f, 80.0f), new Vector3(vip.xMin - 38.5f, 0.2f, 8.0f), matAsphalt, true);
            CreateBox(grpRoads, "Road_Ricos_VIP_Bay_ApronE", new Vector3((vip.xMax + 62.0f) * 0.5f, RoadTopY - 0.1f - 0.004f, 80.0f), new Vector3(62.0f - vip.xMax, 0.2f, 8.0f), matAsphalt, true);

            // Relleno central bajo la rotonda para que las 4 ramas se unan sin grietas
            CreateBox(grpRoads, "Road_Roundabout_Hub", new Vector3(0f, RoadTopY - 0.105f, 0f), new Vector3(30f, 0.2f, 30f), matAsphalt, true);

            // Disco exterior de asfalto (R = 15.0 m, top = 0.014f sin z-fighting) con MeshCollider plano
            var outerDisk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerDisk.name = "Road_Roundabout_Asphalt";
            outerDisk.transform.SetParent(grpRoundabout.transform, false);
            outerDisk.transform.position = new Vector3(0f, -0.016f, 0f);
            outerDisk.transform.localScale = new Vector3(CityLayoutSpec.RoundaboutOuterRadius * 2f, 0.03f, CityLayoutSpec.RoundaboutOuterRadius * 2f);
            outerDisk.GetComponent<Renderer>().sharedMaterial = matAsphalt;
            ReplaceCapsuleWithMeshCollider(outerDisk);

            // Cordón amarillo interior hasta R = 7.0 m
            var innerCurb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerCurb.name = "Curb_Roundabout_InnerRing";
            innerCurb.transform.SetParent(grpRoundabout.transform, false);
            innerCurb.transform.position = new Vector3(0f, 0.09f, 0f);
            innerCurb.transform.localScale = new Vector3(CityLayoutSpec.RoundaboutCurbOuterRadius * 2f, 0.09f, CityLayoutSpec.RoundaboutCurbOuterRadius * 2f);
            innerCurb.GetComponent<Renderer>().sharedMaterial = matCurbYellow;
            ReplaceCapsuleWithMeshCollider(innerCurb);

            // Plaza verde interior R = 6.5 m
            var innerGrass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerGrass.name = "Sidewalk_Roundabout_PlazaGrass";
            innerGrass.transform.SetParent(grpRoundabout.transform, false);
            innerGrass.transform.position = new Vector3(0f, 0.115f, 0f);
            innerGrass.transform.localScale = new Vector3(CityLayoutSpec.RoundaboutInnerRadius * 2f, 0.08f, CityLayoutSpec.RoundaboutInnerRadius * 2f);
            innerGrass.GetComponent<Renderer>().sharedMaterial = matGrass;
            ReplaceCapsuleWithMeshCollider(innerGrass);

            // Monumento central
            CreateBox(grpRoundabout, "Monument_Base1", new Vector3(0f, 0.45f, 0f), new Vector3(3.8f, 0.5f, 3.8f), matStone, true);
            CreateBox(grpRoundabout, "Monument_Base2", new Vector3(0f, 0.90f, 0f), new Vector3(2.6f, 0.45f, 2.6f), matStone, true);
            CreateBox(grpRoundabout, "Monument_Obelisk", new Vector3(0f, 4.1f, 0f), new Vector3(1.1f, 6.0f, 1.1f), matMonument, true);
            CreateBox(grpRoundabout, "Monument_Cap", new Vector3(0f, 7.3f, 0f), new Vector3(1.35f, 0.4f, 1.35f), matBronze, true);

            var pfBench = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_BancoParque.prefab");
            var pfLamp = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_PosteLuz.prefab");
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                CreateStylizedTree(grpDressing, $"Plaza_Tree_{i}", new Vector3(Mathf.Cos(a) * 4.5f, 0.18f, Mathf.Sin(a) * 4.5f), 0.85f, matTrunk, matLeafUrbano, matLeafLight);
                float b = (i * 90f) * Mathf.Deg2Rad;
                PlacePrefab(grpRoundabout, $"Plaza_Bench_{i}", pfBench, new Vector3(Mathf.Cos(b) * 3.5f, 0.19f, Mathf.Sin(b) * 3.5f), i * 90f);
                PlacePrefab(grpRoundabout, $"Plaza_Lamp_{i}", pfLamp, new Vector3(Mathf.Cos(a) * 5.7f, 0.19f, Mathf.Sin(a) * 5.7f), -(i * 90f + 45f));
            }
        }

        // =========================================================================
        // 5. Manzanas / Veredas (Sidewalk_*) con chaflanes exactos en rotonda
        // =========================================================================
        private static void BuildBlocksAndSidewalks(
            GameObject parent,
            List<BlockRect> blocks,
            Material matComercial,
            Material matRicos,
            Material matPeligroso,
            Material matEstadio,
            Material matGrass,
            Material matRichGarden)
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                Material mat = matComercial;
                if (b.NeighborhoodId == "ricos") mat = matRicos;
                else if (b.NeighborhoodId == "peligroso") mat = matPeligroso;
                else if (b.NeighborhoodId == "estadio") mat = matEstadio;

                if (b.HasRoundaboutChamfer)
                {
                    CreateChamferedBlockSlab(parent, $"Sidewalk_Block_{b.Name}", b, CityLayoutSpec.RoundaboutOuterRadius, mat);
                }
                else if (b.Name == "R_NC")
                {
                    // R_NC rodea la Dársena VIP asfaltada (VipBayRect) dejando abertura vehicular en z ∈ [76..84]
                    var vip = CityLayoutSpec.VipBayRect;
                    const float vipOpenMinZ = 76.0f;
                    const float vipOpenMaxZ = 84.0f;
                    CreateBox(parent, "Sidewalk_Block_R_NC_South", new Vector3(b.CenterX, SidewalkTopY * 0.5f, (b.MinZ + vip.yMin) * 0.5f), new Vector3(b.WidthX, SidewalkTopY, vip.yMin - b.MinZ), mat, true);
                    CreateBox(parent, "Sidewalk_Block_R_NC_North", new Vector3(b.CenterX, SidewalkTopY * 0.5f, (vip.yMax + b.MaxZ) * 0.5f), new Vector3(b.WidthX, SidewalkTopY, b.MaxZ - vip.yMax), mat, true);
                    CreateBox(parent, "Sidewalk_Block_R_NC_West_S", new Vector3((b.MinX + vip.xMin) * 0.5f, SidewalkTopY * 0.5f, (vip.yMin + vipOpenMinZ) * 0.5f), new Vector3(vip.xMin - b.MinX, SidewalkTopY, vipOpenMinZ - vip.yMin), mat, true);
                    CreateBox(parent, "Sidewalk_Block_R_NC_West_N", new Vector3((b.MinX + vip.xMin) * 0.5f, SidewalkTopY * 0.5f, (vipOpenMaxZ + vip.yMax) * 0.5f), new Vector3(vip.xMin - b.MinX, SidewalkTopY, vip.yMax - vipOpenMaxZ), mat, true);
                    CreateBox(parent, "Sidewalk_Block_R_NC_East_S", new Vector3((vip.xMax + b.MaxX) * 0.5f, SidewalkTopY * 0.5f, (vip.yMin + vipOpenMinZ) * 0.5f), new Vector3(b.MaxX - vip.xMax, SidewalkTopY, vipOpenMinZ - vip.yMin), mat, true);
                    CreateBox(parent, "Sidewalk_Block_R_NC_East_N", new Vector3((vip.xMax + b.MaxX) * 0.5f, SidewalkTopY * 0.5f, (vipOpenMaxZ + vip.yMax) * 0.5f), new Vector3(b.MaxX - vip.xMax, SidewalkTopY, vip.yMax - vipOpenMaxZ), mat, true);
                }
                else
                {
                    CreateBox(
                        parent,
                        $"Sidewalk_Block_{b.Name}",
                        new Vector3(b.CenterX, SidewalkTopY * 0.5f, b.CenterZ),
                        new Vector3(b.WidthX, SidewalkTopY, b.DepthZ),
                        mat,
                        hasCollider: true);
                }

                // Rellenos verdes propios de Ricos y Plaza Barrial de Comercial
                if (b.Name == "U_SW")
                {
                    var p = CityLayoutSpec.PlazaUrbanoRect;
                    CreateBox(parent, "Sidewalk_U_SW_PlazaGrass", new Vector3(p.center.x, SidewalkTopY + 0.02f, p.center.y), new Vector3(p.width, 0.04f, p.height), matGrass, true);
                }
                else if (b.NeighborhoodId == "ricos" && b.Name != "R_NC")
                {
                    float margin = b.SidewalkWidth;
                    float gw = b.WidthX - margin * 2f;
                    float gd = b.DepthZ - margin * 2f;
                    if (gw > 2f && gd > 2f)
                    {
                        CreateBox(parent, $"Sidewalk_{b.Name}_Garden", new Vector3(b.CenterX, SidewalkTopY + 0.015f, b.CenterZ), new Vector3(gw, 0.03f, gd), matRichGarden, false);
                    }
                }
                else if (b.Name == "R_NC")
                {
                    // Parche verde fino alrededor de los edificios al Sur de la Dársena VIP
                    CreateBox(parent, "Sidewalk_R_NC_Garden", new Vector3(b.CenterX, SidewalkTopY + 0.015f, 62.5f), new Vector3(b.WidthX - b.SidewalkWidth * 2f, 0.03f, 14f), matRichGarden, false);
                }
            }
        }

        private static void CreateChamferedBlockSlab(GameObject parent, string name, BlockRect b, float rOuter, Material mat)
        {
            // Determinar el cuadrante de la esquina cercana a (0,0)
            float signX = b.CenterX < 0f ? -1f : 1f;
            float signZ = b.CenterZ < 0f ? -1f : 1f;

            // El punto donde el arco R = rOuter corta los bordes internos (x = signX * 6, z = signZ * 6)
            float ave = CityLayoutSpec.AvenueHalfWidth;
            float cut = Mathf.Sqrt(Mathf.Max(0.1f, rOuter * rOuter - ave * ave)); // ~13.75 m

            // Construir polígono CCW visto desde arriba (+Y)
            var poly = new List<Vector2>();
            // Empezar con las 3 esquinas lejanas + 2 puntos de corte + arco interior
            float innerX = signX < 0f ? b.MaxX : b.MinX;
            float outerX = signX < 0f ? b.MinX : b.MaxX;
            float innerZ = signZ < 0f ? b.MaxZ : b.MinZ;
            float outerZ = signZ < 0f ? b.MinZ : b.MaxZ;

            Vector2 pCutOnInnerX = new Vector2(innerX, signZ * cut); // sobre borde avenida NS
            Vector2 pFarInnerX = new Vector2(innerX, outerZ);
            Vector2 pFarOuter = new Vector2(outerX, outerZ);
            Vector2 pFarInnerZ = new Vector2(outerX, innerZ);
            Vector2 pCutOnInnerZ = new Vector2(signX * cut, innerZ); // sobre borde avenida EW

            poly.Add(pCutOnInnerX);
            poly.Add(pFarInnerX);
            poly.Add(pFarOuter);
            poly.Add(pFarInnerZ);
            poly.Add(pCutOnInnerZ);

            float angStart = Mathf.Atan2(pCutOnInnerZ.y, pCutOnInnerZ.x);
            float angEnd = Mathf.Atan2(pCutOnInnerX.y, pCutOnInnerX.x);
            float delta = Mathf.DeltaAngle(angStart * Mathf.Rad2Deg, angEnd * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            const int arcSegs = 12;
            for (int i = 1; i < arcSegs; i++)
            {
                float a = angStart + delta * (i / (float)arcSegs);
                poly.Add(new Vector2(Mathf.Cos(a) * rOuter, Mathf.Sin(a) * rOuter));
            }

            // Asegurar orientación CCW en XZ para normales hacia +Y
            if (SignedAreaXZ(poly) < 0f) poly.Reverse();

            Mesh mesh = ExtrudePolygonMesh(poly, 0f, SidewalkTopY);
            mesh.name = name + "_Mesh";

            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
        }

        private static float SignedAreaXZ(List<Vector2> poly)
        {
            float sum = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Count];
                sum += a.x * b.y - b.x * a.y;
            }
            return sum * 0.5f;
        }

        private static Mesh ExtrudePolygonMesh(List<Vector2> poly, float yBottom, float yTop)
        {
            // Triangulación simple ear-clipping para polígono cóncavo (esquina de rotonda)
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Cara superior
            int n = poly.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(poly[i].x, yTop, poly[i].y));
                uvs.Add(new Vector2(poly[i].x * 0.1f, poly[i].y * 0.1f));
            }

            var indices = new List<int>();
            for (int i = 0; i < n; i++) indices.Add(i);

            int guard = 0;
            while (indices.Count > 3 && guard < 200)
            {
                guard++;
                bool clipped = false;
                for (int i = 0; i < indices.Count; i++)
                {
                    int i0 = indices[(i - 1 + indices.Count) % indices.Count];
                    int i1 = indices[i];
                    int i2 = indices[(i + 1) % indices.Count];
                    Vector2 a = poly[i0], b = poly[i1], c = poly[i2];
                    if (Cross2D(b - a, c - a) <= 0.0001f) continue;

                    bool anyInside = false;
                    for (int j = 0; j < indices.Count; j++)
                    {
                        int k = indices[j];
                        if (k == i0 || k == i1 || k == i2) continue;
                        if (PointInTriangle(poly[k], a, b, c))
                        {
                            anyInside = true;
                            break;
                        }
                    }
                    if (anyInside) continue;

                    // Winding para normal +Y en Unity (LH): (a, c, b)
                    tris.Add(i0);
                    tris.Add(i2);
                    tris.Add(i1);
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (indices.Count == 3)
            {
                tris.Add(indices[0]);
                tris.Add(indices[2]);
                tris.Add(indices[1]);
            }

            // Paredes laterales (skirt)
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % n];
                int baseIdx = verts.Count;
                verts.Add(new Vector3(a.x, yTop, a.y));
                verts.Add(new Vector3(b.x, yTop, b.y));
                verts.Add(new Vector3(b.x, yBottom, b.y));
                verts.Add(new Vector3(a.x, yBottom, a.y));
                uvs.Add(new Vector2(0, 1));
                uvs.Add(new Vector2(1, 1));
                uvs.Add(new Vector2(1, 0));
                uvs.Add(new Vector2(0, 0));

                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 0);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 3);
            }

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float Cross2D(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross2D(b - a, p - a);
            float d2 = Cross2D(c - b, p - b);
            float d3 = Cross2D(a - c, p - c);
            return d1 >= 0f && d2 >= 0f && d3 >= 0f;
        }

        // =========================================================================
        // 6. Cordones 3D codificados por color + hidrantes rojos
        // =========================================================================
        private static int BuildColorCodedCurbsAndHydrants(
            GameObject grpCurbs,
            GameObject grpDressing,
            List<BlockRect> blocks,
            List<StreetZoneSpec> zoneSpecs,
            Material matGray,
            Material matYellow,
            Material matRed,
            Material matVip,
            Material matHydrant)
        {
            int hydrants = 0;

            // 1. Cordones perimetrales grises por cada bloque (cuidando chaflanes de rotonda)
            float ave = CityLayoutSpec.AvenueHalfWidth;
            float rOuter = CityLayoutSpec.RoundaboutOuterRadius;
            float cut = Mathf.Sqrt(Mathf.Max(0.1f, rOuter * rOuter - ave * ave));

            for (int i = 0; i < blocks.Count; i++)
            {
                var b = blocks[i];
                float ins = CurbThickness * 0.5f;

                float xMinStart = b.HasRoundaboutChamfer && b.CenterX > 0f && Mathf.Approximately(b.MinX, ave) ? Mathf.Max(b.MinX, cut) : b.MinX;
                float xMaxEnd = b.HasRoundaboutChamfer && b.CenterX < 0f && Mathf.Approximately(b.MaxX, -ave) ? Mathf.Min(b.MaxX, -cut) : b.MaxX;
                float zMinStart = b.HasRoundaboutChamfer && b.CenterZ > 0f && Mathf.Approximately(b.MinZ, ave) ? Mathf.Max(b.MinZ, cut) : b.MinZ;
                float zMaxEnd = b.HasRoundaboutChamfer && b.CenterZ < 0f && Mathf.Approximately(b.MaxZ, -ave) ? Mathf.Min(b.MaxZ, -cut) : b.MaxZ;

                // Borde Sur (minZ)
                float sX0 = (b.HasRoundaboutChamfer && b.CenterZ > 0f) ? xMinStart : b.MinX;
                float sX1 = (b.HasRoundaboutChamfer && b.CenterZ > 0f) ? xMaxEnd : b.MaxX;
                CreateCurbX(grpCurbs, $"Curb_{b.Name}_S", sX0, sX1, b.MinZ + ins, matGray);

                // Borde Norte (maxZ)
                float nX0 = (b.HasRoundaboutChamfer && b.CenterZ < 0f) ? xMinStart : b.MinX;
                float nX1 = (b.HasRoundaboutChamfer && b.CenterZ < 0f) ? xMaxEnd : b.MaxX;
                CreateCurbX(grpCurbs, $"Curb_{b.Name}_N", nX0, nX1, b.MaxZ - ins, matGray);

                // Borde Oeste (minX) y Borde Este (maxX) — dejar abertura vehicular z ∈ [76..84] en R_NC
                float wZ0 = (b.HasRoundaboutChamfer && b.CenterX > 0f) ? zMinStart : b.MinZ;
                float wZ1 = (b.HasRoundaboutChamfer && b.CenterX > 0f) ? zMaxEnd : b.MaxZ;
                float eZ0 = (b.HasRoundaboutChamfer && b.CenterX < 0f) ? zMinStart : b.MinZ;
                float eZ1 = (b.HasRoundaboutChamfer && b.CenterX < 0f) ? zMaxEnd : b.MaxZ;
                if (b.Name == "R_NC")
                {
                    CreateCurbZ(grpCurbs, "Curb_R_NC_W_S", wZ0, 76.0f, b.MinX + ins, matGray);
                    CreateCurbZ(grpCurbs, "Curb_R_NC_W_N", 84.0f, wZ1, b.MinX + ins, matGray);
                    CreateCurbZ(grpCurbs, "Curb_R_NC_E_S", eZ0, 76.0f, b.MaxX - ins, matGray);
                    CreateCurbZ(grpCurbs, "Curb_R_NC_E_N", 84.0f, eZ1, b.MaxX - ins, matGray);
                }
                else
                {
                    CreateCurbZ(grpCurbs, $"Curb_{b.Name}_W", wZ0, wZ1, b.MinX + ins, matGray);
                    CreateCurbZ(grpCurbs, $"Curb_{b.Name}_E", eZ0, eZ1, b.MaxX - ins, matGray);
                }

                // Arco de cordón en chaflán de rotonda
                if (b.HasRoundaboutChamfer)
                {
                    float signX = b.CenterX < 0f ? -1f : 1f;
                    float signZ = b.CenterZ < 0f ? -1f : 1f;
                    Vector2 p0 = new Vector2(signX * cut, signZ * ave);
                    Vector2 p1 = new Vector2(signX * ave, signZ * cut);
                    float a0 = Mathf.Atan2(p0.y, p0.x);
                    float a1 = Mathf.Atan2(p1.y, p1.x);
                    float d = Mathf.DeltaAngle(a0 * Mathf.Rad2Deg, a1 * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    const int segs = 10;
                    for (int s = 0; s < segs; s++)
                    {
                        float t0 = a0 + d * (s / (float)segs);
                        float t1 = a0 + d * ((s + 1) / (float)segs);
                        float tm = (t0 + t1) * 0.5f;
                        Vector2 q0 = new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)) * (rOuter + ins);
                        Vector2 q1 = new Vector2(Mathf.Cos(t1), Mathf.Sin(t1)) * (rOuter + ins);
                        float segLen = Vector2.Distance(q0, q1) + 0.08f;
                        var go = CreateBox(
                            grpCurbs,
                            $"Curb_{b.Name}_Chamfer_{s}",
                            new Vector3(Mathf.Cos(tm) * (rOuter + ins), CurbHeight * 0.5f + 0.01f, Mathf.Sin(tm) * (rOuter + ins)),
                            new Vector3(segLen, CurbHeight, CurbThickness),
                            matGray,
                            true);
                        go.transform.rotation = Quaternion.Euler(0f, -tm * Mathf.Rad2Deg + 90f, 0f);
                    }
                }
            }

            // 2. Cordón verde VIP en Dársena de Ricos (borde Sur de VipBayRect)
            var vip = CityLayoutSpec.VipBayRect;
            CreateCurbX(grpCurbs, "Curb_Ricos_VIP_Green", vip.xMin, vip.xMax, vip.yMin - 0.16f, matVip);

            // 3. Cordones rojos/amarillos puntuales sincronizados 1:1 con StreetZone.specialZones + hidrantes
            for (int i = 0; i < zoneSpecs.Count; i++)
            {
                var zs = zoneSpecs[i];
                float curbOffsetFromPark = zs.IsInternalStreet
                    ? (CityLayoutSpec.InternalHalfWidth - CityLayoutSpec.InternalParkCenterOffset)
                    : (CityLayoutSpec.AvenueHalfWidth - CityLayoutSpec.AvenueParkCenterOffset);

                for (int j = 0; j < zs.SpecialZones.Length; j++)
                {
                    var seg = zs.SpecialZones[j];
                    float len = seg.EndMeters - seg.StartMeters;
                    if (len < 0.5f) continue;

                    float midM = (seg.StartMeters + seg.EndMeters) * 0.5f;
                    // Sobre el cordón (ligeramente elevado +0.015 m sobre el cordón gris base para visibilidad limpia sin z-fighting)
                    Vector3 pos = zs.CurbMetersToWorld(midM, curbOffsetFromPark + CurbThickness * 0.5f);
                    pos.y = CurbHeight * 0.5f + 0.025f;

                    bool isRed = seg.ZoneType == CurbZoneType.NoParking;
                    Material segMat = isRed ? matRed : matYellow;
                    var go = CreateBox(
                        grpCurbs,
                        $"Curb_{zs.ZoneId}_{(isRed ? "Red" : "Yellow")}_{j}",
                        pos,
                        new Vector3(CurbThickness + 0.06f, CurbHeight + 0.02f, len),
                        segMat,
                        false);
                    go.transform.rotation = Quaternion.Euler(0f, zs.YawDegrees, 0f);

                    if (isRed)
                    {
                        Vector3 hydPos = zs.CurbMetersToWorld(midM, curbOffsetFromPark + 0.72f);
                        hydPos.y = SidewalkTopY;
                        CreateFireHydrant(grpDressing, $"Hydrant_{zs.ZoneId}_{j}", hydPos, matHydrant);
                        hydrants++;
                    }
                }
            }

            return hydrants;
        }

        private static void CreateCurbX(GameObject parent, string name, float x0, float x1, float z, Material mat)
        {
            float len = x1 - x0;
            if (len < 0.5f) return;
            CreateBox(parent, name, new Vector3((x0 + x1) * 0.5f, CurbHeight * 0.5f + 0.01f, z), new Vector3(len, CurbHeight, CurbThickness), mat, true);
        }

        private static void CreateCurbZ(GameObject parent, string name, float z0, float z1, float x, Material mat)
        {
            float len = z1 - z0;
            if (len < 0.5f) return;
            CreateBox(parent, name, new Vector3(x, CurbHeight * 0.5f + 0.01f, (z0 + z1) * 0.5f), new Vector3(CurbThickness, CurbHeight, len), mat, true);
        }

        // =========================================================================
        // 7. Pintura horizontal en el 100% de las calles
        // =========================================================================
        private static void BuildRoadMarkings(GameObject parent, Material matYellow, Material matWhite, Material matVip)
        {
            float ro = CityLayoutSpec.RoundaboutOuterRadius;
            float ix = CityLayoutSpec.InnerBoundX;
            float iz = CityLayoutSpec.InnerBoundZ;
            float dy = CityLayoutSpec.AvenueDoubleYellowOffset;

            // --- Avenidas: doble amarilla + líneas delimitadoras de estacionamiento + flechas ---
            CreateDoubleYellowX(parent, "DY_EW_W", -ix + 1f, -ro - 4.5f, 0f, dy, matYellow);
            CreateDoubleYellowX(parent, "DY_EW_E", ro + 4.5f, ix - 1f, 0f, dy, matYellow);
            CreateDoubleYellowZ(parent, "DY_NS_S", -iz + 1f, -ro - 4.5f, 0f, dy, matYellow);
            CreateDoubleYellowZ(parent, "DY_NS_N", ro + 4.5f, iz - 1f, 0f, dy, matYellow);

            // Delimitadores blancos de franja de estacionamiento en avenidas (±3.60 m)
            float parkLineAve = 3.60f;
            CreateDashedLineX(parent, "ParkLine_EW_WN", -ix + 4f, -ro - 5f, parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineX(parent, "ParkLine_EW_WS", -ix + 4f, -ro - 5f, -parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineX(parent, "ParkLine_EW_EN", ro + 5f, ix - 4f, parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineX(parent, "ParkLine_EW_ES", ro + 5f, ix - 4f, -parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineZ(parent, "ParkLine_NS_NW", ro + 5f, iz - 4f, -parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineZ(parent, "ParkLine_NS_NE", ro + 5f, iz - 4f, parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineZ(parent, "ParkLine_NS_SW", -iz + 4f, -ro - 5f, -parkLineAve, matWhite, 2.5f, 2.0f);
            CreateDashedLineZ(parent, "ParkLine_NS_SE", -iz + 4f, -ro - 5f, parkLineAve, matWhite, 2.5f, 2.0f);

            // Flechas en avenidas (±2.0 m)
            float dl = CityLayoutSpec.AvenueDriveLaneOffset;
            CreateLaneArrow(parent, "Arr_EW_W_E", new Vector3(-50f, PaintY, -dl), 90f, matWhite);
            CreateLaneArrow(parent, "Arr_EW_W_W", new Vector3(-50f, PaintY, dl), 270f, matWhite);
            CreateLaneArrow(parent, "Arr_EW_E_E", new Vector3(50f, PaintY, -dl), 90f, matWhite);
            CreateLaneArrow(parent, "Arr_EW_E_W", new Vector3(50f, PaintY, dl), 270f, matWhite);
            CreateLaneArrow(parent, "Arr_NS_N_N", new Vector3(dl, PaintY, 49.5f), 0f, matWhite);
            CreateLaneArrow(parent, "Arr_NS_N_S", new Vector3(-dl, PaintY, 49.5f), 180f, matWhite);
            CreateLaneArrow(parent, "Arr_NS_S_N", new Vector3(dl, PaintY, -49.5f), 0f, matWhite);
            CreateLaneArrow(parent, "Arr_NS_S_S", new Vector3(-dl, PaintY, -49.5f), 180f, matWhite);

            // Sendas peatonales y stop lines en las 4 bocas de la rotonda
            CreateCrosswalkZ(parent, "CW_Rot_W", -ro - 2.2f, 0f, CityLayoutSpec.AvenueWidth, matWhite);
            CreateCrosswalkZ(parent, "CW_Rot_E", ro + 2.2f, 0f, CityLayoutSpec.AvenueWidth, matWhite);
            CreateCrosswalkX(parent, "CW_Rot_N", 0f, ro + 2.2f, CityLayoutSpec.AvenueWidth, matWhite);
            CreateCrosswalkX(parent, "CW_Rot_S", 0f, -ro - 2.2f, CityLayoutSpec.AvenueWidth, matWhite);

            CreateStrip(parent, "Stop_Rot_W", new Vector3(-ro - 4.4f, PaintY, -2.5f), new Vector3(0.42f, 0.02f, 4.6f), matWhite);
            CreateStrip(parent, "Stop_Rot_E", new Vector3(ro + 4.4f, PaintY, 2.5f), new Vector3(0.42f, 0.02f, 4.6f), matWhite);
            CreateStrip(parent, "Stop_Rot_N", new Vector3(-2.5f, PaintY, ro + 4.4f), new Vector3(4.6f, 0.02f, 0.42f), matWhite);
            CreateStrip(parent, "Stop_Rot_S", new Vector3(2.5f, PaintY, -ro - 4.4f), new Vector3(4.6f, 0.02f, 0.42f), matWhite);

            // --- Anillo perimetral: línea discontinua amarilla ---
            CreateDashedLineX(parent, "RingDash_N", -CityLayoutSpec.RingCenterX + 8f, CityLayoutSpec.RingCenterX - 8f, CityLayoutSpec.RingCenterZ, matYellow, 4f, 4f);
            CreateDashedLineX(parent, "RingDash_S", -CityLayoutSpec.RingCenterX + 8f, CityLayoutSpec.RingCenterX - 8f, -CityLayoutSpec.RingCenterZ, matYellow, 4f, 4f);
            CreateDashedLineZ(parent, "RingDash_W", -CityLayoutSpec.RingCenterZ + 8f, CityLayoutSpec.RingCenterZ - 8f, -CityLayoutSpec.RingCenterX, matYellow, 4f, 4f);
            CreateDashedLineZ(parent, "RingDash_E", -CityLayoutSpec.RingCenterZ + 8f, CityLayoutSpec.RingCenterZ - 8f, CityLayoutSpec.RingCenterX, matYellow, 4f, 4f);

            // --- Calles internas mano única: línea blanca separando estacionamiento + flechas + sendas en extremos ---
            var roads = CityLayoutSpec.GetAllRoads();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                if (r.Kind != RoadKind.InternalOneWay) continue;

                float yaw = r.OneWay == OneWayDirection.North ? 0f
                    : r.OneWay == OneWayDirection.South ? 180f
                    : r.OneWay == OneWayDirection.East ? 90f : 270f;

                Vector3 fwd = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                Vector3 right = new Vector3(Mathf.Cos(yaw * Mathf.Deg2Rad), 0f, -Mathf.Sin(yaw * Mathf.Deg2Rad));

                bool isNS = r.OneWay == OneWayDirection.North || r.OneWay == OneWayDirection.South;
                float length = isNS ? r.DepthZ : r.WidthX;

                // Separador discontinuo de estacionamiento a +2.10 m hacia el cordón derecho
                if (isNS)
                {
                    float xLine = r.CenterX + right.x * 2.10f;
                    CreateDashedLineZ(parent, $"ParkDash_{r.Name}", r.MinZ + 4f, r.MaxZ - 4f, xLine, matWhite, 2.2f, 1.8f);
                    // Sendas en ambos extremos
                    CreateCrosswalkX(parent, $"CW_{r.Name}_S", r.CenterX, r.MinZ + 1.8f, CityLayoutSpec.InternalStreetWidth, matWhite);
                    CreateCrosswalkX(parent, $"CW_{r.Name}_N", r.CenterX, r.MaxZ - 1.8f, CityLayoutSpec.InternalStreetWidth, matWhite);
                }
                else
                {
                    float zLine = r.CenterZ + right.z * 2.10f;
                    CreateDashedLineX(parent, $"ParkDash_{r.Name}", r.MinX + 4f, r.MaxX - 4f, zLine, matWhite, 2.2f, 1.8f);
                    CreateCrosswalkZ(parent, $"CW_{r.Name}_W", r.MinX + 1.8f, r.CenterZ, CityLayoutSpec.InternalStreetWidth, matWhite);
                    CreateCrosswalkZ(parent, $"CW_{r.Name}_E", r.MaxX - 1.8f, r.CenterZ, CityLayoutSpec.InternalStreetWidth, matWhite);
                }

                // Flechas blancas sobre el carril libre de paso (-2.15 m) al inicio y mitad de cada tramo
                float through = CityLayoutSpec.InternalThroughLaneOffset;
                int arrowCount = Mathf.Max(2, Mathf.FloorToInt(length / 28f));
                for (int a = 0; a < arrowCount; a++)
                {
                    float t = (a + 0.5f) / arrowCount;
                    Vector3 basePos = new Vector3(r.CenterX, PaintY, r.CenterZ) + fwd * Mathf.Lerp(-length * 0.4f, length * 0.4f, t) + right * through;
                    CreateLaneArrow(parent, $"Arr_{r.Name}_{a}", basePos, yaw, matWhite);
                }
            }

            // --- Dársena VIP (Ricos): borde verde + 4 cajones en batería ---
            var vip = CityLayoutSpec.VipBayRect;
            CreateStrip(parent, "VIP_Border_S", new Vector3(vip.center.x, PaintY, vip.yMin + 0.2f), new Vector3(vip.width, 0.02f, 0.35f), matVip);
            for (int k = 0; k <= 4; k++)
            {
                float x = Mathf.Lerp(vip.xMin + 1.2f, vip.xMax - 1.2f, k / 4f);
                CreateStrip(parent, $"VIP_BayDiv_{k}", new Vector3(x, PaintY, vip.yMin + 4.5f), new Vector3(0.22f, 0.02f, 7.5f), matWhite);
            }

            // --- Playa de estacionamiento Estadio ---
            var lot = CityLayoutSpec.StadiumParkingLotRect;
            for (int r = 0; r < 5; r++)
            {
                float z = lot.yMin + 9f + r * 12.5f;
                CreateStrip(parent, $"Estadio_LotLine_{r}", new Vector3(lot.center.x + 3.5f, PaintY, z), new Vector3(lot.width - 12f, 0.02f, 0.26f), matWhite);
            }
            CreateLaneArrow(parent, "Arr_Estadio_AccN", new Vector3(CityLayoutSpec.EstadioAccessCenterX, PaintY, -10.5f), 180f, matWhite);
            CreateLaneArrow(parent, "Arr_Estadio_AccS", new Vector3(CityLayoutSpec.EstadioAccessCenterX, PaintY, -88.5f), 180f, matWhite);
        }

        // =========================================================================
        // 8. Carteles verticales con texturas PNG legibles
        // =========================================================================
        private static void BuildVerticalSigns(
            GameObject parent,
            List<StreetZoneSpec> zoneSpecs,
            Material matPole,
            Material matP,
            Material matNoPark,
            Material matOneWay,
            Material matWrongWay,
            Material matVip)
        {
            // P / NoPark en cada StreetZone
            for (int i = 0; i < zoneSpecs.Count; i++)
            {
                var zs = zoneSpecs[i];
                float curbOff = zs.IsInternalStreet
                    ? (CityLayoutSpec.InternalHalfWidth - CityLayoutSpec.InternalParkCenterOffset)
                    : (CityLayoutSpec.AvenueHalfWidth - CityLayoutSpec.AvenueParkCenterOffset);

                Vector3 pPos = zs.CurbMetersToWorld(4.0f, curbOff + 0.85f);
                pPos.y = SidewalkTopY;
                CreateVerticalSign(parent, $"Sign_P_{zs.ZoneId}", pPos, zs.YawDegrees + 180f, matPole, matP);

                for (int j = 0; j < zs.SpecialZones.Length; j++)
                {
                    var seg = zs.SpecialZones[j];
                    float midM = (seg.StartMeters + seg.EndMeters) * 0.5f;
                    float signM = midM + 1.4f <= zs.CurbLengthMeters - 0.5f ? midM + 1.4f : midM - 1.4f;
                    Vector3 npPos = zs.CurbMetersToWorld(signM, curbOff + 0.85f);
                    npPos.y = SidewalkTopY;
                    CreateVerticalSign(parent, $"Sign_NoPark_{zs.ZoneId}_{j}", npPos, zs.YawDegrees + 180f, matPole, matNoPark);
                }
            }

            // Carteles de sentido único / contramano en entradas de calles internas
            var roads = CityLayoutSpec.GetAllRoads();
            for (int i = 0; i < roads.Count; i++)
            {
                var r = roads[i];
                if (r.Kind != RoadKind.InternalOneWay) continue;
                bool isNS = r.OneWay == OneWayDirection.North || r.OneWay == OneWayDirection.South;
                if (isNS)
                {
                    bool north = r.OneWay == OneWayDirection.North;
                    Vector3 entryPos = new Vector3(r.CenterX + CityLayoutSpec.InternalHalfWidth + 0.65f, SidewalkTopY, north ? r.MinZ + 2.5f : r.MaxZ - 2.5f);
                    Vector3 wrongPos = new Vector3(r.CenterX - CityLayoutSpec.InternalHalfWidth - 0.65f, SidewalkTopY, north ? r.MaxZ - 2.5f : r.MinZ + 2.5f);
                    CreateVerticalSign(parent, $"Sign_OneWay_{r.Name}", entryPos, north ? 0f : 180f, matPole, matOneWay);
                    CreateVerticalSign(parent, $"Sign_WrongWay_{r.Name}", wrongPos, north ? 180f : 0f, matPole, matWrongWay);
                }
                else
                {
                    bool east = r.OneWay == OneWayDirection.East;
                    Vector3 entryPos = new Vector3(east ? r.MinX + 2.5f : r.MaxX - 2.5f, SidewalkTopY, r.CenterZ - CityLayoutSpec.InternalHalfWidth - 0.65f);
                    Vector3 wrongPos = new Vector3(east ? r.MaxX - 2.5f : r.MinX + 2.5f, SidewalkTopY, r.CenterZ + CityLayoutSpec.InternalHalfWidth + 0.65f);
                    CreateVerticalSign(parent, $"Sign_OneWay_{r.Name}", entryPos, east ? 90f : 270f, matPole, matOneWay);
                    CreateVerticalSign(parent, $"Sign_WrongWay_{r.Name}", wrongPos, east ? 270f : 90f, matPole, matWrongWay);
                }
            }

            // Cartel VIP en R_NC
            var vip = CityLayoutSpec.VipBayRect;
            CreateVerticalSign(parent, "Sign_VIP_Ricos_Darsena", new Vector3(vip.center.x, SidewalkTopY, vip.yMin - 0.8f), 180f, matPole, matVip);
        }

        // =========================================================================
        // 9. Edificios 3D reales 1:1 alineados a la línea municipal
        // =========================================================================
        private static int BuildBuildings(
            GameObject grpBuildings,
            GameObject grpDressing,
            Material matPitch,
            Material matWhite,
            Material matStadiumWall,
            Material matStadiumRim,
            Material matRoof,
            Material matYellow,
            Material matCafeWood,
            Material matChalkboard)
        {
            // Cargar prefabs reales
            var uDeptoA = LoadPrefab("Urbano/Bld_DeptoUrbano_A");
            var uDeptoB = LoadPrefab("Urbano/Bld_DeptoUrbano_B");
            var uDeptoC = LoadPrefab("Urbano/Bld_DeptoUrbano_C");
            var uLocalA = LoadPrefab("Urbano/Bld_LocalComercial_A");
            var uLocalB = LoadPrefab("Urbano/Bld_LocalComercial_B");
            var uCafe = LoadPrefab("Urbano/Bld_CafeteriaUrbana");
            var uAlmacen = LoadPrefab("Urbano/Bld_AlmacenMalaFama");
            var uContacto = LoadPrefab("Urbano/Bld_ContactoEsquina");
            var uFeria = LoadPrefab("Urbano/Bld_FeriaPuesto");
            var uComisaria = LoadPrefab("Urbano/Bld_Comisaria");

            var rTorre = LoadPrefab("Ricos/Bld_TorreResidencial");
            var rMansionA = LoadPrefab("Ricos/Bld_Mansion_A");
            var rMansionB = LoadPrefab("Ricos/Bld_Mansion_B");
            var rCafeCheto = LoadPrefab("Ricos/Bld_CafeCheto");
            var rGarita = LoadPrefab("Ricos/Bld_GaritaSeguridad");

            var pBolicheA = LoadPrefab("Peligroso/Bld_BolicheNocturno_A");
            var pBolicheB = LoadPrefab("Peligroso/Bld_BolicheNocturno_B");
            var pCasaA = LoadPrefab("Peligroso/Bld_CasaDeteriorada_A");
            var pCasaB = LoadPrefab("Peligroso/Bld_CasaDeteriorada_B");
            var pGarito = LoadPrefab("Peligroso/Bld_GaritoClandestino");
            var pReducidor = LoadPrefab("Peligroso/Bld_KioscoReducidor");

            var eFachada = LoadPrefab("Estadio/Bld_EstadioFachada");
            var eGalpon = LoadPrefab("Estadio/Bld_GalponEstadio");
            var eChori = LoadPrefab("Estadio/Bld_PuestoChoripan");

            // Asegurar contenedor CityWorldRoot/Environment_Buildings3D con >= 25 Bld3D_* sólidos (para SceneVisualSwapIntegrityTests)
            var cityWorldRoot = GameObject.Find("CityWorldRoot");
            if (cityWorldRoot == null)
            {
                cityWorldRoot = new GameObject("CityWorldRoot");
            }
            var envBuildings3D = cityWorldRoot.transform.Find("Environment_Buildings3D")?.gameObject;
            if (envBuildings3D == null)
            {
                envBuildings3D = new GameObject("Environment_Buildings3D");
                envBuildings3D.transform.SetParent(cityWorldRoot.transform, false);
            }
            else
            {
                for (int i = envBuildings3D.transform.childCount - 1; i >= 0; i--)
                {
                    Undo.DestroyObjectImmediate(envBuildings3D.transform.GetChild(i).gameObject);
                }
            }

            var gRicos = CreateGroup(grpBuildings, "Ricos");
            var gPeligroso = CreateGroup(grpBuildings, "Peligroso");
            var gEstadio = CreateGroup(grpBuildings, "Estadio");

            int bld3DCount = 0;
            float swU = CityLayoutSpec.SidewalkComercial;
            float swR = CityLayoutSpec.SidewalkRicos;
            float swP = CityLayoutSpec.SidewalkPeligroso;
            float swE = CityLayoutSpec.SidewalkEstadio;

            GameObject[] uPool = { uDeptoA, uLocalA, uDeptoB, uLocalB, uDeptoC };

            // --- NO · COMERCIAL (colocados dentro de Environment_Buildings3D como Bld3D_*) ---
            // U_SC [-62.0..-38.5, 6..45] — frente ESTE mira hacia cuadra_1 (Urb_NS_East, x=-38.5)
            // Ordenados desde Sur a Norte, 4 edificios pared con pared
            GameObject[] uScEast = { uAlmacen, uCafe, uLocalA, uContacto };
            for (int r = 0; r < 4; r++)
            {
                float z = 13.25f + r * 8.15f;
                var go = PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_SC_E_{r}", uScEast[r], -38.5f, Vector3.left, swU, z, 270f);
                if (go != null) bld3DCount++;
                // Mesitas y pizarra frente a la Cafetería Urbana
                if (uScEast[r] == uCafe)
                {
                    CreateCafeTablesAndChalkboard(grpDressing, new Vector3(-38.5f - 2.1f, SidewalkTopY, z), matCafeWood, matChalkboard);
                }
            }
            // U_SC — frente OESTE mira hacia cuadra_2 (Urb_NS_West, x=-62.0)
            for (int r = 0; r < 4; r++)
            {
                float z = 13.5f + r * 8.0f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_SC_W_{r}", uPool[r % uPool.Length], -62.0f, Vector3.right, swU, z, 90f) != null) bld3DCount++;
            }

            // U_SE [-29.5..-6.0, 6..45] — frente OESTE mira hacia cuadra_1 (x=-29.5); respetar chaflán en esquina SO (z < 18.5)
            for (int r = 0; r < 3; r++)
            {
                float z = 20.5f + r * 8.2f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_SE_W_{r}", uPool[(r + 1) % uPool.Length], -29.5f, Vector3.right, swU, z, 90f) != null) bld3DCount++;
            }
            // U_SE — frente ESTE mira hacia Av_NS_North (x=-6.0)
            for (int r = 0; r < 3; r++)
            {
                float z = 20.5f + r * 8.2f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_SE_E_{r}", uPool[(r + 2) % uPool.Length], -6.0f, Vector3.left, swU, z, 270f) != null) bld3DCount++;
            }

            // U_SW [-94.5..-71.0, 6..45] — Plaza al Oeste + Feria + tira comercial al Este (mirando a cuadra_2, x=-71.0)
            var feriaGo = PlaceBuildingFlushToSidewalk(envBuildings3D, "Bld3D_U_SW_Feria", uFeria, -94.5f, Vector3.right, 5.5f, 25.5f, 270f);
            if (feriaGo != null)
            {
                var fp = feriaGo.transform.position;
                feriaGo.transform.position = new Vector3(fp.x, SidewalkTopY + 0.04f, fp.z);
                bld3DCount++;
            }
            for (int r = 0; r < 4; r++)
            {
                float z = 13.5f + r * 8.0f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_SW_E_{r}", uPool[(r + 3) % uPool.Length], -71.0f, Vector3.left, swU, z, 270f) != null) bld3DCount++;
            }

            // U_NC [-62.0..-38.5, 54..93] — frente ESTE mira hacia cuadra_3 (Urb_NS_East tramo Norte, x=-38.5)
            for (int r = 0; r < 4; r++)
            {
                float z = 61.5f + r * 8.0f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_NC_E_{r}", uPool[(r + 1) % uPool.Length], -38.5f, Vector3.left, swU, z, 270f) != null) bld3DCount++;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_NC_W_{r}", uPool[(r + 4) % uPool.Length], -62.0f, Vector3.right, swU, z, 90f) != null) bld3DCount++;
            }

            // U_NW [-94.5..-71.0, 54..93]
            for (int r = 0; r < 4; r++)
            {
                float z = 61.5f + r * 8.0f;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_NW_E_{r}", uPool[r % uPool.Length], -71.0f, Vector3.left, swU, z, 270f) != null) bld3DCount++;
                if (PlaceBuildingFlushToSidewalk(envBuildings3D, $"Bld3D_U_NW_W_{r}", uPool[(r + 2) % uPool.Length], -94.5f, Vector3.right, swU, z, 90f) != null) bld3DCount++;
            }

            // U_NE [-29.5..-6.0, 54..93] — Comisaría en lote propio mirando a Av_NS_North (x=-6.0) + edificios al Norte
            if (PlaceBuildingFlushToSidewalk(envBuildings3D, "Bld3D_U_NE_Comisaria", uComisaria, -6.0f, Vector3.left, swU, 66.0f, 270f) != null) bld3DCount++;
            if (PlaceBuildingFlushToSidewalk(envBuildings3D, "Bld3D_U_NE_N0", uDeptoA, -6.0f, Vector3.left, swU, 82.0f, 270f) != null) bld3DCount++;
            if (PlaceBuildingFlushToSidewalk(envBuildings3D, "Bld3D_U_NE_W0", uLocalB, -29.5f, Vector3.right, swU, 82.0f, 90f) != null) bld3DCount++;

            // Asegurar que cada Bld3D_* bajo Environment_Buildings3D tenga al menos 1 BoxCollider sólido habilitado
            EnsureSolidBoxColliders(envBuildings3D);

            // --- NE · RICOS ---
            // R_SW [6.0..29.5, 6..45] (chaflán en esquina SO)
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SW_CafeCheto", rCafeCheto, 29.5f, Vector3.left, swR, 26.0f, 270f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SW_Garita", rGarita, 29.5f, Vector3.left, swR, 38.0f, 270f);
            // R_SC [38.5..62.0, 6..45]
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SC_MansionN", rMansionA, 45.0f, Vector3.back, swR, 50.25f, 180f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SC_MansionS", rMansionB, 6.0f, Vector3.forward, swR, 50.25f, 0f);
            // R_SE [71.0..94.5, 6..45]
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SE_TorreN", rTorre, 71.0f, Vector3.right, swR, 34f, 90f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_SE_TorreS", rTorre, 71.0f, Vector3.right, swR, 17f, 90f);
            // R_NW [6.0..29.5, 54..93]
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NW_TorreN", rTorre, 6.0f, Vector3.right, swR, 82f, 90f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NW_TorreS", rTorre, 6.0f, Vector3.right, swR, 64f, 90f);
            // R_NC [38.5..62.0, 54..93] — Dársena VIP al norte (z=72..88); CafeCheto + Garita al sur mirando Norte
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NC_CafeCheto", rCafeCheto, 72.0f, Vector3.back, 1.5f, 46.5f, 180f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NC_Garita", rGarita, 72.0f, Vector3.back, 1.5f, 56.5f, 180f);
            // R_NE [71.0..94.5, 54..93]
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NE_MansionN", rMansionB, 71.0f, Vector3.right, swR, 82f, 90f);
            PlaceBuildingFlushToSidewalk(gRicos, "Bld_R_NE_MansionS", rMansionA, 71.0f, Vector3.right, swR, 64f, 90f);

            // --- SO · PELIGROSO (6 manzanas completas incluyendo P_NE y P_SW 33.5×39 m) ---
            GameObject[] pPool = { pCasaA, pCasaB };
            // P_NW [-94.5..-71.0, -45..-6]
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_NW_BolicheA", pBolicheA, -6.0f, Vector3.back, swP, -82.5f, 180f);
            for (int r = 0; r < 2; r++)
            {
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_NW_W_{r}", pPool[r], -94.5f, Vector3.right, swP, -36f + r * 9f, 90f);
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_NW_E_{r}", pPool[(r + 1) % 2], -71.0f, Vector3.left, swP, -36f + r * 9f, 270f);
            }
            // P_NC [-62.0..-38.5, -45..-6]
            for (int r = 0; r < 4; r++)
            {
                float z = -38.5f + r * 8.2f;
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_NC_W_{r}", pPool[r % 2], -62.0f, Vector3.right, swP, z, 90f);
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_NC_E_{r}", pPool[(r + 1) % 2], -38.5f, Vector3.left, swP, z, 270f);
            }
            // P_NE [-29.5..-6.0, -45..-6] — COMPLETA (cero baldío!)
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_NE_BolicheB", pBolicheB, -29.5f, Vector3.right, swP, -22.0f, 90f);
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_NE_CasaW0", pCasaA, -29.5f, Vector3.right, swP, -37.0f, 90f);
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_NE_CasaE0", pCasaB, -6.0f, Vector3.left, swP, -24.0f, 270f);
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_NE_CasaE1", pCasaA, -6.0f, Vector3.left, swP, -36.0f, 270f);

            // P_SW [-94.5..-61.0, -93..-54] — Garito Clandestino (frente Norte hacia Pel_EW_Mid) + Kiosco Reducidor al lado + callejón trasero hacia Pel_NS_West_S
            Vector3 garitoTargetPos = new Vector3(-78.5f, SidewalkTopY, -54.0f - swP - 5.36f);
            PlacePrefab(gPeligroso, "Bld_GaritoClandestino", pGarito, garitoTargetPos, 180f);
            if (FindAnywhere("Bld_KioscoReducidor") == null)
            {
                PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_KioscoReducidor_Ref", pReducidor, -54.0f, Vector3.back, swP, -67.5f, 180f);
            }
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_SW_CasaS0", pCasaA, -93.0f, Vector3.forward, swP, -86.0f, 0f);
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_SW_CasaS1", pCasaB, -93.0f, Vector3.forward, swP, -77.0f, 0f);
            PlaceBuildingFlushToSidewalk(gPeligroso, "Bld_P_SW_CasaS2", pCasaA, -93.0f, Vector3.forward, swP, -68.0f, 0f);

            // P_SC [-52.0..-38.5, -93..-54]
            for (int r = 0; r < 4; r++)
            {
                float z = -86.0f + r * 8.2f;
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_SC_E_{r}", pPool[r % 2], -38.5f, Vector3.left, swP, z, 270f);
            }
            // P_SE [-29.5..-6.0, -93..-54]
            for (int r = 0; r < 4; r++)
            {
                float z = -86.0f + r * 8.2f;
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_SE_W_{r}", pPool[(r + 1) % 2], -29.5f, Vector3.right, swP, z, 90f);
                PlaceBuildingFlushToSidewalk(gPeligroso, $"Bld_P_SE_E_{r}", pPool[r % 2], -6.0f, Vector3.left, swP, z, 270f);
            }

            // --- SE · ESTADIO ---
            // E_WestStrip [6.0..20.5, -93..-6] — Galpón y Puesto de Choripán mirando Oeste hacia Av_NS_South (zone_estadio_02)
            PlaceBuildingFlushToSidewalk(gEstadio, "Bld_E_Galpon", eGalpon, 6.0f, Vector3.right, swE, -37.0f, 90f);
            PlaceBuildingFlushToSidewalk(gEstadio, "Bld_E_Chori_W", eChori, 6.0f, Vector3.right, swE, -24.5f, 90f);
            PlaceBuildingFlushToSidewalk(gEstadio, "Bld_E_Chori_SW", eChori, 6.0f, Vector3.right, swE, -62.0f, 90f);

            // Complejo Estadio [60.5..94.5, -93..-6]
            var stad = CityLayoutSpec.StadiumComplexRect;
            var pitch = CityLayoutSpec.StadiumPitchRect;
            float ex = pitch.center.x, ez = pitch.center.y;
            CreateBox(gEstadio, "Estadio_Cancha", new Vector3(ex, SidewalkTopY + 0.08f, ez), new Vector3(pitch.width, 0.16f, pitch.height), matPitch, true);
            CreateBox(gEstadio, "Estadio_LineaMedia", new Vector3(ex, SidewalkTopY + 0.18f, ez), new Vector3(pitch.width - 0.5f, 0.04f, 0.45f), matWhite, false);
            // Tribuna oeste partida en dos alas (N y S) para no solapar el BoxCollider de Bld_Estadio_Fachada
            float wingZ = Mathf.Max(4f, (pitch.height + 10f - 26f) * 0.5f);
            float wingCenterOffset = 13f + wingZ * 0.5f;
            CreateBox(gEstadio, "Estadio_Tribuna_W_N", new Vector3(pitch.xMin - 3.0f, 6.0f, ez + wingCenterOffset), new Vector3(5.5f, 12f, wingZ), matStadiumWall, true);
            CreateBox(gEstadio, "Estadio_Tribuna_W_S", new Vector3(pitch.xMin - 3.0f, 6.0f, ez - wingCenterOffset), new Vector3(5.5f, 12f, wingZ), matStadiumWall, true);
            CreateBox(gEstadio, "Estadio_Tribuna_E", new Vector3(pitch.xMax + 3.0f, 6.0f, ez), new Vector3(5.5f, 12f, pitch.height + 10f), matStadiumWall, true);
            CreateBox(gEstadio, "Estadio_Tribuna_N", new Vector3(ex, 6.0f, pitch.yMax + 2.75f), new Vector3(pitch.width + 11.5f, 12f, 5.5f), matStadiumWall, true);
            CreateBox(gEstadio, "Estadio_Tribuna_S", new Vector3(ex, 6.0f, pitch.yMin - 2.75f), new Vector3(pitch.width + 11.5f, 12f, 5.5f), matStadiumWall, true);
            CreateBox(gEstadio, "Estadio_Rim_W", new Vector3(pitch.xMin - 3.0f, 12.3f, ez), new Vector3(6.0f, 0.65f, pitch.height + 10.4f), matStadiumRim, false);
            CreateBox(gEstadio, "Estadio_Rim_E", new Vector3(pitch.xMax + 3.0f, 12.3f, ez), new Vector3(6.0f, 0.65f, pitch.height + 10.4f), matStadiumRim, false);
            CreateBox(gEstadio, "Estadio_Rim_N", new Vector3(ex, 12.3f, pitch.yMax + 2.75f), new Vector3(pitch.width + 12f, 0.65f, 6.0f), matStadiumRim, false);
            CreateBox(gEstadio, "Estadio_Rim_S", new Vector3(ex, 12.3f, pitch.yMin - 2.75f), new Vector3(pitch.width + 12f, 0.65f, 6.0f), matStadiumRim, false);

            PlacePrefab(gEstadio, "Bld_Estadio_Fachada", eFachada, new Vector3(stad.xMin + 6.4f, SidewalkTopY, ez), 90f);
            PlacePrefab(gEstadio, "Bld_Estadio_Chori_N", eChori, new Vector3(stad.center.x, SidewalkTopY, stad.yMax - 5.5f), 180f);
            PlacePrefab(gEstadio, "Bld_Estadio_Chori_S", eChori, new Vector3(stad.center.x, SidewalkTopY, stad.yMin + 5.5f), 0f);

            Vector3[] towers =
            {
                new Vector3(pitch.xMin - 5f, 10.5f, pitch.yMax + 4.5f),
                new Vector3(pitch.xMax + 5f, 10.5f, pitch.yMax + 4.5f),
                new Vector3(pitch.xMin - 5f, 10.5f, pitch.yMin - 4.5f),
                new Vector3(pitch.xMax + 5f, 10.5f, pitch.yMin - 4.5f),
            };
            for (int t = 0; t < towers.Length; t++)
            {
                CreateBox(gEstadio, $"Estadio_Tower_{t}", towers[t], new Vector3(1.1f, 21f, 1.1f), matRoof, true);
                CreateBox(gEstadio, $"Estadio_TowerHead_{t}", new Vector3(towers[t].x, 21.4f, towers[t].z), new Vector3(3.0f, 0.9f, 1.5f), matYellow, false);
            }

            return bld3DCount;
        }

        private static GameObject PlaceBuildingFlushToSidewalk(
            GameObject parent,
            string name,
            GameObject prefab,
            float curbEdgeCoord,
            Vector3 inwardNormal,
            float sidewalkWidth,
            float alongCoord,
            float yawDegrees)
        {
            if (prefab == null) return null;
            var lb = GetLocalBounds(prefab);
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 axisX = rot * Vector3.right;
            Vector3 axisZ = rot * Vector3.forward;

            inwardNormal.y = 0f;
            inwardNormal.Normalize();
            Vector3 tangent = new Vector3(-inwardNormal.z, 0f, inwardNormal.x);

            float halfDepth = Mathf.Abs(Vector3.Dot(axisX, inwardNormal)) * lb.Extents.x
                            + Mathf.Abs(Vector3.Dot(axisZ, inwardNormal)) * lb.Extents.z;
            Vector3 rotatedCenter = rot * lb.Center;
            float centerInward = Vector3.Dot(rotatedCenter, inwardNormal);
            float centerTangent = Vector3.Dot(rotatedCenter, tangent);

            bool isAlongX = Mathf.Abs(inwardNormal.x) > 0.5f;
            Vector3 baseEdge = isAlongX
                ? new Vector3(curbEdgeCoord, SidewalkTopY, alongCoord)
                : new Vector3(alongCoord, SidewalkTopY, curbEdgeCoord);

            Vector3 finalPos = baseEdge
                + inwardNormal * (sidewalkWidth + halfDepth - centerInward)
                - tangent * centerTangent;
            finalPos.y = SidewalkTopY;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
            if (inst == null) return null;
            inst.name = name;
            inst.transform.position = finalPos;
            inst.transform.rotation = rot;
            return inst;
        }

        private static LocalBoundsCache GetLocalBounds(GameObject prefab)
        {
            if (BoundsCache.TryGetValue(prefab, out var cached)) return cached;

            var temp = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            var boxes = temp.GetComponentsInChildren<BoxCollider>(true);
            bool found = false;
            Bounds combined = default;

            if (boxes.Length > 0)
            {
                for (int i = 0; i < boxes.Length; i++)
                {
                    var bc = boxes[i];
                    if (bc.isTrigger) continue;
                    if (!found) { combined = bc.bounds; found = true; }
                    else combined.Encapsulate(bc.bounds);
                }
            }

            if (!found)
            {
                var rends = temp.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < rends.Length; i++)
                {
                    if (!found) { combined = rends[i].bounds; found = true; }
                    else combined.Encapsulate(rends[i].bounds);
                }
            }

            UnityEngine.Object.DestroyImmediate(temp);
            var res = new LocalBoundsCache
            {
                Center = found ? combined.center : Vector3.zero,
                Extents = found ? combined.extents : new Vector3(3.5f, 3f, 3.5f),
                Valid = found
            };
            BoundsCache[prefab] = res;
            return res;
        }

        private static void EnsureSolidBoxColliders(GameObject container)
        {
            for (int i = 0; i < container.transform.childCount; i++)
            {
                var child = container.transform.GetChild(i);
                if (!child.name.StartsWith("Bld3D_")) continue;
                var boxes = child.GetComponentsInChildren<BoxCollider>(false);
                bool hasSolid = false;
                for (int b = 0; b < boxes.Length; b++)
                {
                    if (boxes[b].enabled && !boxes[b].isTrigger && boxes[b].size.sqrMagnitude > 0.5f)
                    {
                        hasSolid = true;
                        break;
                    }
                }
                if (!hasSolid)
                {
                    var rends = child.GetComponentsInChildren<MeshRenderer>(false);
                    if (rends.Length > 0)
                    {
                        Bounds wb = rends[0].bounds;
                        for (int r = 1; r < rends.Length; r++) wb.Encapsulate(rends[r].bounds);
                        var bc = child.gameObject.AddComponent<BoxCollider>();
                        bc.center = child.InverseTransformPoint(wb.center);
                        bc.size = new Vector3(Mathf.Max(2f, wb.size.x), Mathf.Max(2f, wb.size.y), Mathf.Max(2f, wb.size.z));
                        bc.enabled = true;
                        bc.isTrigger = false;
                    }
                }
            }
        }

        // =========================================================================
        // 10. Vestido de veredas por barrio
        // =========================================================================
        private static int BuildSidewalkDressing(
            GameObject grpDressing,
            Material matTrunk,
            Material matLeafUrbano,
            Material matLeafRich,
            Material matLeafLight,
            Material matPlanter,
            Material matPole,
            Material matStone)
        {
            var pfLamp = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_PosteLuz.prefab");
            var pfTrash = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_TachoBasura.prefab");
            var pfBench = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_BancoParque.prefab");
            var pfBusStop = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropDir}/Prop_ParadaColectivo.prefab");

            int count = 0;

            // Árboles en canteros + faroles + tachos en calle comercial (cuadra_1, cuadra_2, cuadra_3)
            float[] commZ = { 14f, 26f, 38f, 62f, 74f, 86f };
            for (int i = 0; i < commZ.Length; i++)
            {
                float z = commZ[i];
                // cuadra_1 / cuadra_3 (vereda Oeste de Urb_NS_East, x = -39.5)
                count += PlacePrefab(grpDressing, $"Lamp_UrbE_{i}", pfLamp, new Vector3(-39.6f, SidewalkTopY, z), 270f);
                if (i % 2 == 0)
                {
                    count += CreatePlanterTree(grpDressing, $"Tree_UrbE_{i}", new Vector3(-39.7f, SidewalkTopY, z + 3.2f), 0.85f, matPlanter, matStone, matTrunk, matLeafUrbano, matLeafLight);
                    count += PlacePrefab(grpDressing, $"Trash_UrbE_{i}", pfTrash, new Vector3(-39.5f, SidewalkTopY, z - 2.4f), 270f);
                }
                // cuadra_2 (vereda Este de Urb_NS_West, x = -60.9)
                if (z < 45f)
                {
                    count += PlacePrefab(grpDressing, $"Lamp_UrbW_{i}", pfLamp, new Vector3(-60.9f, SidewalkTopY, z), 90f);
                    if (i % 2 == 1)
                        count += CreatePlanterTree(grpDressing, $"Tree_UrbW_{i}", new Vector3(-60.8f, SidewalkTopY, z + 3.2f), 0.85f, matPlanter, matStone, matTrunk, matLeafUrbano, matLeafLight);
                }
            }

            // Bolardos en esquinas comerciales de cuadra_1
            Vector3[] bollards =
            {
                new Vector3(-39.2f, SidewalkTopY, 8.0f), new Vector3(-39.2f, SidewalkTopY, 43.0f),
                new Vector3(-28.8f, SidewalkTopY, 8.0f), new Vector3(-28.8f, SidewalkTopY, 43.0f),
            };
            for (int i = 0; i < bollards.Length; i++)
            {
                CreateBox(grpDressing, $"Bollard_Urb_{i}", bollards[i] + Vector3.up * 0.42f, new Vector3(0.22f, 0.84f, 0.22f), matPole, true);
                count++;
            }

            // Plaza Barrial U_SW: bancos + árboles
            var plaza = CityLayoutSpec.PlazaUrbanoRect;
            count += PlacePrefab(grpDressing, "PlazaSW_Bench_N", pfBench, new Vector3(plaza.center.x + 1.5f, SidewalkTopY + 0.04f, plaza.yMax - 6f), 270f);
            count += PlacePrefab(grpDressing, "PlazaSW_Bench_S", pfBench, new Vector3(plaza.center.x + 1.5f, SidewalkTopY + 0.04f, plaza.yMin + 6f), 270f);
            count += CreateStylizedTree(grpDressing, "PlazaSW_Tree_0", new Vector3(plaza.xMin + 2.5f, SidewalkTopY + 0.04f, plaza.yMax - 3f), 0.95f, matTrunk, matLeafUrbano, matLeafLight);
            count += CreateStylizedTree(grpDressing, "PlazaSW_Tree_1", new Vector3(plaza.xMin + 2.2f, SidewalkTopY + 0.04f, plaza.yMin + 8.5f), 0.95f, matTrunk, matLeafUrbano, matLeafLight);

            // Paradas de colectivo sobre avenidas principales (una por barrio)
            count += PlacePrefab(grpDressing, "BusStop_Urbano", pfBusStop, new Vector3(-48f, SidewalkTopY, 7.6f), 0f);
            count += PlacePrefab(grpDressing, "BusStop_Ricos", pfBusStop, new Vector3(48f, SidewalkTopY, 7.6f), 0f);
            count += PlacePrefab(grpDressing, "BusStop_Peligroso", pfBusStop, new Vector3(-48f, SidewalkTopY, -7.6f), 180f);
            count += PlacePrefab(grpDressing, "BusStop_Estadio", pfBusStop, new Vector3(46f, SidewalkTopY, -7.6f), 180f);

            // Faroles y árboles en avenidas principales
            float[] aveX = { -78f, -52f, -24f, 24f, 52f, 78f };
            for (int i = 0; i < aveX.Length; i++)
            {
                float x = aveX[i];
                count += PlacePrefab(grpDressing, $"Lamp_AvN_{i}", pfLamp, new Vector3(x, SidewalkTopY, 7.1f), 0f);
                count += PlacePrefab(grpDressing, $"Lamp_AvS_{i}", pfLamp, new Vector3(x, SidewalkTopY, -7.1f), 180f);
                if (i % 2 == 0)
                {
                    count += CreateStylizedTree(grpDressing, $"Tree_AvN_{i}", new Vector3(x + 4f, SidewalkTopY, 8.2f), 0.92f, matTrunk, x > 0 ? matLeafRich : matLeafUrbano, matLeafLight);
                    count += CreateStylizedTree(grpDressing, $"Tree_AvS_{i}", new Vector3(x + 4f, SidewalkTopY, -8.2f), 0.85f, matTrunk, matLeafUrbano, matLeafLight);
                }
            }

            // Árboles altos en jardines de Ricos
            Vector3[] ricosTrees =
            {
                new Vector3(18f, SidewalkTopY, 88f), new Vector3(18f, SidewalkTopY, 60f),
                new Vector3(83f, SidewalkTopY, 88f), new Vector3(83f, SidewalkTopY, 60f),
                new Vector3(50f, SidewalkTopY, 41f), new Vector3(50f, SidewalkTopY, 10f),
                new Vector3(83f, SidewalkTopY, 40f), new Vector3(83f, SidewalkTopY, 10f),
            };
            for (int i = 0; i < ricosTrees.Length; i++)
                count += CreateStylizedTree(grpDressing, $"Ricos_Tree_{i}", ricosTrees[i], 1.15f, matTrunk, matLeafRich, matLeafLight);

            // Faroles en vereda este de la playa del Estadio (sin flotar dentro del asfalto)
            var lot = CityLayoutSpec.StadiumParkingLotRect;
            count += PlacePrefab(grpDressing, "Lamp_EstadioLot_0", pfLamp, new Vector3(lot.xMax + 0.8f, SidewalkTopY, lot.yMax - 10f), 90f);
            count += PlacePrefab(grpDressing, "Lamp_EstadioLot_1", pfLamp, new Vector3(lot.xMax + 0.8f, SidewalkTopY, lot.center.y), 90f);
            count += PlacePrefab(grpDressing, "Lamp_EstadioLot_2", pfLamp, new Vector3(lot.xMax + 0.8f, SidewalkTopY, lot.yMin + 10f), 90f);

            return count;
        }

        private static int CreatePlanterTree(
            GameObject parent,
            string name,
            Vector3 pos,
            float scale,
            Material matSoil,
            Material matStone,
            Material matTrunk,
            Material matLeaf1,
            Material matLeaf2)
        {
            CreateBox(parent, name + "_PlanterRim", pos + Vector3.up * 0.08f, new Vector3(1.5f, 0.16f, 1.5f), matStone, false);
            CreateBox(parent, name + "_PlanterSoil", pos + Vector3.up * 0.10f, new Vector3(1.22f, 0.14f, 1.22f), matSoil, false);
            return CreateStylizedTree(parent, name, pos + Vector3.up * 0.10f, scale, matTrunk, matLeaf1, matLeaf2);
        }

        private static void CreateCafeTablesAndChalkboard(GameObject parent, Vector3 pos, Material matWood, Material matChalk)
        {
            for (int t = 0; t < 2; t++)
            {
                Vector3 tp = pos + new Vector3(0f, 0f, -1.6f + t * 3.2f);
                CreateBox(parent, $"Cafe_TableTop_{t}", tp + Vector3.up * 0.78f, new Vector3(0.85f, 0.08f, 0.85f), matWood, true);
                CreateBox(parent, $"Cafe_TableLeg_{t}", tp + Vector3.up * 0.39f, new Vector3(0.14f, 0.78f, 0.14f), matWood, true);
            }
            var board = CreateBox(parent, "Cafe_Chalkboard", pos + new Vector3(0.55f, 0.55f, 0f), new Vector3(0.08f, 1.0f, 0.65f), matChalk, true);
            board.transform.rotation = Quaternion.Euler(0f, 10f, 0f);
        }

        // =========================================================================
        // 11. Sincronización de StreetZones y DistrictActivationManagers
        // =========================================================================
        private static int SyncStreetZonesAndDistricts(List<StreetZoneSpec> zoneSpecs)
        {
            var specById = new Dictionary<string, StreetZoneSpec>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < zoneSpecs.Count; i++) specById[zoneSpecs[i].ZoneId] = zoneSpecs[i];

            var zones = UnityEngine.Object.FindObjectsByType<StreetZone>();
            int count = 0;
            foreach (var z in zones)
            {
                if (!specById.TryGetValue(z.ZoneId, out var spec)) continue;

                var t = z.CurbOrigin;
                Undo.RecordObject(t, "Align StreetZone from CityLayoutSpec");
                Undo.RecordObject(z, "Update StreetZone serialized fields");
                t.position = spec.CurbOriginPos;
                t.rotation = Quaternion.Euler(0f, spec.YawDegrees, 0f);

                var so = new SerializedObject(z);
                var lenProp = so.FindProperty("curbLengthMeters");
                var laneProp = so.FindProperty("laneOffsetX");
                var specProp = so.FindProperty("specialZones");
                if (lenProp != null) lenProp.floatValue = spec.CurbLengthMeters;
                if (laneProp != null) laneProp.floatValue = spec.LaneOffsetX;
                if (specProp != null)
                {
                    specProp.arraySize = spec.SpecialZones.Length;
                    for (int k = 0; k < spec.SpecialZones.Length; k++)
                    {
                        var el = specProp.GetArrayElementAtIndex(k);
                        el.FindPropertyRelative("StartMeters").floatValue = spec.SpecialZones[k].StartMeters;
                        el.FindPropertyRelative("EndMeters").floatValue = spec.SpecialZones[k].EndMeters;
                        el.FindPropertyRelative("ZoneType").enumValueIndex = (int)spec.SpecialZones[k].ZoneType;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                count++;
            }

            // Sincronizar TrafficSpawner fallback interval & maxWaitingCars
            var spawners = UnityEngine.Object.FindObjectsByType<TrafficSpawner>();
            foreach (var sp in spawners)
            {
                var so = new SerializedObject(sp);
                var intProp = so.FindProperty("spawnIntervalSeconds");
                var waitProp = so.FindProperty("maxWaitingCars");
                if (intProp != null) intProp.floatValue = 4.5f;
                if (waitProp != null) waitProp.intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // Configurar los 4 DistrictActivationManager en los centros exactos (±50.25, 0, ±49.5)
            // con activateRadius=72, deactivateRadius=86, neighborhoodRoots vacío
            var districts = CityLayoutSpec.GetAllDistricts();
            var dams = UnityEngine.Object.FindObjectsByType<DistrictActivationManager>();
            foreach (var d in dams)
            {
                for (int i = 0; i < districts.Count; i++)
                {
                    if (d.NeighborhoodId == districts[i].NeighborhoodId || d.name.IndexOf(districts[i].NeighborhoodId, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Undo.RecordObject(d.transform, "Align DistrictActivationManager");
                        d.transform.position = districts[i].Center;
                        var so = new SerializedObject(d);
                        var actProp = so.FindProperty("activateRadius");
                        var deactProp = so.FindProperty("deactivateRadius");
                        var rootsProp = so.FindProperty("neighborhoodRoots");
                        if (actProp != null) actProp.floatValue = districts[i].ActivateRadius;
                        if (deactProp != null) deactProp.floatValue = districts[i].DeactivateRadius;
                        if (rootsProp != null) rootsProp.ClearArray();
                        so.ApplyModifiedPropertiesWithoutUndo();
                        break;
                    }
                }
            }

            return count;
        }

        // =========================================================================
        // 12. Reubicación de TODOS los interactuables, interiores, NPCs y autos ambientales
        // =========================================================================
        private static int RelocateAllInteractablesAndNpcs()
        {
            int moved = 0;

            // Player en cuadra_1 (vereda Oeste de Urb_NS_East mirando hacia la cuadra)
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Undo.RecordObject(player.transform, "Place Player on cuadra_1");
                player.transform.position = new Vector3(-40.4f, SidewalkTopY + 0.1f, 26.0f);
                player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                moved++;
            }

            // Tiendas y POIs del Barrio Comercial (NO) — zonas de interacción trigger al ras de la fachada (sin cajas invisibles sólidas)
            moved += MoveShopTrigger("Shop_AlmacenMalaFama", new Vector3(-41.5f, SidewalkTopY, 13.25f), 270f, new Vector3(2.6f, 2.2f, 1.4f));
            moved += MoveShopTrigger("Shop_Contacto", new Vector3(-41.5f, SidewalkTopY, 37.70f), 270f, new Vector3(2.4f, 2.2f, 1.4f));
            moved += MoveShopTrigger("Shop_Feria", new Vector3(-84.5f, SidewalkTopY, 25.50f), 270f, new Vector3(3.0f, 2.2f, 1.6f));

            // Campamento y vehículos pobres en rincón libre de Plaza U_SW (sin tocar Bld3D_U_SW_Feria ni Bld3D_U_SW_E_*)
            var plaza = CityLayoutSpec.PlazaUrbanoRect;
            moved += MoveIfExists("CampTent_Player", new Vector3(plaza.center.x - 1.5f, SidewalkTopY + 0.05f, plaza.yMax - 5.5f), 180f);
            moved += MoveIfExists("CardboardSleepSpot", new Vector3(plaza.center.x - 1.5f, SidewalkTopY + 0.05f, plaza.yMax - 8.2f), 180f);
            moved += MoveIfExists("PoorVehicle_Cart", new Vector3(-89.8f, SidewalkTopY + 0.05f, 11.4f), 0f);
            moved += MoveIfExists("PoorVehicle_Skateboard", new Vector3(-87.7f, SidewalkTopY + 0.05f, 11.4f), 0f);
            moved += MoveIfExists("PoorVehicle_Bike", new Vector3(-85.6f, SidewalkTopY + 0.05f, 11.4f), 0f);
            moved += MoveIfExists("PoorVehicle_Moto", new Vector3(-83.6f, SidewalkTopY + 0.05f, 12.2f), 0f);

            // Todas las radios diegéticas a veredas seguras distintas
            var radios = UnityEngine.Object.FindObjectsByType<DiegeticRadio>();
            Vector3[] radioSpots =
            {
                new Vector3(-40.8f, SidewalkTopY + 0.1f, 22.0f),
                new Vector3(7.8f, SidewalkTopY + 0.1f, -34.0f),
                new Vector3(40.5f, SidewalkTopY + 0.1f, 22.0f),
                new Vector3(-28.0f, SidewalkTopY + 0.1f, -20.0f),
            };
            float[] radioYaws = { 90f, 90f, 90f, 90f };
            for (int r = 0; r < radios.Length; r++)
            {
                if (radios[r] == null) continue;
                if (!radios[r].gameObject.activeSelf) radios[r].gameObject.SetActive(true);
                Undo.RecordObject(radios[r].transform, "Relocate DiegeticRadio");
                radios[r].transform.position = radioSpots[r % radioSpots.Length];
                radios[r].transform.rotation = Quaternion.Euler(0f, radioYaws[r % radioYaws.Length], 0f);
                moved++;
            }

            // Comisaría en U_NE
            moved += MoveIfExists("Comisaria", new Vector3(-13.5f, SidewalkTopY + 0.05f, 66.0f), 270f);
            moved += MoveIfExists("ComisariaExitSpawn", new Vector3(-7.6f, SidewalkTopY + 0.1f, 66.0f), 90f);

            // Kiosco Reducidor en P_SW (alineado a línea municipal compensando BoxCollider.center.z)
            var kiosco = FindAnywhere("Bld_KioscoReducidor");
            if (kiosco != null)
            {
                kiosco.SetActive(true);
                var lb = GetLocalBounds(kiosco);
                float halfDepth = lb.Valid ? Mathf.Clamp(lb.Extents.z, 1.5f, 4.5f) : 3.0f;
                float centerZ = lb.Valid ? lb.Center.z : 0f;
                Undo.RecordObject(kiosco.transform, "Relocate Bld_KioscoReducidor");
                kiosco.transform.position = new Vector3(-67.5f, SidewalkTopY, -54.0f - CityLayoutSpec.SidewalkPeligroso - halfDepth + centerZ);
                kiosco.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var shop = kiosco.GetComponentInChildren<ShopInteractable>(true);
                if (shop != null) shop.enabled = true;
                moved++;
            }

            // Garito_Interior reubicado 1:1 (normalizando offsets heredados si los hijos estaban en coordenadas viejas) dentro de Bld_GaritoClandestino en P_SW
            var garitoInt = FindAnywhere("Garito_Interior");
            if (garitoInt != null)
            {
                garitoInt.SetActive(true);
                // Normalizar hijos si el centroide local XZ está desplazado (legacy coords ~88,96)
                if (garitoInt.transform.childCount > 0)
                {
                    Vector3 sum = Vector3.zero;
                    int cnt = 0;
                    for (int i = 0; i < garitoInt.transform.childCount; i++)
                    {
                        var ch = garitoInt.transform.GetChild(i);
                        if (ch.name.Contains("Techo") || ch.name.Contains("Pared"))
                        {
                            sum += ch.localPosition;
                            cnt++;
                        }
                    }
                    if (cnt > 0)
                    {
                        Vector3 avg = sum / cnt;
                        if (new Vector2(avg.x, avg.z).magnitude > 5f)
                        {
                            Vector3 shift = new Vector3(avg.x, 0f, avg.z);
                            for (int i = 0; i < garitoInt.transform.childCount; i++)
                            {
                                var ch = garitoInt.transform.GetChild(i);
                                Undo.RecordObject(ch, "Normalize Garito_Interior child local offset");
                                ch.localPosition -= shift;
                            }
                        }
                    }
                }
                // Desactivar colliders/renderers legacy de Paredes/Techo para no duplicar Bld_GaritoClandestino.prefab
                for (int i = 0; i < garitoInt.transform.childCount; i++)
                {
                    var ch = garitoInt.transform.GetChild(i);
                    if (ch.name.Contains("Techo") || ch.name.Contains("Pared"))
                    {
                        var col = ch.GetComponent<Collider>();
                        if (col != null) col.enabled = false;
                        var mr = ch.GetComponent<MeshRenderer>();
                        if (mr != null) mr.enabled = false;
                    }
                }
                Vector3 garitoCenter = new Vector3(-78.5f, SidewalkTopY, -54.0f - CityLayoutSpec.SidewalkPeligroso - 5.36f);
                Undo.RecordObject(garitoInt.transform, "Relocate Garito_Interior 1:1");
                garitoInt.transform.position = garitoCenter;
                garitoInt.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                moved++;
            }

            // Carteles existentes de locales/barrios (asegurar escala positiva para evitar texto espejado)
            moved += MoveSignIfExists("Sign_CafeteriaUrbana", new Vector3(-41.9f, 3.6f, 23.0f), 270f);
            moved += MoveSignIfExists("Sign_Comisaria", new Vector3(-7.6f, 4.5f, 66.0f), 270f);
            moved += MoveSignIfExists("Sign_Contacto", new Vector3(-40.8f, 4.0f, 37.5f), 270f);
            moved += MoveSignIfExists("Sign_Feria", new Vector3(-84.0f, 3.8f, 25.5f), 270f);
            moved += MoveSignIfExists("Sign_KioscoReducidor", new Vector3(-67.5f, 3.8f, -55.8f), 180f);
            moved += MoveSignIfExists("Sign_Garito", new Vector3(-78.5f, 3.8f, -55.8f), 180f);
            moved += MoveSignIfExists("Sign_Boliche", new Vector3(-27.2f, 4.2f, -22.0f), 270f);
            moved += MoveSignIfExists("Sign_Estadio", new Vector3(60.8f, 8.2f, -49.5f), 90f);
            moved += MoveSignIfExists("Sign_Peligroso", new Vector3(-48.0f, 4.5f, -7.2f), 180f);
            moved += MoveSignIfExists("Sign_Ricos", new Vector3(48.0f, 5.0f, 8.5f), 0f);

            // Defensores, Líderes, Brokers
            moved += MoveNpcIfExists("Defender_Cuadra2", new Vector3(-60.4f, SidewalkTopY + 0.1f, 25.5f), 90f);
            moved += MoveIfExists("Defender_Cuadra2_Waypoints", new Vector3(-60.4f, SidewalkTopY + 0.1f, 25.5f), 0f);
            moved += MoveNpcIfExists("Defender_Cuadra3", new Vector3(-40.4f, SidewalkTopY + 0.1f, 73.5f), 270f);
            moved += MoveIfExists("Defender_Cuadra3_Waypoints", new Vector3(-40.4f, SidewalkTopY + 0.1f, 73.5f), 0f);
            moved += MoveNpcIfExists("Lider_zone_peligroso_01", new Vector3(-28.0f, SidewalkTopY + 0.1f, -25.5f), 90f);
            moved += MoveNpcIfExists("Lider_zone_peligroso_02", new Vector3(-77.5f, SidewalkTopY + 0.1f, -55.8f), 180f);
            moved += MoveNpcIfExists("Lider_zone_estadio_01", new Vector3(45.0f, SidewalkTopY + 0.1f, -7.8f), 180f);
            moved += MoveNpcIfExists("Broker_zone_estadio_02", new Vector3(7.8f, SidewalkTopY + 0.1f, -37.0f), 90f);
            moved += MoveNpcIfExists("Broker_zone_ricos_01", new Vector3(40.5f, SidewalkTopY + 0.1f, 25.5f), 90f);
            moved += MoveNpcIfExists("Broker_zone_ricos_02", new Vector3(59.5f, SidewalkTopY + 0.1f, 70.5f), 270f);

            // Homeless
            moved += MoveNpcIfExists("Homeless_Urbano_1", new Vector3(-86.0f, SidewalkTopY + 0.1f, 16.0f), 90f);
            moved += MoveNpcIfExists("Homeless_Urbano_2", new Vector3(-40.4f, SidewalkTopY + 0.1f, 62.0f), 270f);
            moved += MoveNpcIfExists("Homeless_Ricos_1", new Vector3(40.5f, SidewalkTopY + 0.1f, 16.0f), 90f);
            moved += MoveNpcIfExists("Homeless_Ricos_2", new Vector3(60.0f, SidewalkTopY + 0.1f, 62.0f), 270f);
            moved += MoveNpcIfExists("Homeless_Peligroso_1", new Vector3(-28.0f, SidewalkTopY + 0.1f, -34.0f), 90f);
            moved += MoveNpcIfExists("Homeless_Peligroso_2", new Vector3(-68.0f, SidewalkTopY + 0.1f, -55.8f), 180f);
            moved += MoveNpcIfExists("Homeless_Estadio_1", new Vector3(36.0f, SidewalkTopY + 0.1f, -7.8f), 180f);
            moved += MoveNpcIfExists("Homeless_Estadio_2", new Vector3(7.8f, SidewalkTopY + 0.1f, -48.0f), 90f);

            // Peatones civiles sobre veredas válidas en los 4 barrios
            var pedRoot = GameObject.Find("Pedestrians_Civiles");
            if (pedRoot != null)
            {
                Vector3[] spots =
                {
                    new Vector3(-40.4f, SidewalkTopY + 0.1f, 16f), new Vector3(-40.4f, SidewalkTopY + 0.1f, 32f),
                    new Vector3(-60.4f, SidewalkTopY + 0.1f, 18f), new Vector3(-60.4f, SidewalkTopY + 0.1f, 34f),
                    new Vector3(-40.4f, SidewalkTopY + 0.1f, 66f), new Vector3(-40.4f, SidewalkTopY + 0.1f, 82f),
                    new Vector3(-48f, SidewalkTopY + 0.1f, 7.6f), new Vector3(-24f, SidewalkTopY + 0.1f, 7.6f),
                    new Vector3(24f, SidewalkTopY + 0.1f, 7.6f), new Vector3(48f, SidewalkTopY + 0.1f, 7.6f),
                    new Vector3(40.5f, SidewalkTopY + 0.1f, 22f), new Vector3(60.0f, SidewalkTopY + 0.1f, 68f),
                    new Vector3(-28.0f, SidewalkTopY + 0.1f, -20f), new Vector3(-28.0f, SidewalkTopY + 0.1f, -38f),
                    new Vector3(-74f, SidewalkTopY + 0.1f, -55.8f), new Vector3(-48f, SidewalkTopY + 0.1f, -7.6f),
                    new Vector3(7.8f, SidewalkTopY + 0.1f, -28f), new Vector3(7.8f, SidewalkTopY + 0.1f, -44f),
                    new Vector3(40f, SidewalkTopY + 0.1f, -7.6f), new Vector3(54f, SidewalkTopY + 0.1f, -7.6f),
                };
                for (int i = 0; i < pedRoot.transform.childCount; i++)
                {
                    var ch = pedRoot.transform.GetChild(i);
                    Undo.RecordObject(ch, "Place pedestrian on parametric sidewalk");
                    ch.position = spots[i % spots.Length];
                    SnapStandingToSidewalk(ch, SidewalkTopY);
                    moved++;
                }
            }

            // Alinear AmbientParkedCarSpawner slots (fuera de carriles de tráfico y bocacalles)
            var spawners = UnityEngine.Object.FindObjectsByType<AmbientParkedCarSpawner>();
            var carPrefabs = LoadCarPrefabs();
            foreach (var sp in spawners)
            {
                var so = new SerializedObject(sp);
                var slots = so.FindProperty("ambientSlots");
                var prefProp = so.FindProperty("carPrefabs");
                if (prefProp != null && carPrefabs.Length > 0)
                {
                    prefProp.arraySize = carPrefabs.Length;
                    for (int p = 0; p < carPrefabs.Length; p++)
                        prefProp.GetArrayElementAtIndex(p).objectReferenceValue = carPrefabs[p];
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
                        pts = new[]
                        {
                            new Vector3(-78f, 0.02f, CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-52f, 0.02f, CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-40f, 0.02f, CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-22f, 0.02f, CityLayoutSpec.AvenueParkCenterOffset),
                        };
                        yaws = new[] { 270f, 270f, 270f, 270f };
                        break;
                    case "ricos":
                        var vip = CityLayoutSpec.VipBayRect;
                        pts = new[]
                        {
                            new Vector3(vip.xMin + 3.0f, 0.02f, vip.yMin + 4.5f),
                            new Vector3(vip.xMin + 7.2f, 0.02f, vip.yMin + 4.5f),
                            new Vector3(vip.xMin + 11.4f, 0.02f, vip.yMin + 4.5f),
                            new Vector3(vip.xMin + 15.6f, 0.02f, vip.yMin + 4.5f),
                        };
                        yaws = new[] { 180f, 180f, 180f, 180f };
                        break;
                    case "peligroso":
                        pts = new[]
                        {
                            new Vector3(-80f, 0.02f, -CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-54f, 0.02f, -CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-42f, 0.02f, -CityLayoutSpec.AvenueParkCenterOffset),
                            new Vector3(-22f, 0.02f, -CityLayoutSpec.AvenueParkCenterOffset),
                        };
                        yaws = new[] { 90f, 90f, 90f, 90f };
                        break;
                    case "estadio":
                        var lot = CityLayoutSpec.StadiumParkingLotRect;
                        pts = new[]
                        {
                            new Vector3(lot.xMin + 14f, 0.02f, lot.yMin + 15f),
                            new Vector3(lot.xMin + 28f, 0.02f, lot.yMin + 15f),
                            new Vector3(lot.xMin + 14f, 0.02f, lot.yMin + 40f),
                            new Vector3(lot.xMin + 28f, 0.02f, lot.yMin + 40f),
                        };
                        yaws = new[] { 90f, 270f, 90f, 270f };
                        break;
                }

                if (pts != null)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var tr = slots.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
                        if (tr == null) continue;
                        Undo.RecordObject(tr, "Align ambient parked slot");
                        tr.position = pts[i];
                        tr.rotation = Quaternion.Euler(0f, yaws[i], 0f);
                        moved++;
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return moved;
        }

        // =========================================================================
        // 13. Reconstrucción de Hito22_RoadWaypointGraph (incluyendo calles internas!)
        // =========================================================================
        private static string BuildRoadWaypointGraph(
            TrafficLightIntersection lightNW,
            TrafficLightIntersection lightNE,
            TrafficLightIntersection lightSW,
            TrafficLightIntersection lightSE)
        {
            DestroyIfExists(WaypointRootName);
            var root = new GameObject(WaypointRootName);
            Undo.RegisterCreatedObjectUndo(root, "Rebuild Parametric Road Waypoint Graph");

            var allNodes = new List<RoadWaypointNode>();

            float rDrive = CityLayoutSpec.RoundaboutDriveRadius; // 11.0 m
            float dl = CityLayoutSpec.AvenueDriveLaneOffset;     // 2.0 m
            float rl = CityLayoutSpec.RingDriveLaneOffset;       // 2.5 m
            float cxRing = CityLayoutSpec.RingCenterX;           // 100.0 m
            float czRing = CityLayoutSpec.RingCenterZ;           // 98.5 m
            float thr = CityLayoutSpec.InternalThroughLaneOffset; // -2.15 m

            // 1. Rotonda central antihoraria (12 nodos)
            var grpRot = CreateGroup(root, "01_Roundabout_CCW");
            var rot = new RoadWaypointNode[12];
            for (int i = 0; i < 12; i++)
            {
                float rad = (i * 30f) * Mathf.Deg2Rad;
                rot[i] = CreateNode(grpRot, $"Rot_{i:00}", new Vector3(Mathf.Cos(rad) * rDrive, 0.05f, Mathf.Sin(rad) * rDrive), 6.5f, false, true, null, allNodes);
            }
            for (int i = 0; i < 12; i++) rot[i].AddNextNode(rot[(i + 1) % 12]);

            float oMinX = -cxRing - rl, oMaxX = cxRing + rl, oMinZ = -czRing - rl, oMaxZ = czRing + rl;
            float iMinX = -cxRing + rl, iMaxX = cxRing - rl, iMinZ = -czRing + rl, iMaxZ = czRing - rl;

            // 2. Avenidas principales (mano derecha ±2.0 m)
            var grpAv = CreateGroup(root, "02_Avenues_2Lane");

            var avW_In = BuildChain(grpAv, "AvW_In", new[]
            {
                new Vector3(iMinX + 4f, 0.05f, -dl),
                new Vector3(CityLayoutSpec.UrbNsWestX, 0.05f, -dl),
                new Vector3(CityLayoutSpec.UrbNsEastX, 0.05f, -dl),
                new Vector3(-19.5f, 0.05f, -dl)
            }, 8.5f, allNodes);
            avW_In[avW_In.Length - 1].Configure("AvW_In_Stop", 7.0f, true, false, lightSW);
            avW_In[avW_In.Length - 1].AddNextNode(rot[7]);

            var avW_Out = BuildChain(grpAv, "AvW_Out", new[]
            {
                new Vector3(-18.5f, 0.05f, dl),
                new Vector3(CityLayoutSpec.UrbNsEastX, 0.05f, dl),
                new Vector3(CityLayoutSpec.UrbNsWestX, 0.05f, dl),
                new Vector3(iMinX, 0.05f, dl)
            }, 8.5f, allNodes);
            rot[5].AddNextNode(avW_Out[0]);

            var avE_In = BuildChain(grpAv, "AvE_In", new[]
            {
                new Vector3(iMaxX - 4f, 0.05f, dl),
                new Vector3(CityLayoutSpec.RicosNsEastX, 0.05f, dl),
                new Vector3(CityLayoutSpec.RicosNsWestX, 0.05f, dl),
                new Vector3(19.5f, 0.05f, dl)
            }, 8.5f, allNodes);
            avE_In[avE_In.Length - 1].Configure("AvE_In_Stop", 7.0f, true, false, lightNE);
            avE_In[avE_In.Length - 1].AddNextNode(rot[1]);

            var avE_Out = BuildChain(grpAv, "AvE_Out", new[]
            {
                new Vector3(18.5f, 0.05f, -dl),
                new Vector3(CityLayoutSpec.RicosNsWestX, 0.05f, -dl),
                new Vector3(CityLayoutSpec.RicosNsEastX, 0.05f, -dl),
                new Vector3(iMaxX, 0.05f, -dl)
            }, 8.5f, allNodes);
            rot[11].AddNextNode(avE_Out[0]);

            var avS_In = BuildChain(grpAv, "AvS_In", new[]
            {
                new Vector3(dl, 0.05f, iMinZ + 4f),
                new Vector3(dl, 0.05f, CityLayoutSpec.PelEwMidZ),
                new Vector3(dl, 0.05f, -19.5f)
            }, 8.5f, allNodes);
            avS_In[avS_In.Length - 1].Configure("AvS_In_Stop", 7.0f, true, false, lightSE);
            avS_In[avS_In.Length - 1].AddNextNode(rot[10]);

            var avS_Out = BuildChain(grpAv, "AvS_Out", new[]
            {
                new Vector3(-dl, 0.05f, -18.5f),
                new Vector3(-dl, 0.05f, CityLayoutSpec.PelEwMidZ),
                new Vector3(-dl, 0.05f, iMinZ)
            }, 8.5f, allNodes);
            rot[8].AddNextNode(avS_Out[0]);

            var avN_In = BuildChain(grpAv, "AvN_In", new[]
            {
                new Vector3(-dl, 0.05f, iMaxZ - 4f),
                new Vector3(-dl, 0.05f, CityLayoutSpec.UrbEwMidZ),
                new Vector3(-dl, 0.05f, 19.5f)
            }, 8.5f, allNodes);
            avN_In[avN_In.Length - 1].Configure("AvN_In_Stop", 7.0f, true, false, lightNW);
            avN_In[avN_In.Length - 1].AddNextNode(rot[4]);

            var avN_Out = BuildChain(grpAv, "AvN_Out", new[]
            {
                new Vector3(dl, 0.05f, 18.5f),
                new Vector3(dl, 0.05f, CityLayoutSpec.UrbEwMidZ),
                new Vector3(dl, 0.05f, iMaxZ)
            }, 8.5f, allNodes);
            rot[2].AddNextNode(avN_Out[0]);

            // 3. Anillo perimetral (CW exterior + CCW interior)
            var grpRing = CreateGroup(root, "03_OuterRing_2Lane");
            var ringCW = BuildChain(grpRing, "RingCW", new[]
            {
                new Vector3(oMinX + 4f, 0.05f, oMaxZ),
                new Vector3(CityLayoutSpec.UrbNsWestX, 0.05f, oMaxZ),
                new Vector3(CityLayoutSpec.UrbNsEastX, 0.05f, oMaxZ),
                new Vector3(-dl, 0.05f, oMaxZ),
                new Vector3(8f, 0.05f, oMaxZ),
                new Vector3(CityLayoutSpec.RicosNsEastX, 0.05f, oMaxZ),
                new Vector3(oMaxX - 4f, 0.05f, oMaxZ),
                new Vector3(oMaxX, 0.05f, oMaxZ - 4f),
                new Vector3(oMaxX, 0.05f, CityLayoutSpec.RicosEwMidZ),
                new Vector3(oMaxX, 0.05f, dl),
                new Vector3(oMaxX, 0.05f, -8f),
                new Vector3(oMaxX, 0.05f, oMinZ + 4f),
                new Vector3(oMaxX - 4f, 0.05f, oMinZ),
                new Vector3(dl, 0.05f, oMinZ),
                new Vector3(-8f, 0.05f, oMinZ),
                new Vector3(oMinX + 4f, 0.05f, oMinZ),
                new Vector3(oMinX, 0.05f, oMinZ + 4f),
                new Vector3(oMinX, 0.05f, -dl),
                new Vector3(oMinX, 0.05f, 8f),
                new Vector3(oMinX, 0.05f, oMaxZ - 4f),
            }, 9.5f, allNodes);
            ringCW[ringCW.Length - 1].AddNextNode(ringCW[0]);

            ringCW[3].AddNextNode(avN_In[0]);
            ringCW[9].AddNextNode(avE_In[0]);
            ringCW[13].AddNextNode(avS_In[0]);
            ringCW[17].AddNextNode(avW_In[0]);
            avN_Out[avN_Out.Length - 1].AddNextNode(ringCW[4]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCW[10]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCW[14]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCW[18]);

            var ringCCW = BuildChain(grpRing, "RingCCW", new[]
            {
                new Vector3(iMaxX - 4f, 0.05f, iMaxZ),
                new Vector3(CityLayoutSpec.RicosNsEastX, 0.05f, iMaxZ),
                new Vector3(-dl, 0.05f, iMaxZ),
                new Vector3(-8f, 0.05f, iMaxZ),
                new Vector3(CityLayoutSpec.UrbNsEastX, 0.05f, iMaxZ),
                new Vector3(iMinX + 4f, 0.05f, iMaxZ),
                new Vector3(iMinX, 0.05f, iMaxZ - 4f),
                new Vector3(iMinX, 0.05f, -dl),
                new Vector3(iMinX, 0.05f, -8f),
                new Vector3(iMinX, 0.05f, CityLayoutSpec.PelEwMidZ),
                new Vector3(iMinX, 0.05f, iMinZ + 4f),
                new Vector3(iMinX + 4f, 0.05f, iMinZ),
                new Vector3(dl, 0.05f, iMinZ),
                new Vector3(8f, 0.05f, iMinZ),
                new Vector3(iMaxX - 4f, 0.05f, iMinZ),
                new Vector3(iMaxX, 0.05f, iMinZ + 4f),
                new Vector3(iMaxX, 0.05f, dl),
                new Vector3(iMaxX, 0.05f, 8f),
                new Vector3(iMaxX, 0.05f, iMaxZ - 4f),
            }, 9.5f, allNodes);
            ringCCW[ringCCW.Length - 1].AddNextNode(ringCCW[0]);

            ringCCW[2].AddNextNode(avN_In[0]);
            ringCCW[7].AddNextNode(avW_In[0]);
            ringCCW[12].AddNextNode(avS_In[0]);
            ringCCW[16].AddNextNode(avE_In[0]);
            avN_Out[avN_Out.Length - 1].AddNextNode(ringCCW[3]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCCW[8]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCCW[13]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCCW[17]);

            // 4. Calles internas mano única (franja izquierda libre thr = -2.15 m!)
            // Permite que RoadTrafficAgent pase fluidamente frente a cuadra_1, cuadra_2, cuadra_3, Ricos y Peligroso sin bloquear clientes
            var grpLocal = CreateGroup(root, "04_InternalOneWay_ThroughLanes");

            // Urb_NS_East (x = -34.0, mano Sur -> derecha es -X, así que franja libre izquierda es +2.15 => x = -31.85)
            float uEastX = CityLayoutSpec.UrbNsEastX - thr; // -31.85
            var urbEast = BuildChain(grpLocal, "Urb_NS_East", new[]
            {
                new Vector3(uEastX, 0.05f, iMaxZ),
                new Vector3(uEastX, 0.05f, 74f),
                new Vector3(uEastX, 0.05f, CityLayoutSpec.UrbEwMidZ),
                new Vector3(uEastX, 0.05f, 26f),
                new Vector3(uEastX, 0.05f, -dl)
            }, 7.2f, allNodes);
            ringCCW[4].AddNextNode(urbEast[0]);
            urbEast[urbEast.Length - 1].AddNextNode(avW_In[3]);

            // Urb_NS_West (x = -66.5, mano Norte -> izquierda es -X, x = -68.65)
            float uWestX = CityLayoutSpec.UrbNsWestX + thr; // -68.65
            var urbWest = BuildChain(grpLocal, "Urb_NS_West", new[]
            {
                new Vector3(uWestX, 0.05f, dl),
                new Vector3(uWestX, 0.05f, 26f),
                new Vector3(uWestX, 0.05f, CityLayoutSpec.UrbEwMidZ),
                new Vector3(uWestX, 0.05f, 74f),
                new Vector3(uWestX, 0.05f, oMaxZ)
            }, 7.2f, allNodes);
            avW_Out[2].AddNextNode(urbWest[0]);
            urbWest[urbWest.Length - 1].AddNextNode(ringCW[1]);

            // Urb_EW_Mid (z = 49.5, mano Oeste -> izquierda es -Z, z = 47.35)
            float uMidZ = CityLayoutSpec.UrbEwMidZ + thr; // 47.35
            var urbMid = BuildChain(grpLocal, "Urb_EW_Mid", new[]
            {
                new Vector3(-dl, 0.05f, uMidZ),
                new Vector3(uEastX, 0.05f, uMidZ),
                new Vector3(uWestX, 0.05f, uMidZ),
                new Vector3(iMinX, 0.05f, uMidZ)
            }, 7.2f, allNodes);
            avN_In[1].AddNextNode(urbMid[0]);
            urbMid[urbMid.Length - 1].AddNextNode(ringCCW[7]);
            urbEast[2].AddNextNode(urbMid[1]);

            // Ricos_NS_West (x = 34.0, mano Norte -> izquierda x = 31.85)
            float rWestX = CityLayoutSpec.RicosNsWestX + thr;
            var ricosWest = BuildChain(grpLocal, "Ricos_NS_West", new[]
            {
                new Vector3(rWestX, 0.05f, dl),
                new Vector3(rWestX, 0.05f, 26f),
                new Vector3(rWestX, 0.05f, CityLayoutSpec.RicosEwMidZ),
                new Vector3(rWestX, 0.05f, 74f),
                new Vector3(rWestX, 0.05f, oMaxZ)
            }, 7.5f, allNodes);
            avE_In[2].AddNextNode(ricosWest[0]);
            ricosWest[ricosWest.Length - 1].AddNextNode(ringCW[5]);

            // Ricos_NS_East (x = 66.5, mano Sur -> izquierda x = 68.65)
            float rEastX = CityLayoutSpec.RicosNsEastX - thr;
            var ricosEast = BuildChain(grpLocal, "Ricos_NS_East", new[]
            {
                new Vector3(rEastX, 0.05f, oMaxZ),
                new Vector3(rEastX, 0.05f, 74f),
                new Vector3(rEastX, 0.05f, CityLayoutSpec.RicosEwMidZ),
                new Vector3(rEastX, 0.05f, 26f),
                new Vector3(rEastX, 0.05f, -dl)
            }, 7.5f, allNodes);
            ringCW[5].AddNextNode(ricosEast[0]);
            ringCCW[1].AddNextNode(ricosEast[0]);
            ricosEast[ricosEast.Length - 1].AddNextNode(avE_Out[3]);

            // Pel_EW_Mid (z = -49.5, mano Este -> izquierda es +Z, z = -47.35)
            float pMidZ = CityLayoutSpec.PelEwMidZ - thr;
            var pelMid = BuildChain(grpLocal, "Pel_EW_Mid", new[]
            {
                new Vector3(iMinX, 0.05f, pMidZ),
                new Vector3(CityLayoutSpec.PelNsWestNorthX, 0.05f, pMidZ),
                new Vector3(CityLayoutSpec.PelNsEastX, 0.05f, pMidZ),
                new Vector3(dl, 0.05f, pMidZ)
            }, 7.0f, allNodes);
            ringCCW[9].AddNextNode(pelMid[0]);
            pelMid[pelMid.Length - 1].AddNextNode(avS_In[2]);

            // Pel_NS_East (x = -34.0, mano Norte -> izquierda x = -36.15)
            float pEastX = CityLayoutSpec.PelNsEastX + thr;
            var pelEast = BuildChain(grpLocal, "Pel_NS_East", new[]
            {
                new Vector3(pEastX, 0.05f, iMinZ),
                new Vector3(pEastX, 0.05f, pMidZ),
                new Vector3(pEastX, 0.05f, -26f),
                new Vector3(pEastX, 0.05f, -dl)
            }, 7.0f, allNodes);
            pelMid[2].AddNextNode(pelEast[1]);
            pelEast[pelEast.Length - 1].AddNextNode(avW_In[2]);

            // Configurar RoadTrafficManager con targetTrafficCars = 24
            var manager = root.AddComponent<RoadTrafficManager>();
            manager.Configure(LoadCarPrefabs(), allNodes, 24);

            return $"graph={allNodes.Count} nodes (target=24)";
        }

        private static void UpdateSceneMinimapBounds()
        {
            var minimap = UnityEngine.Object.FindAnyObjectByType<TopDownMinimapUI>();
            if (minimap == null) return;
            var so = new SerializedObject(minimap);
            var minX = so.FindProperty("worldMinX");
            var maxX = so.FindProperty("worldMaxX");
            var minZ = so.FindProperty("worldMinZ");
            var maxZ = so.FindProperty("worldMaxZ");
            if (minX != null) minX.floatValue = CityLayoutSpec.WorldMinX;
            if (maxX != null) maxX.floatValue = CityLayoutSpec.WorldMaxX;
            if (minZ != null) minZ.floatValue = CityLayoutSpec.WorldMinZ;
            if (maxZ != null) maxZ.floatValue = CityLayoutSpec.WorldMaxZ;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =========================================================================
        // Helpers
        // =========================================================================
        private static RoadWaypointNode[] BuildChain(GameObject parent, string prefix, Vector3[] pts, float speed, List<RoadWaypointNode> allNodes)
        {
            var chain = new RoadWaypointNode[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                chain[i] = CreateNode(parent, $"{prefix}_{i:00}", pts[i], speed, false, false, null, allNodes);
                if (i > 0) chain[i - 1].AddNextNode(chain[i]);
            }
            return chain;
        }

        private static RoadWaypointNode CreateNode(GameObject parent, string name, Vector3 pos, float speed, bool isStop, bool isRot, TrafficLightIntersection light, List<RoadWaypointNode> allNodes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            var node = go.AddComponent<RoadWaypointNode>();
            node.Configure(name, speed, isStop, isRot, light);
            allNodes.Add(node);
            return node;
        }

        private static TrafficLightIntersection CreateTrafficLightPole(GameObject parent, string name, Vector3 pos, float yaw, Material poleMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            pole.transform.localScale = new Vector3(0.18f, 2.3f, 0.18f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Housing";
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = new Vector3(0f, 4.4f, 0.25f);
            box.transform.localScale = new Vector3(0.46f, 1.15f, 0.36f);
            box.GetComponent<Renderer>().sharedMaterial = poleMat;

            var red = CreateLamp(go.transform, "Lamp_Red", new Vector3(0f, 4.75f, 0.44f));
            var yellow = CreateLamp(go.transform, "Lamp_Yellow", new Vector3(0f, 4.40f, 0.44f));
            var green = CreateLamp(go.transform, "Lamp_Green", new Vector3(0f, 4.05f, 0.44f));

            var ctrl = go.AddComponent<TrafficLightIntersection>();
            ctrl.ConfigureForSetup(name.ToLowerInvariant(), red, yellow, green, null, null, null, null);
            return ctrl;
        }

        private static Renderer CreateLamp(Transform parent, string name, Vector3 localPos)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = name;
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPos;
            lamp.transform.localScale = Vector3.one * 0.26f;
            var col = lamp.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.DestroyImmediate(col);
            var r = lamp.GetComponent<Renderer>();
            r.sharedMaterial = GetOrCreateMat("Mat_H21_LampBase", Color.black, 0.3f);
            return r;
        }

        private static void CreateVerticalSign(GameObject parent, string name, Vector3 pos, float yaw, Material poleMat, Material boardMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            pole.transform.localScale = new Vector3(0.09f, 1.4f, 0.09f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "SignBoard";
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            board.transform.localScale = new Vector3(0.88f, 0.88f, 0.05f);
            board.GetComponent<Renderer>().sharedMaterial = poleMat;

            CreateSignFace(go.transform, "FrontFace", new Vector3(0f, 2.75f, -0.027f), Quaternion.identity, boardMat);
            CreateSignFace(go.transform, "BackFace", new Vector3(0f, 2.75f, 0.027f), Quaternion.Euler(0f, 180f, 0f), boardMat);
        }

        private static void CreateSignFace(Transform parent, string name, Vector3 localPos, Quaternion localRot, Material boardMat)
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Quad);
            face.name = name;
            face.transform.SetParent(parent, false);
            face.transform.localPosition = localPos;
            face.transform.localRotation = localRot;
            face.transform.localScale = new Vector3(0.88f, 0.88f, 1f);
            face.GetComponent<Renderer>().sharedMaterial = boardMat;
            var fc = face.GetComponent<Collider>();
            if (fc != null) UnityEngine.Object.DestroyImmediate(fc);
        }

        private static void CreateDoubleYellowX(GameObject parent, string name, float x0, float x1, float z, float offset, Material mat)
        {
            float len = x1 - x0;
            if (len < 1f) return;
            float cx = (x0 + x1) * 0.5f;
            CreateStrip(parent, name + "_A", new Vector3(cx, PaintY, z - offset), new Vector3(len, 0.02f, 0.12f), mat);
            CreateStrip(parent, name + "_B", new Vector3(cx, PaintY, z + offset), new Vector3(len, 0.02f, 0.12f), mat);
        }

        private static void CreateDoubleYellowZ(GameObject parent, string name, float z0, float z1, float x, float offset, Material mat)
        {
            float len = z1 - z0;
            if (len < 1f) return;
            float cz = (z0 + z1) * 0.5f;
            CreateStrip(parent, name + "_A", new Vector3(x - offset, PaintY, cz), new Vector3(0.12f, 0.02f, len), mat);
            CreateStrip(parent, name + "_B", new Vector3(x + offset, PaintY, cz), new Vector3(0.12f, 0.02f, len), mat);
        }

        private static void CreateDashedLineX(GameObject parent, string name, float x0, float x1, float z, Material mat, float dash, float gap)
        {
            int idx = 0;
            for (float x = x0; x < x1 - dash; x += dash + gap)
                CreateStrip(parent, $"{name}_{idx++}", new Vector3(x + dash * 0.5f, PaintY, z), new Vector3(dash, 0.02f, 0.15f), mat);
        }

        private static void CreateDashedLineZ(GameObject parent, string name, float z0, float z1, float x, Material mat, float dash, float gap)
        {
            int idx = 0;
            for (float z = z0; z < z1 - dash; z += dash + gap)
                CreateStrip(parent, $"{name}_{idx++}", new Vector3(x, PaintY, z + dash * 0.5f), new Vector3(0.15f, 0.02f, dash), mat);
        }

        private static void CreateCrosswalkZ(GameObject parent, string name, float x, float centerZ, float width, Material mat)
        {
            int stripes = width > 10f ? 6 : 5;
            float span = width - 1.4f;
            float step = span / (stripes - 1);
            for (int i = 0; i < stripes; i++)
                CreateStrip(parent, $"{name}_{i}", new Vector3(x, PaintY, centerZ - span * 0.5f + i * step), new Vector3(2.4f, 0.02f, 0.65f), mat);
        }

        private static void CreateCrosswalkX(GameObject parent, string name, float centerX, float z, float width, Material mat)
        {
            int stripes = width > 10f ? 6 : 5;
            float span = width - 1.4f;
            float step = span / (stripes - 1);
            for (int i = 0; i < stripes; i++)
                CreateStrip(parent, $"{name}_{i}", new Vector3(centerX - span * 0.5f + i * step, PaintY, z), new Vector3(0.65f, 0.02f, 2.4f), mat);
        }

        private static void CreateLaneArrow(GameObject parent, string name, Vector3 pos, float yaw, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            CreateStrip(go, "Shaft", new Vector3(0f, 0f, -0.45f), new Vector3(0.32f, 0.02f, 2.0f), mat, local: true);
            var hL = CreateStrip(go, "HeadL", new Vector3(-0.30f, 0f, 0.68f), new Vector3(0.30f, 0.02f, 0.95f), mat, local: true);
            hL.transform.localRotation = Quaternion.Euler(0f, 40f, 0f);
            var hR = CreateStrip(go, "HeadR", new Vector3(0.30f, 0f, 0.68f), new Vector3(0.30f, 0.02f, 0.95f), mat, local: true);
            hR.transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
        }

        private static int CreateStylizedTree(GameObject parent, string name, Vector3 pos, float scale, Material trunkMat, Material leaf1, Material leaf2)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(parent.transform, false);
            tree.transform.position = pos;
            tree.transform.localScale = Vector3.one * scale;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            trunk.transform.localScale = new Vector3(0.42f, 1.35f, 0.42f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            var c1 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c1.name = "CrownMain";
            c1.transform.SetParent(tree.transform, false);
            c1.transform.localPosition = new Vector3(0f, 3.5f, 0f);
            c1.transform.localScale = new Vector3(2.6f, 2.2f, 2.6f);
            c1.GetComponent<Renderer>().sharedMaterial = leaf1;
            UnityEngine.Object.DestroyImmediate(c1.GetComponent<Collider>());

            var c2 = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            c2.name = "CrownTop";
            c2.transform.SetParent(tree.transform, false);
            c2.transform.localPosition = new Vector3(0.32f, 4.4f, -0.2f);
            c2.transform.localScale = new Vector3(1.7f, 1.5f, 1.7f);
            c2.GetComponent<Renderer>().sharedMaterial = leaf2;
            UnityEngine.Object.DestroyImmediate(c2.GetComponent<Collider>());

            return 1;
        }

        private static void CreateFireHydrant(GameObject parent, string name, Vector3 pos, Material redMat)
        {
            var h = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            h.name = name;
            h.transform.SetParent(parent.transform, false);
            h.transform.position = pos + Vector3.up * 0.42f;
            h.transform.localScale = new Vector3(0.30f, 0.42f, 0.30f);
            h.GetComponent<Renderer>().sharedMaterial = redMat;
        }

        private static GameObject CreateBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool hasCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!hasCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) UnityEngine.Object.DestroyImmediate(c);
            }
            return go;
        }

        private static GameObject CreateStrip(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool local = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            if (local) go.transform.localPosition = pos;
            else go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.DestroyImmediate(c);
            return go;
        }

        private static void ReplaceCapsuleWithMeshCollider(GameObject go)
        {
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null) UnityEngine.Object.DestroyImmediate(cap);
            if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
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

        private static int MoveShopTrigger(string name, Vector3 pos, float yaw, Vector3 triggerSize)
        {
            var go = FindAnywhere(name);
            if (go == null) return 0;
            if (!go.activeSelf) go.SetActive(true);
            Undo.RecordObject(go.transform, "Relocate shop trigger " + go.name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            Undo.RecordObject(box, "Configure shop trigger collider " + go.name);
            box.enabled = true;
            box.isTrigger = true;
            box.size = triggerSize;
            box.center = new Vector3(0f, triggerSize.y * 0.5f, 0f);
            return 1;
        }

        private static int MoveIfExists(string name, Vector3 pos, float yaw)
        {
            var go = FindAnywhere(name);
            if (go == null) return 0;
            if (!go.activeSelf) go.SetActive(true);
            Undo.RecordObject(go.transform, "Relocate " + go.name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return 1;
        }

        private static int MoveSignIfExists(string name, Vector3 pos, float yaw)
        {
            var go = FindAnywhere(name);
            if (go == null) return 0;
            if (!go.activeSelf) go.SetActive(true);
            Undo.RecordObject(go.transform, "Relocate Sign " + go.name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var s = go.transform.localScale;
            go.transform.localScale = new Vector3(Mathf.Abs(s.x) > 0.001f ? Mathf.Abs(s.x) : 1f, Mathf.Abs(s.y) > 0.001f ? Mathf.Abs(s.y) : 1f, Mathf.Abs(s.z) > 0.001f ? Mathf.Abs(s.z) : 1f);
            for (int i = 0; i < go.transform.childCount; i++)
            {
                var ch = go.transform.GetChild(i);
                var cs = ch.localScale;
                if (cs.x < 0f || cs.y < 0f || cs.z < 0f)
                {
                    Undo.RecordObject(ch, "Normalize Sign child scale " + ch.name);
                    ch.localScale = new Vector3(Mathf.Abs(cs.x), Mathf.Abs(cs.y), Mathf.Abs(cs.z));
                }
            }
            return 1;
        }

        private static int MoveNpcIfExists(string name, Vector3 pos, float yaw)
        {
            var go = FindAnywhere(name);
            if (go == null) return 0;
            if (!go.activeSelf) go.SetActive(true);
            Undo.RecordObject(go.transform, "Relocate NPC " + go.name);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            SnapStandingToSidewalk(go.transform, SidewalkTopY);
            return 1;
        }

        private static void SnapStandingToSidewalk(Transform t, float sidewalkY)
        {
            bool found = false;
            float minY = float.MaxValue;

            var renderers = t.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                float ry = r.bounds.min.y;
                if (ry < minY)
                {
                    minY = ry;
                    found = true;
                }
            }

            if (!found)
            {
                var colliders = t.GetComponentsInChildren<Collider>(false);
                for (int i = 0; i < colliders.Length; i++)
                {
                    var c = colliders[i];
                    if (c == null || !c.enabled || c.isTrigger) continue;
                    float cy = c.bounds.min.y;
                    if (cy < minY)
                    {
                        minY = cy;
                        found = true;
                    }
                }
            }

            if (found)
            {
                float dy = Mathf.Clamp(sidewalkY - minY, -0.5f, 1.5f);
                if (Mathf.Abs(dy) > 0.001f)
                    t.position += new Vector3(0f, dy, 0f);
            }
        }

        private static GameObject FindAnywhere(string name)
        {
            var direct = GameObject.Find(name);
            if (direct != null) return direct;
            var all = Resources.FindObjectsOfTypeAll<GameObject>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].scene.IsValid() && all[i].name == name)
                    return all[i];
            }
            return null;
        }

        private static GameObject CreateGroup(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        private static void DestroyIfExists(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) Undo.DestroyObjectImmediate(go);
        }

        private static GameObject LoadPrefab(string relPath)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{relPath}.prefab");
        }

        private static GameObject[] LoadCarPrefabs()
        {
            var list = new List<GameObject>();
            string[] names = { "Car_Compact", "Car_Sedan", "Car_SUV" };
            for (int i = 0; i < names.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{VehicleDir}/{names[i]}.prefab");
                if (pf != null) list.Add(pf);
            }
            return list.ToArray();
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private static Material GetOrCreateMat(string name, Color color, float smoothness)
        {
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", color);
                else existing.color = color;
                if (existing.HasProperty("_Smoothness")) existing.SetFloat("_Smoothness", smoothness);
                return existing;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Material GetOrCreateSignMat(string name, string texPath)
        {
            string path = $"{MatDir}/{name}.mat";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                if (existing.HasProperty("_BaseMap")) existing.SetTexture("_BaseMap", tex);
                if (existing.HasProperty("_BaseColor")) existing.SetColor("_BaseColor", Color.white);
                return existing;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.25f);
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
