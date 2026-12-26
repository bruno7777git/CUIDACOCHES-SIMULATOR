#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Replica 1:1 el Plano Maestro aprobado de Hito 21 en Neighborhood_01.unity
    /// usando EXCLUSIVAMENTE los prefabs 3D reales del proyecto (Assets/_Project/Prefabs/Buildings/).
    /// </summary>
    public static class Hito21MasterBlueprintBuilder
    {
        private const string RootName = "Hito21_MasterCityBlocks";
        private const string MatDir = "Assets/_Project/Art/Materials/Hito21";
        private const string PrefabDir = "Assets/_Project/Prefabs/Buildings";

        [MenuItem("Cuidacoches/Fase 4/Build Master Blueprint 1:1 (Hito 21)")]
        public static void BuildFromMenu()
        {
            Build();
        }

        public static string Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";
            if (Application.isPlaying)
                return "ABORT: Salir de Play Mode primero.";

            EnsureFolder(MatDir);

            DestroyIfExists("Hito21_Urbano_BlockFillers");
            DestroyIfExists("Hito21_DenseCityBlocks");
            DestroyIfExists(RootName);

            int cleanedLegacy = CleanLegacyVisualClutter();

            // Cargar prefabs reales del proyecto
            var uDeptoA = LoadPrefab("Urbano/Bld_DeptoUrbano_A");
            var uDeptoB = LoadPrefab("Urbano/Bld_DeptoUrbano_B");
            var uDeptoC = LoadPrefab("Urbano/Bld_DeptoUrbano_C");
            var uLocalA = LoadPrefab("Urbano/Bld_LocalComercial_A");
            var uLocalB = LoadPrefab("Urbano/Bld_LocalComercial_B");
            var uCafe = LoadPrefab("Urbano/Bld_CafeteriaUrbana");
            var uAlmacen = LoadPrefab("Urbano/Bld_AlmacenMalaFama");
            var uContacto = LoadPrefab("Urbano/Bld_ContactoEsquina");
            var uFeria = LoadPrefab("Urbano/Bld_FeriaPuesto");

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

            var propBanco = LoadPrefab("Props/Prop_BancoParque");

            GameObject[] urbanoPool = { uDeptoA, uLocalA, uDeptoB, uCafe, uDeptoC, uLocalB, uAlmacen, uContacto };
            GameObject[] peligrosoPool = { pCasaA, pCasaB, pReducidor, pCasaA, pCasaB };

            // Materiales solo para bases (veredas, jardines, cancha y tribuna del estadio)
            Material matSwUrbano = GetOrCreateMat("Mat_H21_Sidewalk", new Color(0.56f, 0.58f, 0.60f));
            Material matSwPeligroso = GetOrCreateMat("Mat_H21_Sw_Peligroso", new Color(0.42f, 0.40f, 0.39f));
            Material matGrass = GetOrCreateMat("Mat_H21_PlazaGrass", new Color(0.22f, 0.44f, 0.26f));
            Material matRichGarden = GetOrCreateMat("Mat_H21_RichGarden", new Color(0.18f, 0.37f, 0.27f));
            Material matPitch = GetOrCreateMat("Mat_H21_StadiumPitch", new Color(0.18f, 0.48f, 0.28f));
            Material matWhite = GetOrCreateMat("Mat_H21_WhitePaint", new Color(0.92f, 0.94f, 0.96f));
            Material matRoof = GetOrCreateMat("Mat_H21_Roof", new Color(0.26f, 0.28f, 0.31f));
            Material matGold = GetOrCreateMat("Mat_H21_YellowLine", new Color(0.95f, 0.78f, 0.18f));
            Material matStadiumWall = GetOrCreateMat("Mat_H21_StadiumWall", new Color(0.56f, 0.46f, 0.28f));
            Material matStadiumRim = GetOrCreateMat("Mat_H21_StadiumRim", new Color(0.84f, 0.70f, 0.24f));

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Hito 21 Master Blueprint (Real Prefabs)");

            int placedPrefabs = 0;

            // ==================== 1. NO · URBANO (casas y deptos bien pegados medianera con medianera) ====================
            var gUrbano = CreateGroup(root, "01_NO_Urbano");
            placedPrefabs += BuildTightWallToWallBlock(gUrbano, "U_NW", -93f, -72f, 122f, 159f, matSwUrbano, urbanoPool, 0, 8.0f);
            placedPrefabs += BuildTightWallToWallBlock(gUrbano, "U_NC", -61f, -38f, 122f, 159f, matSwUrbano, urbanoPool, 3, 8.0f);
            placedPrefabs += BuildTightWallToWallBlock(gUrbano, "U_NE", -27f, -10f, 122f, 159f, matSwUrbano, urbanoPool, 5, 8.0f);

            // U_SW: Plaza Barrial verde (Oeste) + tira bien pegada de 4 edificios al Este (mirando al Este = 270°)
            CreateBlockBase(gUrbano, "U_SW_Base", -93f, -72f, 76f, 110f, matSwUrbano);
            CreateBox(gUrbano, "U_SW_PlazaGreen", new Vector3(-87f, 0.15f, 93f), new Vector3(10.5f, 0.08f, 31f), matGrass);
            placedPrefabs += PlacePrefab(gUrbano, "U_SW_Banco_1", propBanco, new Vector3(-87f, 0.20f, 100f), 270f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SW_Banco_2", propBanco, new Vector3(-87f, 0.20f, 86f), 270f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SW_Feria", uFeria, new Vector3(-87f, 0.20f, 93f), 270f);
            for (int r = 0; r < 4; r++)
            {
                float bz = 81f + r * 8.0f;
                placedPrefabs += PlacePrefab(gUrbano, $"U_SW_Row_{r}", urbanoPool[(r + 1) % urbanoPool.Length], new Vector3(-76.2f, 0.14f, bz), 270f);
            }

            placedPrefabs += BuildTightWallToWallBlock(gUrbano, "U_SC", -61f, -38f, 76f, 110f, matSwUrbano, urbanoPool, 1, 8.0f);

            // U_SE (comercios bien pegados frente a las calles Oeste=90° y Este=270°)
            CreateBlockBase(gUrbano, "U_SE_Base", -27f, -10f, 82f, 110f, matSwUrbano);
            placedPrefabs += PlacePrefab(gUrbano, "U_SE_Bld_0", uCafe, new Vector3(-22.8f, 0.14f, 105f), 90f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SE_Bld_1", uDeptoA, new Vector3(-22.8f, 0.14f, 97f), 90f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SE_Bld_2", uLocalB, new Vector3(-22.8f, 0.14f, 89f), 90f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SE_Bld_3", uDeptoB, new Vector3(-14.2f, 0.14f, 105f), 270f);
            placedPrefabs += PlacePrefab(gUrbano, "U_SE_Bld_4", uLocalA, new Vector3(-14.2f, 0.14f, 97f), 270f);

            // ==================== 2. NE · RICOS ====================
            var gRicos = CreateGroup(root, "02_NE_Ricos");
            // R_NW: Jardín + 2 Torres Residenciales (mirando Oeste=90° hacia Av. NS)
            CreateBlockBase(gRicos, "R_NW_Base", 15f, 36f, 122f, 159f, matSwUrbano);
            CreateBox(gRicos, "R_NW_Garden", new Vector3(25.5f, 0.15f, 140.5f), new Vector3(19.5f, 0.08f, 35f), matRichGarden);
            placedPrefabs += PlacePrefab(gRicos, "R_NW_TorreA", rTorre, new Vector3(25.5f, 0.18f, 149f), 90f);
            placedPrefabs += PlacePrefab(gRicos, "R_NW_TorreB", rTorre, new Vector3(25.5f, 0.18f, 131f), 90f);

            // R_NC: Club / Café Cheto al sur de la Dársena VIP (mirando Norte=180° hacia VIP)
            CreateBlockBase(gRicos, "R_NC_ClubBase", 47f, 72f, 122f, 136f, matSwUrbano);
            placedPrefabs += PlacePrefab(gRicos, "R_NC_CafeCheto", rCafeCheto, new Vector3(54f, 0.14f, 129f), 180f);
            placedPrefabs += PlacePrefab(gRicos, "R_NC_Garita", rGarita, new Vector3(66f, 0.14f, 129f), 180f);

            // R_NE: Jardín + 2 Torres Premium (mirando Este=270° hacia anillo)
            CreateBlockBase(gRicos, "R_NE_Base", 83f, 100f, 122f, 159f, matSwUrbano);
            CreateBox(gRicos, "R_NE_Garden", new Vector3(91.5f, 0.15f, 140.5f), new Vector3(15.5f, 0.08f, 35f), matRichGarden);
            placedPrefabs += PlacePrefab(gRicos, "R_NE_TorreA", rTorre, new Vector3(91.5f, 0.18f, 149f), 270f);
            placedPrefabs += PlacePrefab(gRicos, "R_NE_TorreB", rTorre, new Vector3(91.5f, 0.18f, 131f), 270f);

            // R_SW: Café Cheto + Garita + Torre
            CreateBlockBase(gRicos, "R_SW_Base", 15f, 36f, 82f, 110f, matSwUrbano);
            placedPrefabs += PlacePrefab(gRicos, "R_SW_CafeCheto", rCafeCheto, new Vector3(21f, 0.14f, 102f), 90f);
            placedPrefabs += PlacePrefab(gRicos, "R_SW_Torre", rTorre, new Vector3(30.5f, 0.14f, 96f), 0f);
            placedPrefabs += PlacePrefab(gRicos, "R_SW_Garita", rGarita, new Vector3(20f, 0.14f, 89f), 0f);

            // R_SC: Mansión A con parque verde (Norte=180°, Sur=0° hacia avenida)
            CreateBlockBase(gRicos, "R_SC_Base", 47f, 72f, 76f, 110f, matSwUrbano);
            CreateBox(gRicos, "R_SC_Garden", new Vector3(59.5f, 0.15f, 93f), new Vector3(23f, 0.08f, 32f), matRichGarden);
            placedPrefabs += PlacePrefab(gRicos, "R_SC_MansionA_N", rMansionA, new Vector3(59.5f, 0.18f, 101f), 180f);
            placedPrefabs += PlacePrefab(gRicos, "R_SC_MansionA_S", rMansionB, new Vector3(59.5f, 0.18f, 85f), 0f);

            // R_SE: Mansión B con parque verde
            CreateBlockBase(gRicos, "R_SE_Base", 83f, 100f, 76f, 110f, matSwUrbano);
            CreateBox(gRicos, "R_SE_Garden", new Vector3(91.5f, 0.15f, 93f), new Vector3(15.5f, 0.08f, 32f), matRichGarden);
            placedPrefabs += PlacePrefab(gRicos, "R_SE_MansionB_N", rMansionB, new Vector3(91.5f, 0.18f, 101f), 270f);
            placedPrefabs += PlacePrefab(gRicos, "R_SE_MansionB_S", rMansionA, new Vector3(91.5f, 0.18f, 85f), 0f);

            // ==================== 3. SO · PELIGROSO (casas bien pegadas mirando a la calle) ====================
            var gPel = CreateGroup(root, "03_SO_Peligroso");
            // P_NW: Boliche A (mirando Norte=180° a la avenida) + casas pegadas (Oeste=90°, Este=270°, Sur=0°)
            CreateBlockBase(gPel, "P_NW_Base", -93f, -76f, 18f, 52f, matSwPeligroso);
            placedPrefabs += PlacePrefab(gPel, "P_NW_BolicheA", pBolicheA, new Vector3(-84.5f, 0.14f, 46.5f), 180f);
            placedPrefabs += PlacePrefab(gPel, "P_NW_Casa1", pCasaA, new Vector3(-88.5f, 0.14f, 36.5f), 90f);
            placedPrefabs += PlacePrefab(gPel, "P_NW_Casa2", pCasaB, new Vector3(-80.5f, 0.14f, 36.5f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_NW_Casa3", pCasaB, new Vector3(-88.5f, 0.14f, 29.0f), 90f);
            placedPrefabs += PlacePrefab(gPel, "P_NW_Casa4", pCasaA, new Vector3(-80.5f, 0.14f, 29.0f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_NW_Casa5", pReducidor, new Vector3(-84.5f, 0.14f, 22.0f), 0f);

            // P_NC: Reducidor + Casas bien pegadas
            placedPrefabs += BuildTightWallToWallBlock(gPel, "P_NC", -65f, -44f, 18f, 52f, matSwPeligroso, peligrosoPool, 0, 7.4f);

            // P_SW: Boliche Nocturno B + Casas bien pegadas (Norte=180°, Oeste=90°, Este=270°, Sur=0°)
            CreateBlockBase(gPel, "P_SW_Base", -93f, -64f, -31f, 6f, matSwPeligroso);
            placedPrefabs += PlacePrefab(gPel, "P_SW_BolicheB", pBolicheB, new Vector3(-86.5f, 0.14f, 0.5f), 180f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaN1", pCasaA, new Vector3(-77.5f, 0.14f, 0.5f), 180f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaN2", pCasaB, new Vector3(-69.5f, 0.14f, 0.5f), 180f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaM1", pCasaB, new Vector3(-88f, 0.14f, -10.5f), 90f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaM2", pCasaA, new Vector3(-79f, 0.14f, -10.5f), 90f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaM3", pReducidor, new Vector3(-69.5f, 0.14f, -10.5f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS1", pCasaA, new Vector3(-88f, 0.14f, -20.5f), 90f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS2", pCasaB, new Vector3(-79f, 0.14f, -20.5f), 0f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS3", pCasaA, new Vector3(-69.5f, 0.14f, -20.5f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS4", pCasaB, new Vector3(-86.5f, 0.14f, -27.5f), 0f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS5", pCasaA, new Vector3(-77.5f, 0.14f, -27.5f), 0f);
            placedPrefabs += PlacePrefab(gPel, "P_SW_CasaS6", pCasaB, new Vector3(-69.5f, 0.14f, -27.5f), 0f);

            // P_SC: Garito Clandestino + tira de casas pegadas
            CreateBlockBase(gPel, "P_SC_Base", -53f, -44f, -31f, 6f, matSwPeligroso);
            placedPrefabs += PlacePrefab(gPel, "P_SC_Garito", pGarito, new Vector3(-48.5f, 0.14f, -1f), 180f);
            placedPrefabs += PlacePrefab(gPel, "P_SC_Casa1", pCasaA, new Vector3(-48.5f, 0.14f, -11.5f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_SC_Casa2", pCasaB, new Vector3(-48.5f, 0.14f, -19.0f), 270f);
            placedPrefabs += PlacePrefab(gPel, "P_SC_Casa3", pCasaA, new Vector3(-48.5f, 0.14f, -26.5f), 0f);

            // P_SE (detrás de Cuadra 1, bien pegado)
            placedPrefabs += BuildTightWallToWallBlock(gPel, "P_SE", -33f, -15f, -31f, 6f, matSwPeligroso, peligrosoPool, 2, 7.4f);

            // ==================== 4. SE · ESTADIO ====================
            var gEst = CreateGroup(root, "04_SE_Estadio");
            float ex = 84f, ez = 11f;
            CreateBlockBase(gEst, "Estadio_ExplanadaBase", 68f, 100f, -29f, 51f, matSwUrbano);

            // Cancha verde interior + tribunas perimetrales
            CreateBox(gEst, "Estadio_Cancha", new Vector3(ex, 0.25f, ez), new Vector3(17f, 0.20f, 48f), matPitch);
            CreateBox(gEst, "Estadio_LineaMedia", new Vector3(ex, 0.38f, ez), new Vector3(16.5f, 0.04f, 0.45f), matWhite);
            CreateBox(gEst, "Estadio_Tribuna_W", new Vector3(ex - 11.5f, 6.5f, ez), new Vector3(6f, 13f, 60f), matStadiumWall);
            CreateBox(gEst, "Estadio_Tribuna_E", new Vector3(ex + 11.5f, 6.5f, ez), new Vector3(6f, 13f, 60f), matStadiumWall);
            CreateBox(gEst, "Estadio_Tribuna_N", new Vector3(ex, 6.5f, ez + 27f), new Vector3(29f, 13f, 6f), matStadiumWall);
            CreateBox(gEst, "Estadio_Tribuna_S", new Vector3(ex, 6.5f, ez - 27f), new Vector3(29f, 13f, 6f), matStadiumWall);
            CreateBox(gEst, "Estadio_Rim_W", new Vector3(ex - 11.5f, 13.3f, ez), new Vector3(6.4f, 0.7f, 60.4f), matStadiumRim);
            CreateBox(gEst, "Estadio_Rim_E", new Vector3(ex + 11.5f, 13.3f, ez), new Vector3(6.4f, 0.7f, 60.4f), matStadiumRim);
            CreateBox(gEst, "Estadio_Rim_N", new Vector3(ex, 13.3f, ez + 27f), new Vector3(29.4f, 0.7f, 6.4f), matStadiumRim);
            CreateBox(gEst, "Estadio_Rim_S", new Vector3(ex, 13.3f, ez - 27f), new Vector3(29.4f, 0.7f, 6.4f), matStadiumRim);

            // Fachada 3D real del estadio mirando Oeste (90°) hacia la playa de estacionamiento
            placedPrefabs += PlacePrefab(gEst, "Estadio_Fachada3D", eFachada, new Vector3(ex - 13.5f, 0.14f, ez), 90f);

            // 4 Torres de iluminación
            Vector3[] towerPos =
            {
                new Vector3(ex - 13f, 11f, ez + 28f),
                new Vector3(ex + 13f, 11f, ez + 28f),
                new Vector3(ex - 13f, 11f, ez - 28f),
                new Vector3(ex + 13f, 11f, ez - 28f)
            };
            for (int t = 0; t < towerPos.Length; t++)
            {
                CreateBox(gEst, $"Estadio_LightTower_{t}", towerPos[t], new Vector3(1.2f, 22f, 1.2f), matRoof);
                CreateBox(gEst, $"Estadio_LightHead_{t}", new Vector3(towerPos[t].x, 22.4f, towerPos[t].z), new Vector3(3.2f, 1.0f, 1.6f), matGold);
            }

            // Galpón 3D real + 2 Puestos de Choripán 3D reales
            placedPrefabs += PlacePrefab(gEst, "Estadio_Galpon_N", eGalpon, new Vector3(76f, 0.14f, 47f), 0f);
            placedPrefabs += PlacePrefab(gEst, "Estadio_PuestoChori_N", eChori, new Vector3(91f, 0.14f, 47f), 0f);
            placedPrefabs += PlacePrefab(gEst, "Estadio_PuestoChori_S", eChori, new Vector3(74f, 0.14f, -25.5f), 180f);

            string navMsg = BakeNavMesh();

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            return $"OK: {RootName} construido con {placedPrefabs} prefabs 3D reales (cleanedLegacy={cleanedLegacy}) | {navMsg}";
        }

        private static GameObject LoadPrefab(string relPath)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/{relPath}.prefab");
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

        private static int BuildTightWallToWallBlock(
            GameObject parent,
            string prefix,
            float x0, float x1, float z0, float z1,
            Material sidewalkMat,
            GameObject[] pool,
            int seedOffset,
            float stepZ)
        {
            CreateBlockBase(parent, prefix + "_Base", x0, x1, z0, z1, sidewalkMat);
            float midX = (x0 + x1) * 0.5f;
            float spanX = x1 - x0;
            // Dos filas espalda contra espalda: Oeste mira al Oeste (90°), Este mira al Este (270°)
            float offsetX = Mathf.Min(4.3f, spanX * 0.26f);
            float[] xs = { midX - offsetX, midX + offsetX };
            float[] yaws = { 90f, 270f };

            float usableZ = (z1 - z0) - 2.0f;
            int rows = Mathf.Max(3, Mathf.FloorToInt(usableZ / stepZ));
            float totalLen = (rows - 1) * stepZ;
            float startZ = (z0 + z1) * 0.5f - totalLen * 0.5f;

            int placed = 0;
            int idx = 0;
            for (int c = 0; c < 2; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    float bz = startZ + r * stepZ;
                    var pf = pool[(seedOffset + idx) % pool.Length];
                    placed += PlacePrefab(parent, $"{prefix}_Bld_{idx:00}", pf, new Vector3(xs[c], 0.14f, bz), yaws[c]);
                    idx++;
                }
            }
            return placed;
        }

        private static int CleanLegacyVisualClutter()
        {
            int count = 0;
            var exp = GameObject.Find("WorldExpansion_Fase4");
            if (exp != null)
            {
                for (int i = 0; i < exp.transform.childCount; i++)
                {
                    var ch = exp.transform.GetChild(i);
                    if (ch.name == "World_MasterGround") continue;
                    if (ch.gameObject.activeSelf)
                    {
                        Undo.RecordObject(ch.gameObject, "Hide legacy expansion visual");
                        ch.gameObject.SetActive(false);
                        count++;
                    }
                }
            }

            string[] districtContainers = { "Districts_LifeAndBuildings3D", "Distrito_Urbano", "Distrito_Estadio", "Distrito_Peligroso", "Distrito_Ricos" };
            foreach (var cname in districtContainers)
            {
                var cgo = GameObject.Find(cname);
                if (cgo == null) continue;
                for (int i = 0; i < cgo.transform.childCount; i++)
                {
                    var ch = cgo.transform.GetChild(i);
                    string n = ch.name;
                    if (n.Contains("StreetZone") || n.Contains("Spawner") || n.Contains("Lider")
                        || n.Contains("Broker") || n.Contains("Garito_Interior") || n.Contains("Sign_"))
                        continue;
                    if (ch.gameObject.activeSelf)
                    {
                        Undo.RecordObject(ch.gameObject, "Hide replaced district visual");
                        ch.gameObject.SetActive(false);
                        count++;
                    }
                }
            }
            return count;
        }

        private static void CreateBlockBase(GameObject parent, string name, float x0, float x1, float z0, float z1, Material mat)
        {
            CreateBox(parent, name, new Vector3((x0 + x1) * 0.5f, 0.06f, (z0 + z1) * 0.5f), new Vector3((x1 - x0) + 1.6f, 0.14f, (z1 - z0) + 1.6f), mat);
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

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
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
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.16f);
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
