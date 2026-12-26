#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Construye la red vial aprobada de Hito 21 (Opción A v2: Cruz + Anillo + Rotonda)
    /// en Neighborhood_01.unity: avenidas doble mano de 2 carriles, doble línea amarilla,
    /// sendas peatonales, cordones de color (rojo puntual de 1-2 autos), semáforos y cartelería.
    /// </summary>
    public static class Hito21RoadNetworkBuilder
    {
        private const string RootName = "Hito21_RoadNetwork";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Hito21";

        // Centro de la rotonda / plaza (conectado al eje X=3.5 de Cuadra 1)
        private static readonly Vector2 Center = new Vector2(3.5f, 64f);

        // Límites del anillo perimetral
        private const float HalfSpanX = 105f;
        private const float HalfSpanZ = 104f;

        private const float AvenueWidth = 12f;      // 2 carriles (6 m por mano)
        private const float RingWidth = 11f;        // Anillo exterior 2 carriles
        private const float LocalStreetWidth = 8.5f;
        private const float SidewalkWidth = 3.0f;

        private const float RoundaboutOuterR = 18.5f;
        private const float RoundaboutInnerR = 8.5f;

        private const float RoadTopY = 0.015f;
        private const float PaintY = 0.032f;
        private const float CurbHeight = 0.18f;
        private const float CurbThickness = 0.36f;

        [MenuItem("Cuidacoches/Fase 4/Build Hito 21 Road Network (Opcion A v2)")]
        public static void BuildFromMenu()
        {
            Build();
        }

        public static string Build()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
            {
                return "ABORT: La escena activa debe ser Neighborhood_01.";
            }

            if (Application.isPlaying)
            {
                return "ABORT: Salir de Play Mode antes de construir la red vial.";
            }

            EnsureFolder(MaterialFolder);

            Material matAsphalt = GetOrCreateMat("Mat_H21_Asphalt", new Color(0.16f, 0.17f, 0.20f));
            Material matSidewalk = GetOrCreateMat("Mat_H21_Sidewalk", new Color(0.58f, 0.59f, 0.60f));
            Material matGrass = GetOrCreateMat("Mat_H21_PlazaGrass", new Color(0.22f, 0.44f, 0.26f));
            Material matYellow = GetOrCreateMat("Mat_H21_YellowLine", new Color(0.95f, 0.78f, 0.18f));
            Material matWhite = GetOrCreateMat("Mat_H21_WhitePaint", new Color(0.92f, 0.94f, 0.96f));
            Material matCurbGray = GetOrCreateMat("Mat_H21_Curb_Gray", new Color(0.62f, 0.64f, 0.67f));
            Material matCurbYellow = GetOrCreateMat("Mat_H21_Curb_Yellow", new Color(0.95f, 0.76f, 0.14f));
            Material matCurbRed = GetOrCreateMat("Mat_H21_Curb_Red", new Color(0.86f, 0.22f, 0.22f));
            Material matCurbVip = GetOrCreateMat("Mat_H21_Curb_VIP", new Color(0.18f, 0.68f, 0.42f));
            Material matSignBlue = GetOrCreateMat("Mat_H21_Sign_Blue", new Color(0.12f, 0.34f, 0.78f));
            Material matSignRed = GetOrCreateMat("Mat_H21_Sign_Red", new Color(0.82f, 0.16f, 0.16f));
            Material matSignGreen = GetOrCreateMat("Mat_H21_Sign_Green", new Color(0.10f, 0.52f, 0.26f));
            Material matPole = GetOrCreateMat("Mat_H21_MetalPole", new Color(0.25f, 0.27f, 0.30f));

            // Reemplazar instancia previa para que sea 100% idempotente
            var existing = GameObject.Find(RootName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Hito 21 Road Network");

            var grpAvenues = CreateGroup(root, "01_Avenues_2Lane");
            var grpRing = CreateGroup(root, "02_OuterRing_2Lane");
            var grpLocal = CreateGroup(root, "03_Neighborhood_LocalStreets");
            var grpRoundabout = CreateGroup(root, "04_CentralRoundabout_Plaza");
            var grpMarkings = CreateGroup(root, "05_LaneMarkings_Crosswalks");
            var grpCurbs = CreateGroup(root, "06_Curbs_ColorCoded");
            var grpLights = CreateGroup(root, "07_TrafficLights");
            var grpSigns = CreateGroup(root, "08_VerticalSigns");

            float minX = Center.x - HalfSpanX;
            float maxX = Center.x + HalfSpanX;
            float minZ = Center.y - HalfSpanZ;
            float maxZ = Center.y + HalfSpanZ;

            // 1. Avenidas principales (Cruz de 2 carriles)
            // Eje Este-Oeste (dividido en dos tramos para dejar libre la rotonda)
            float armLenX = HalfSpanX - RoundaboutOuterR + 4f;
            CreateRoadSlab(grpAvenues, "Av_EW_West", new Vector3(Center.x - RoundaboutOuterR - armLenX * 0.5f + 2f, RoadTopY - 0.1f, Center.y), new Vector3(armLenX + 4f, 0.2f, AvenueWidth), matAsphalt);
            CreateRoadSlab(grpAvenues, "Av_EW_East", new Vector3(Center.x + RoundaboutOuterR + armLenX * 0.5f - 2f, RoadTopY - 0.1f, Center.y), new Vector3(armLenX + 4f, 0.2f, AvenueWidth), matAsphalt);

            // Eje Norte-Sur (dividido en dos tramos)
            float armLenZ = HalfSpanZ - RoundaboutOuterR + 4f;
            CreateRoadSlab(grpAvenues, "Av_NS_South", new Vector3(Center.x, RoadTopY - 0.1f, Center.y - RoundaboutOuterR - armLenZ * 0.5f + 2f), new Vector3(AvenueWidth, 0.2f, armLenZ + 4f), matAsphalt);
            CreateRoadSlab(grpAvenues, "Av_NS_North", new Vector3(Center.x, RoadTopY - 0.1f, Center.y + RoundaboutOuterR + armLenZ * 0.5f - 2f), new Vector3(AvenueWidth, 0.2f, armLenZ + 4f), matAsphalt);

            // Doble línea amarilla central en las 4 ramas de la cruz
            float yStartW = minX + RingWidth * 0.5f + 2f;
            float yEndW = Center.x - RoundaboutOuterR - 4.5f;
            CreateDoubleYellowLineX(grpMarkings, "DoubleYellow_W", yStartW, yEndW, Center.y, matYellow);

            float yStartE = Center.x + RoundaboutOuterR + 4.5f;
            float yEndE = maxX - RingWidth * 0.5f - 2f;
            CreateDoubleYellowLineX(grpMarkings, "DoubleYellow_E", yStartE, yEndE, Center.y, matYellow);

            float yStartS = minZ + RingWidth * 0.5f + 2f;
            float yEndS = Center.y - RoundaboutOuterR - 4.5f;
            CreateDoubleYellowLineZ(grpMarkings, "DoubleYellow_S", yStartS, yEndS, Center.x, matYellow);

            float yStartN = Center.y + RoundaboutOuterR + 4.5f;
            float yEndN = maxZ - RingWidth * 0.5f - 2f;
            CreateDoubleYellowLineZ(grpMarkings, "DoubleYellow_N", yStartN, yEndN, Center.x, matYellow);

            // 2. Anillo perimetral de 2 carriles
            float ringSpanX = HalfSpanX * 2f + RingWidth;
            float ringSpanZ = HalfSpanZ * 2f + RingWidth;
            CreateRoadSlab(grpRing, "Ring_North", new Vector3(Center.x, RoadTopY - 0.1f, maxZ), new Vector3(ringSpanX, 0.2f, RingWidth), matAsphalt);
            CreateRoadSlab(grpRing, "Ring_South", new Vector3(Center.x, RoadTopY - 0.1f, minZ), new Vector3(ringSpanX, 0.2f, RingWidth), matAsphalt);
            CreateRoadSlab(grpRing, "Ring_West", new Vector3(minX, RoadTopY - 0.1f, Center.y), new Vector3(RingWidth, 0.2f, ringSpanZ), matAsphalt);
            CreateRoadSlab(grpRing, "Ring_East", new Vector3(maxX, RoadTopY - 0.1f, Center.y), new Vector3(RingWidth, 0.2f, ringSpanZ), matAsphalt);

            // Líneas discontinuas del anillo
            CreateDashedLineX(grpMarkings, "RingDash_N", minX + 10f, maxX - 10f, maxZ, matYellow, 4f, 4f);
            CreateDashedLineX(grpMarkings, "RingDash_S", minX + 10f, maxX - 10f, minZ, matYellow, 4f, 4f);
            CreateDashedLineZ(grpMarkings, "RingDash_W", minZ + 10f, maxZ - 10f, minX, matYellow, 4f, 4f);
            CreateDashedLineZ(grpMarkings, "RingDash_E", minZ + 10f, maxZ - 10f, maxX, matYellow, 4f, 4f);

            // 3. Calles internas con identidad propia por cuadrante
            // NO — Urbano (grilla comercial prolija)
            CreateRoadSlab(grpLocal, "Urbano_NS_1", new Vector3(Center.x - 36f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(LocalStreetWidth, 0.2f, 92f), matAsphalt);
            CreateRoadSlab(grpLocal, "Urbano_NS_2", new Vector3(Center.x - 70f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(LocalStreetWidth, 0.2f, 92f), matAsphalt);
            CreateRoadSlab(grpLocal, "Urbano_EW_Mid", new Vector3(Center.x - 53f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(92f, 0.2f, LocalStreetWidth), matAsphalt);

            // NE — Ricos (avenida amplia + dársena VIP)
            CreateRoadSlab(grpLocal, "Ricos_NS_1", new Vector3(Center.x + 38f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(LocalStreetWidth, 0.2f, 92f), matAsphalt);
            CreateRoadSlab(grpLocal, "Ricos_NS_2", new Vector3(Center.x + 74f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(LocalStreetWidth, 0.2f, 92f), matAsphalt);
            CreateRoadSlab(grpLocal, "Ricos_EW_Mid", new Vector3(Center.x + 56f, RoadTopY - 0.11f, Center.y + 52f), new Vector3(92f, 0.2f, LocalStreetWidth), matAsphalt);
            CreateRoadSlab(grpLocal, "Ricos_VIP_Bay", new Vector3(Center.x + 56f, RoadTopY - 0.11f, Center.y + 82f), new Vector3(26f, 0.2f, 16f), matAsphalt);
            CreateStrip(grpMarkings, "Ricos_VIP_Border", new Vector3(Center.x + 56f, PaintY, Center.y + 74.2f), new Vector3(26f, 0.02f, 0.45f), matCurbVip);

            // SO — Peligroso (cuadras más cortas / quebradas)
            CreateRoadSlab(grpLocal, "Peligroso_NS_1", new Vector3(Center.x - 42f, RoadTopY - 0.11f, Center.y - 52f), new Vector3(LocalStreetWidth, 0.2f, 92f), matAsphalt);
            CreateRoadSlab(grpLocal, "Peligroso_NS_2_N", new Vector3(Center.x - 74f, RoadTopY - 0.11f, Center.y - 30f), new Vector3(LocalStreetWidth, 0.2f, 48f), matAsphalt);
            CreateRoadSlab(grpLocal, "Peligroso_NS_2_S", new Vector3(Center.x - 62f, RoadTopY - 0.11f, Center.y - 76f), new Vector3(LocalStreetWidth, 0.2f, 48f), matAsphalt);
            CreateRoadSlab(grpLocal, "Peligroso_EW_Mid", new Vector3(Center.x - 53f, RoadTopY - 0.11f, Center.y - 52f), new Vector3(92f, 0.2f, LocalStreetWidth), matAsphalt);

            // SE — Estadio (playa de estacionamiento dedicada con plazas marcadas)
            CreateRoadSlab(grpLocal, "Estadio_ParkingLot", new Vector3(Center.x + 38f, RoadTopY - 0.11f, Center.y - 52f), new Vector3(42f, 0.2f, 64f), matAsphalt);
            CreateRoadSlab(grpLocal, "Estadio_Access_N", new Vector3(Center.x + 38f, RoadTopY - 0.11f, Center.y - 16f), new Vector3(LocalStreetWidth, 0.2f, 26f), matAsphalt);
            CreateRoadSlab(grpLocal, "Estadio_Access_S", new Vector3(Center.x + 38f, RoadTopY - 0.11f, Center.y - 88f), new Vector3(LocalStreetWidth, 0.2f, 26f), matAsphalt);
            for (int r = -2; r <= 2; r++)
            {
                CreateStrip(grpMarkings, $"Estadio_BayLine_{r}", new Vector3(Center.x + 38f, PaintY, Center.y - 52f + r * 11f), new Vector3(34f, 0.02f, 0.28f), matWhite);
            }

            // 4. Rotonda / Plaza Central (MeshCollider plano en vez de CapsuleCollider gigante)
            var outerDisk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerDisk.name = "Roundabout_Asphalt";
            outerDisk.transform.SetParent(grpRoundabout.transform, false);
            outerDisk.transform.position = new Vector3(Center.x, -0.04f, Center.y);
            outerDisk.transform.localScale = new Vector3(RoundaboutOuterR * 2f, 0.06f, RoundaboutOuterR * 2f);
            outerDisk.GetComponent<Renderer>().sharedMaterial = matAsphalt;
            ReplaceCapsuleWithMeshCollider(outerDisk);

            var innerCurb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerCurb.name = "Plaza_CurbRing";
            innerCurb.transform.SetParent(grpRoundabout.transform, false);
            innerCurb.transform.position = new Vector3(Center.x, 0.08f, Center.y);
            innerCurb.transform.localScale = new Vector3((RoundaboutInnerR + 0.55f) * 2f, 0.08f, (RoundaboutInnerR + 0.55f) * 2f);
            innerCurb.GetComponent<Renderer>().sharedMaterial = matCurbYellow;
            ReplaceCapsuleWithMeshCollider(innerCurb);

            var innerGrass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            innerGrass.name = "Plaza_CenterGrass";
            innerGrass.transform.SetParent(grpRoundabout.transform, false);
            innerGrass.transform.position = new Vector3(Center.x, 0.11f, Center.y);
            innerGrass.transform.localScale = new Vector3(RoundaboutInnerR * 2f, 0.08f, RoundaboutInnerR * 2f);
            innerGrass.GetComponent<Renderer>().sharedMaterial = matGrass;
            ReplaceCapsuleWithMeshCollider(innerGrass);

            // 5. Sendas peatonales en las 4 bocas de la rotonda + líneas de detención
            CreateCrosswalkZ(grpMarkings, "Crosswalk_West", Center.x - RoundaboutOuterR - 2.2f, Center.y, AvenueWidth, matWhite);
            CreateCrosswalkZ(grpMarkings, "Crosswalk_East", Center.x + RoundaboutOuterR + 2.2f, Center.y, AvenueWidth, matWhite);
            CreateCrosswalkX(grpMarkings, "Crosswalk_North", Center.x, Center.y + RoundaboutOuterR + 2.2f, AvenueWidth, matWhite);
            CreateCrosswalkX(grpMarkings, "Crosswalk_South", Center.x, Center.y - RoundaboutOuterR - 2.2f, AvenueWidth, matWhite);

            // Líneas de detención
            CreateStrip(grpMarkings, "StopLine_W", new Vector3(Center.x - RoundaboutOuterR - 4.4f, PaintY, Center.y - 3f), new Vector3(0.45f, 0.02f, 5.4f), matWhite);
            CreateStrip(grpMarkings, "StopLine_E", new Vector3(Center.x + RoundaboutOuterR + 4.4f, PaintY, Center.y + 3f), new Vector3(0.45f, 0.02f, 5.4f), matWhite);
            CreateStrip(grpMarkings, "StopLine_N", new Vector3(Center.x - 3f, PaintY, Center.y + RoundaboutOuterR + 4.4f), new Vector3(5.4f, 0.02f, 0.45f), matWhite);
            CreateStrip(grpMarkings, "StopLine_S", new Vector3(Center.x + 3f, PaintY, Center.y - RoundaboutOuterR - 4.4f), new Vector3(5.4f, 0.02f, 0.45f), matWhite);

            // 6. Cordones de color (rojo puntual: 1-2 autos = 7 m, NUNCA cuadra entera)
            // Eje Este-Oeste lado Norte (Urbano + Ricos)
            float curbZN = Center.y + AvenueWidth * 0.5f + CurbThickness * 0.5f;
            float curbZS = Center.y - AvenueWidth * 0.5f - CurbThickness * 0.5f;

            // Urbano (Oeste, lado Norte) — rojo puntual en esquina y acceso, resto gris/amarillo
            CreateCurbX(grpCurbs, "Curb_Urbano_Red1", minX + 10f, minX + 17f, curbZN, matCurbRed);
            CreateCurbX(grpCurbs, "Curb_Urbano_Gray1", minX + 17f, Center.x - 58f, curbZN, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Urbano_Yellow", Center.x - 58f, Center.x - 42f, curbZN, matCurbYellow);
            CreateCurbX(grpCurbs, "Curb_Urbano_Gray2", Center.x - 42f, Center.x - 28f, curbZN, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Urbano_Red2", Center.x - 28f, Center.x - 21f, curbZN, matCurbRed);

            // Ricos (Este, lado Norte) — VIP + gris, rojo puntual en esquina
            CreateCurbX(grpCurbs, "Curb_Ricos_Red1", Center.x + 21f, Center.x + 28f, curbZN, matCurbRed);
            CreateCurbX(grpCurbs, "Curb_Ricos_Gray1", Center.x + 28f, Center.x + 42f, curbZN, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Ricos_VIP1", Center.x + 42f, Center.x + 68f, curbZN, matCurbVip);
            CreateCurbX(grpCurbs, "Curb_Ricos_VIP2", Center.x + 74f, maxX - 10f, curbZN, matCurbVip);

            // Peligroso (Oeste, lado Sur) — 2 tramos cortos rojos (1-2 autos), resto gris/amarillo
            CreateCurbX(grpCurbs, "Curb_Peligroso_Red1", minX + 10f, minX + 17f, curbZS, matCurbRed);
            CreateCurbX(grpCurbs, "Curb_Peligroso_Gray1", minX + 17f, Center.x - 66f, curbZS, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Peligroso_Red2", Center.x - 66f, Center.x - 59f, curbZS, matCurbRed);
            CreateCurbX(grpCurbs, "Curb_Peligroso_Gray2", Center.x - 59f, Center.x - 40f, curbZS, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Peligroso_Yellow", Center.x - 40f, Center.x - 26f, curbZS, matCurbYellow);
            CreateCurbX(grpCurbs, "Curb_Peligroso_Gray3", Center.x - 26f, Center.x - 21f, curbZS, matCurbGray);

            // Estadio (Este, lado Sur) — amarillo breve + gris, rojo solo en boca de acceso
            CreateCurbX(grpCurbs, "Curb_Estadio_Yellow", Center.x + 21f, Center.x + 34f, curbZS, matCurbYellow);
            CreateCurbX(grpCurbs, "Curb_Estadio_Gray1", Center.x + 34f, Center.x + 56f, curbZS, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Estadio_Red1", Center.x + 56f, Center.x + 63f, curbZS, matCurbRed);
            CreateCurbX(grpCurbs, "Curb_Estadio_Gray2", Center.x + 63f, maxX - 17f, curbZS, matCurbGray);
            CreateCurbX(grpCurbs, "Curb_Estadio_Red2", maxX - 17f, maxX - 10f, curbZS, matCurbRed);

            // Veredas angostas laterales sobre la cruz (solo donde no chocan con calles internas)
            CreateSidewalkStrip(grpCurbs, "Sidewalk_AvW_N", new Vector3(Center.x - 62f, 0.08f, Center.y + AvenueWidth * 0.5f + SidewalkWidth * 0.5f), new Vector3(72f, 0.16f, SidewalkWidth), matSidewalk);
            CreateSidewalkStrip(grpCurbs, "Sidewalk_AvE_N", new Vector3(Center.x + 62f, 0.08f, Center.y + AvenueWidth * 0.5f + SidewalkWidth * 0.5f), new Vector3(72f, 0.16f, SidewalkWidth), matSidewalk);
            CreateSidewalkStrip(grpCurbs, "Sidewalk_AvW_S", new Vector3(Center.x - 62f, 0.08f, Center.y - AvenueWidth * 0.5f - SidewalkWidth * 0.5f), new Vector3(72f, 0.16f, SidewalkWidth), matSidewalk);
            CreateSidewalkStrip(grpCurbs, "Sidewalk_AvE_S", new Vector3(Center.x + 62f, 0.08f, Center.y - AvenueWidth * 0.5f - SidewalkWidth * 0.5f), new Vector3(72f, 0.16f, SidewalkWidth), matSidewalk);

            // 7. Semáforos sincronizados en las 4 bocas de la rotonda
            CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_NW", new Vector3(Center.x - 16f, 0f, Center.y + 16f), 180f, matPole);
            CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_NE", new Vector3(Center.x + 16f, 0f, Center.y + 16f), 270f, matPole);
            CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_SW", new Vector3(Center.x - 16f, 0f, Center.y - 16f), 90f, matPole);
            CreateTrafficLightPole(grpLights, "TrafficLight_Roundabout_SE", new Vector3(Center.x + 16f, 0f, Center.y - 16f), 0f, matPole);

            // 8. Cartelería vertical (P / VIP / Ø Prohibido estacionar)
            CreateVerticalSign(grpSigns, "Sign_P_Urbano", new Vector3(Center.x - 50f, 0f, Center.y + 9.2f), matPole, matSignBlue);
            CreateVerticalSign(grpSigns, "Sign_VIP_Ricos", new Vector3(Center.x + 56f, 0f, Center.y + 9.2f), matPole, matSignGreen);
            CreateVerticalSign(grpSigns, "Sign_NoPark_Peligroso", new Vector3(Center.x - 62.5f, 0f, Center.y - 9.2f), matPole, matSignRed);
            CreateVerticalSign(grpSigns, "Sign_NoPark_Estadio", new Vector3(Center.x + 59.5f, 0f, Center.y - 9.2f), matPole, matSignRed);

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            return $"OK: {RootName} construido en {scene.name} (2-lane cruz + anillo + rotonda + sendas + cordones cortos + 4 semáforos + 4 carteles).";
        }

        private static GameObject CreateGroup(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        private static void ReplaceCapsuleWithMeshCollider(GameObject go)
        {
            var cap = go.GetComponent<CapsuleCollider>();
            if (cap != null) Object.DestroyImmediate(cap);
            if (go.GetComponent<MeshCollider>() == null) go.AddComponent<MeshCollider>();
        }

        private static void CreateRoadSlab(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateSidewalkStrip(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            CreateRoadSlab(parent, name, pos, scale, mat);
        }

        private static void CreateStrip(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
        }

        private static void CreateDoubleYellowLineX(GameObject parent, string name, float xStart, float xEnd, float z, Material mat)
        {
            float len = Mathf.Abs(xEnd - xStart);
            if (len < 1f) return;
            float cx = (xStart + xEnd) * 0.5f;
            CreateStrip(parent, name + "_A", new Vector3(cx, PaintY, z - 0.16f), new Vector3(len, 0.02f, 0.14f), mat);
            CreateStrip(parent, name + "_B", new Vector3(cx, PaintY, z + 0.16f), new Vector3(len, 0.02f, 0.14f), mat);
        }

        private static void CreateDoubleYellowLineZ(GameObject parent, string name, float zStart, float zEnd, float x, Material mat)
        {
            float len = Mathf.Abs(zEnd - zStart);
            if (len < 1f) return;
            float cz = (zStart + zEnd) * 0.5f;
            CreateStrip(parent, name + "_A", new Vector3(x - 0.16f, PaintY, cz), new Vector3(0.14f, 0.02f, len), mat);
            CreateStrip(parent, name + "_B", new Vector3(x + 0.16f, PaintY, cz), new Vector3(0.14f, 0.02f, len), mat);
        }

        private static void CreateDashedLineX(GameObject parent, string name, float xStart, float xEnd, float z, Material mat, float dash, float gap)
        {
            int idx = 0;
            for (float x = xStart; x < xEnd - dash; x += dash + gap)
            {
                CreateStrip(parent, $"{name}_{idx++}", new Vector3(x + dash * 0.5f, PaintY, z), new Vector3(dash, 0.02f, 0.16f), mat);
            }
        }

        private static void CreateDashedLineZ(GameObject parent, string name, float zStart, float zEnd, float x, Material mat, float dash, float gap)
        {
            int idx = 0;
            for (float z = zStart; z < zEnd - dash; z += dash + gap)
            {
                CreateStrip(parent, $"{name}_{idx++}", new Vector3(x, PaintY, z + dash * 0.5f), new Vector3(0.16f, 0.02f, dash), mat);
            }
        }

        private static void CreateCrosswalkZ(GameObject parent, string name, float x, float centerZ, float width, Material mat)
        {
            int stripes = 6;
            float step = (width - 1.4f) / (stripes - 1);
            for (int i = 0; i < stripes; i++)
            {
                float z = centerZ - (width - 1.4f) * 0.5f + i * step;
                CreateStrip(parent, $"{name}_{i}", new Vector3(x, PaintY, z), new Vector3(2.8f, 0.02f, 0.72f), mat);
            }
        }

        private static void CreateCrosswalkX(GameObject parent, string name, float centerX, float z, float width, Material mat)
        {
            int stripes = 6;
            float step = (width - 1.4f) / (stripes - 1);
            for (int i = 0; i < stripes; i++)
            {
                float x = centerX - (width - 1.4f) * 0.5f + i * step;
                CreateStrip(parent, $"{name}_{i}", new Vector3(x, PaintY, z), new Vector3(0.72f, 0.02f, 2.8f), mat);
            }
        }

        private static void CreateCurbX(GameObject parent, string name, float xStart, float xEnd, float z, Material mat)
        {
            float len = Mathf.Abs(xEnd - xStart);
            if (len < 0.5f) return;
            float cx = (xStart + xEnd) * 0.5f;
            CreateRoadSlab(parent, name, new Vector3(cx, RoadTopY + CurbHeight * 0.5f, z), new Vector3(len, CurbHeight, CurbThickness), mat);
        }

        private static void CreateTrafficLightPole(GameObject parent, string name, Vector3 pos, float yaw, Material poleMat)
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

            var controller = go.AddComponent<TrafficLightIntersection>();
            controller.ConfigureForSetup(name.ToLowerInvariant(), red, yellow, green, null, null, null, null);
        }

        private static Renderer CreateLamp(Transform parent, string name, Vector3 localPos)
        {
            var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            lamp.name = name;
            lamp.transform.SetParent(parent, false);
            lamp.transform.localPosition = localPos;
            lamp.transform.localScale = Vector3.one * 0.26f;
            var col = lamp.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            var r = lamp.GetComponent<Renderer>();
            r.sharedMaterial = GetOrCreateMat("Mat_H21_LampBase", Color.black);
            return r;
        }

        private static void CreateVerticalSign(GameObject parent, string name, Vector3 pos, Material poleMat, Material boardMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "Pole";
            pole.transform.SetParent(go.transform, false);
            pole.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            pole.transform.localScale = new Vector3(0.10f, 1.4f, 0.10f);
            pole.GetComponent<Renderer>().sharedMaterial = poleMat;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "SignBoard";
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0f, 2.75f, 0f);
            board.transform.localScale = new Vector3(0.85f, 0.85f, 0.08f);
            board.GetComponent<Renderer>().sharedMaterial = boardMat;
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
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static Material GetOrCreateMat(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                existing.SetColor("_BaseColor", color);
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.18f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
#endif
