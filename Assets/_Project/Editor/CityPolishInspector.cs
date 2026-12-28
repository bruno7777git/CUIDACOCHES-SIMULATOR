#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Inspector y capturador estandarizado de 7 vistas + audit.txt para cualquier cuadra/barrio.
    /// Reutilizable por Barrio Urbano (cuadra_2, cuadra_3) y los barrios siguientes.
    /// </summary>
    public static class CityPolishInspector
    {
        public struct CameraShot
        {
            public string FileName;
            public float Hour;
            public Vector3 Pos;
            public Vector3 LookAt;
            public bool UseFocusCulling;

            public CameraShot(string fileName, float hour, Vector3 pos, Vector3 lookAt, bool useFocusCulling = false)
            {
                FileName = fileName;
                Hour = hour;
                Pos = pos;
                LookAt = lookAt;
                UseFocusCulling = useFocusCulling;
            }
        }

        public struct BlockCaptureSpec
        {
            public string BlockId;
            public string ScreenshotRoot; // ej: "Assets/Screenshots/pulido-urbano/cuadra_2"
            public float XMin;
            public float XMax;
            public float ZMin;
            public float ZMax;
            public float RoadXMin;
            public float RoadXMax;
            public bool IsEastWestRoad;
            public float RoadZMin;
            public float RoadZMax;
            public Vector3 BlockCenter;
            public CameraShot[] Shots;
        }

        public static BlockCaptureSpec GetCuadra2Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "cuadra_2",
                ScreenshotRoot = "Assets/Screenshots/pulido-urbano/cuadra_2",
                XMin = -82f,
                XMax = -51f,
                ZMin = 5f,
                ZMax = 46f,
                RoadXMin = -71.0f,
                RoadXMax = -62.0f,
                BlockCenter = new Vector3(-66.5f, 1.8f, 25.5f),
                Shots = new[]
                {
                    new CameraShot("01_cuadra2_north_morning.png",     10.5f, new Vector3(-64.2f, 1.75f,  9.5f), new Vector3(-66.2f, 2.3f, 35.0f)),
                    new CameraShot("02_cuadra2_sidewalk_focal.png",    10.5f, new Vector3(-68.5f, 1.75f, 13.5f), new Vector3(-59.0f, 2.4f, 23.0f)),
                    new CameraShot("03_cuadra2_south_view.png",        10.5f, new Vector3(-65.2f, 1.75f, 41.5f), new Vector3(-66.5f, 2.1f, 12.0f)),
                    new CameraShot("04_cuadra2_sunset.png",            18.0f, new Vector3(-64.2f, 1.75f,  9.5f), new Vector3(-66.2f, 2.3f, 35.0f), true),
                    new CameraShot("05_cuadra2_night.png",             21.5f, new Vector3(-64.2f, 1.75f,  9.5f), new Vector3(-66.2f, 2.3f, 35.0f), true),
                    new CameraShot("06_cuadra2_east_facades_noon.png", 12.5f, new Vector3(-67.8f, 2.0f,  21.5f), new Vector3(-58.3f, 3.0f, 26.5f)),
                    new CameraShot("07_cuadra2_west_facades_noon.png", 12.5f, new Vector3(-65.0f, 2.0f,  27.5f), new Vector3(-74.7f, 3.0f, 24.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetCuadra3Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "cuadra_3",
                ScreenshotRoot = "Assets/Screenshots/pulido-urbano/cuadra_3",
                XMin = -49.5f,
                XMax = -19.0f,
                ZMin = 53f,
                ZMax = 94f,
                RoadXMin = -38.5f,
                RoadXMax = -29.5f,
                BlockCenter = new Vector3(-34.0f, 1.8f, 73.5f),
                Shots = new[]
                {
                    new CameraShot("01_cuadra3_north_morning.png",     10.5f, new Vector3(-36.2f, 1.75f, 56.5f), new Vector3(-33.5f, 2.3f, 82.0f)),
                    new CameraShot("02_cuadra3_comisaria_side.png",    10.5f, new Vector3(-35.5f, 1.80f, 58.5f), new Vector3(-25.8f, 2.4f, 70.0f)),
                    new CameraShot("03_cuadra3_south_view.png",        10.5f, new Vector3(-35.5f, 1.75f, 89.5f), new Vector3(-33.5f, 2.1f, 60.0f)),
                    new CameraShot("04_cuadra3_sunset.png",            18.0f, new Vector3(-36.2f, 1.75f, 56.5f), new Vector3(-33.5f, 2.3f, 82.0f), true),
                    new CameraShot("05_cuadra3_night.png",             21.5f, new Vector3(-36.2f, 1.75f, 56.5f), new Vector3(-33.5f, 2.3f, 82.0f), true),
                    new CameraShot("06_cuadra3_east_facades_noon.png", 12.5f, new Vector3(-36.2f, 2.0f,  68.5f), new Vector3(-25.8f, 2.8f, 73.0f)),
                    new CameraShot("07_cuadra3_west_facades_noon.png", 12.5f, new Vector3(-31.8f, 2.0f,  74.0f), new Vector3(-42.2f, 3.0f, 72.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetZoneRicos01Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_ricos_01",
                ScreenshotRoot = "Assets/Screenshots/pulido-ricos/zone_ricos_01",
                XMin = 18.0f,
                XMax = 57.0f,
                ZMin = 5.0f,
                ZMax = 46.0f,
                RoadXMin = 29.5f,
                RoadXMax = 38.5f,
                BlockCenter = new Vector3(34.0f, 1.8f, 25.5f),
                Shots = new[]
                {
                    new CameraShot("01_ricos01_north_morning.png",     10.5f, new Vector3(31.8f, 1.75f,  9.5f), new Vector3(34.5f, 2.5f, 35.0f)),
                    new CameraShot("02_ricos01_sidewalk_focal.png",    10.5f, new Vector3(36.8f, 1.80f, 14.5f), new Vector3(25.5f, 2.5f, 29.0f)),
                    new CameraShot("03_ricos01_south_view.png",        10.5f, new Vector3(32.8f, 1.75f, 42.0f), new Vector3(35.0f, 2.3f, 12.0f)),
                    new CameraShot("04_ricos01_sunset.png",            18.0f, new Vector3(31.8f, 1.75f,  9.5f), new Vector3(34.5f, 2.5f, 35.0f), true),
                    new CameraShot("05_ricos01_night.png",             21.5f, new Vector3(31.8f, 1.75f,  9.5f), new Vector3(34.5f, 2.5f, 35.0f), true),
                    new CameraShot("06_ricos01_east_facades_noon.png", 12.5f, new Vector3(31.5f, 2.1f,  24.5f), new Vector3(45.0f, 3.2f, 25.5f)),
                    new CameraShot("07_ricos01_west_facades_noon.png", 12.5f, new Vector3(37.0f, 2.1f,  31.0f), new Vector3(24.0f, 2.8f, 28.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetZoneRicos02Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_ricos_02",
                ScreenshotRoot = "Assets/Screenshots/pulido-ricos/zone_ricos_02",
                XMin = 40.0f,
                XMax = 88.0f,
                ZMin = 53.0f,
                ZMax = 94.0f,
                RoadXMin = 62.0f,
                RoadXMax = 71.0f,
                BlockCenter = new Vector3(66.5f, 1.8f, 73.5f),
                Shots = new[]
                {
                    new CameraShot("01_ricos02_north_morning.png",     10.5f, new Vector3(68.5f, 1.75f, 57.5f), new Vector3(65.5f, 2.5f, 83.0f)),
                    new CameraShot("02_ricos02_vip_focal.png",         10.5f, new Vector3(68.2f, 2.00f, 82.0f), new Vector3(51.5f, 2.4f, 71.5f)),
                    new CameraShot("03_ricos02_south_view.png",        10.5f, new Vector3(64.8f, 1.75f, 90.0f), new Vector3(67.0f, 2.4f, 59.0f)),
                    new CameraShot("04_ricos02_sunset.png",            18.0f, new Vector3(68.5f, 1.75f, 57.5f), new Vector3(65.5f, 2.5f, 83.0f), true),
                    new CameraShot("05_ricos02_night.png",             21.5f, new Vector3(68.5f, 1.75f, 57.5f), new Vector3(65.5f, 2.5f, 83.0f), true),
                    new CameraShot("06_ricos02_east_facades_noon.png", 12.5f, new Vector3(63.8f, 2.2f,  72.5f), new Vector3(77.5f, 3.6f, 73.0f)),
                    new CameraShot("07_ricos02_west_facades_noon.png", 12.5f, new Vector3(69.5f, 2.2f,  74.5f), new Vector3(52.0f, 2.6f, 73.5f)),
                }
            };
        }

        public static BlockCaptureSpec GetZoneEstadio01Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_estadio_01",
                ScreenshotRoot = "Assets/Screenshots/pulido-estadio/zone_estadio_01",
                XMin = 20f,
                XMax = 62f,
                ZMin = -17f,
                ZMax = 2f,
                IsEastWestRoad = true,
                RoadZMin = -6.0f,
                RoadZMax = 6.0f,
                BlockCenter = new Vector3(45.0f, 1.8f, -6.5f),
                Shots = new[]
                {
                    new CameraShot("01_estadio01_east_morning.png",      10.5f, new Vector3(26.5f, 1.85f,  -3.5f), new Vector3(54.0f, 2.4f,  -8.5f)),
                    new CameraShot("02_estadio01_access_focal.png",      10.5f, new Vector3(31.5f, 2.00f,  -1.2f), new Vector3(27.5f, 2.2f, -16.5f)),
                    new CameraShot("03_estadio01_west_view.png",         10.5f, new Vector3(59.0f, 1.85f,  -3.5f), new Vector3(30.0f, 2.2f,  -8.5f)),
                    new CameraShot("04_estadio01_sunset.png",            18.0f, new Vector3(26.5f, 1.85f,  -3.5f), new Vector3(54.0f, 2.4f,  -8.5f), true),
                    new CameraShot("05_estadio01_night.png",             21.5f, new Vector3(26.5f, 1.85f,  -3.5f), new Vector3(54.0f, 2.4f,  -8.5f), true),
                    new CameraShot("06_estadio01_south_edge_noon.png",   12.5f, new Vector3(44.0f, 2.20f,   0.8f), new Vector3(45.0f, 2.5f, -14.5f)),
                    new CameraShot("07_estadio01_parking_lookin_noon.png", 12.5f, new Vector3(41.0f, 2.60f, -24.0f), new Vector3(44.0f, 2.2f,  -9.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetZoneEstadio02Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_estadio_02",
                ScreenshotRoot = "Assets/Screenshots/pulido-estadio/zone_estadio_02",
                XMin = -8f,
                XMax = 21.5f,
                ZMin = -66f,
                ZMax = -16f,
                RoadXMin = -6.0f,
                RoadXMax = 6.0f,
                BlockCenter = new Vector3(4.85f, 1.8f, -37.0f),
                Shots = new[]
                {
                    new CameraShot("01_estadio02_north_morning.png",     10.5f, new Vector3( 2.5f, 1.85f, -56.0f), new Vector3( 8.5f, 2.6f, -24.0f)),
                    new CameraShot("02_estadio02_galpon_focal.png",      10.5f, new Vector3( 1.0f, 1.90f, -44.5f), new Vector3(11.5f, 2.8f, -35.0f)),
                    new CameraShot("03_estadio02_south_view.png",        10.5f, new Vector3( 2.2f, 1.85f, -19.5f), new Vector3( 8.5f, 2.4f, -55.0f)),
                    new CameraShot("04_estadio02_sunset.png",            18.0f, new Vector3( 2.5f, 1.85f, -56.0f), new Vector3( 8.5f, 2.6f, -24.0f), true),
                    new CameraShot("05_estadio02_night.png",             21.5f, new Vector3( 2.5f, 1.85f, -56.0f), new Vector3( 8.5f, 2.6f, -24.0f), true),
                    new CameraShot("06_estadio02_east_facades_noon.png", 12.5f, new Vector3(-2.5f, 2.10f, -34.0f), new Vector3(12.5f, 3.0f, -35.5f)),
                    new CameraShot("07_estadio02_south_chori_noon.png",  12.5f, new Vector3(-1.0f, 2.00f, -56.0f), new Vector3(10.5f, 2.2f, -62.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetZonePeligroso01Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_peligroso_01",
                ScreenshotRoot = "Assets/Screenshots/pulido-peligroso/zone_peligroso_01",
                XMin = -49.5f,
                XMax = -19.0f,
                ZMin = -46.0f,
                ZMax = -5.0f,
                IsEastWestRoad = false,
                RoadXMin = -38.5f,
                RoadXMax = -29.5f,
                BlockCenter = new Vector3(-34.0f, 1.8f, -25.5f),
                Shots = new[]
                {
                    new CameraShot("01_peligroso01_north_morning.png",     10.5f, new Vector3(-36.2f, 1.75f, -42.0f), new Vector3(-33.5f, 2.3f, -15.0f)),
                    new CameraShot("02_peligroso01_boliche_focal.png",     10.5f, new Vector3(-36.0f, 1.85f, -31.5f), new Vector3(-26.5f, 2.6f, -22.0f)),
                    new CameraShot("03_peligroso01_south_view.png",        10.5f, new Vector3(-35.5f, 1.75f,  -9.5f), new Vector3(-33.5f, 2.1f, -39.0f)),
                    new CameraShot("04_peligroso01_sunset.png",            18.0f, new Vector3(-36.2f, 1.75f, -42.0f), new Vector3(-33.5f, 2.3f, -15.0f), true),
                    new CameraShot("05_peligroso01_night.png",             21.5f, new Vector3(-36.2f, 1.75f, -42.0f), new Vector3(-33.5f, 2.3f, -15.0f), true),
                    new CameraShot("06_peligroso01_east_facades_noon.png", 12.5f, new Vector3(-36.5f, 2.1f,  -29.5f), new Vector3(-26.0f, 3.0f, -28.0f)),
                    new CameraShot("07_peligroso01_west_facades_noon.png", 12.5f, new Vector3(-31.5f, 2.1f,  -27.5f), new Vector3(-42.0f, 3.0f, -26.0f)),
                }
            };
        }

        public static BlockCaptureSpec GetZonePeligroso02Spec()
        {
            return new BlockCaptureSpec
            {
                BlockId = "zone_peligroso_02",
                ScreenshotRoot = "Assets/Screenshots/pulido-peligroso/zone_peligroso_02",
                XMin = -96.0f,
                XMax = -56.0f,
                ZMin = -72.0f,
                ZMax = -32.0f,
                IsEastWestRoad = true,
                RoadZMin = -54.0f,
                RoadZMax = -45.0f,
                BlockCenter = new Vector3(-77.5f, 1.8f, -49.5f),
                Shots = new[]
                {
                    new CameraShot("01_peligroso02_east_morning.png",         10.5f, new Vector3(-92.0f, 1.85f, -47.2f), new Vector3(-66.0f, 2.5f, -53.5f)),
                    new CameraShot("02_peligroso02_garito_kiosco_focal.png",  10.5f, new Vector3(-73.0f, 1.90f, -47.0f), new Vector3(-73.5f, 2.4f, -59.5f)),
                    new CameraShot("03_peligroso02_west_view.png",            10.5f, new Vector3(-62.5f, 1.85f, -47.5f), new Vector3(-88.0f, 2.3f, -53.0f)),
                    new CameraShot("04_peligroso02_sunset.png",               18.0f, new Vector3(-92.0f, 1.85f, -47.2f), new Vector3(-66.0f, 2.5f, -53.5f), true),
                    new CameraShot("05_peligroso02_night.png",                21.5f, new Vector3(-92.0f, 1.85f, -47.2f), new Vector3(-66.0f, 2.5f, -53.5f), true),
                    new CameraShot("06_peligroso02_south_facades_noon.png",   12.5f, new Vector3(-73.0f, 2.1f,  -46.2f), new Vector3(-73.5f, 2.8f, -60.5f)),
                    new CameraShot("07_peligroso02_north_facades_noon.png",   12.5f, new Vector3(-78.0f, 2.1f,  -52.5f), new Vector3(-78.0f, 3.0f, -41.0f)),
                }
            };
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Before (cuadra_2 y cuadra_3)", priority = 100)]
        public static void CaptureBarrioUrbanoBefore()
        {
            RunAuditAndCapture(GetCuadra2Spec(), "00_before");
            RunAuditAndCapture(GetCuadra3Spec(), "00_before");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar After (cuadra_2 y cuadra_3)", priority = 101)]
        public static void CaptureBarrioUrbanoAfter()
        {
            RunAuditAndCapture(GetCuadra2Spec(), "01_after");
            RunAuditAndCapture(GetCuadra3Spec(), "01_after");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Comisaria 4 Perspectivas", priority = 102)]
        public static void CaptureComisaria4PerspectivesMenu()
        {
            CaptureComisaria4Perspectives("current");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Before (zone_ricos_01 y zone_ricos_02)", priority = 103)]
        public static void CaptureBarrioRicosBeforeMenu()
        {
            RunAuditAndCapture(GetZoneRicos01Spec(), "00_before");
            RunAuditAndCapture(GetZoneRicos02Spec(), "00_before");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar After (zone_ricos_01 y zone_ricos_02)", priority = 104)]
        public static void CaptureBarrioRicosAfterMenu()
        {
            RunAuditAndCapture(GetZoneRicos01Spec(), "01_after");
            RunAuditAndCapture(GetZoneRicos02Spec(), "01_after");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Landmarks Ricos (Darsena VIP y Perimetros)", priority = 105)]
        public static void CaptureRicosLandmarksPerspectivesMenu()
        {
            CaptureRicosLandmarksPerspectives("current");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Before (zone_estadio_01 y zone_estadio_02)", priority = 106)]
        public static void CaptureBarrioEstadioBeforeMenu()
        {
            RunAuditAndCapture(GetZoneEstadio01Spec(), "00_before");
            RunAuditAndCapture(GetZoneEstadio02Spec(), "00_before");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar After (zone_estadio_01 y zone_estadio_02)", priority = 107)]
        public static void CaptureBarrioEstadioAfterMenu()
        {
            RunAuditAndCapture(GetZoneEstadio01Spec(), "01_after");
            RunAuditAndCapture(GetZoneEstadio02Spec(), "01_after");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Complejo Estadio (4 Perspectivas)", priority = 108)]
        public static void CaptureEstadioComplex4PerspectivesMenu()
        {
            CaptureEstadioComplex4Perspectives("current");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Before (zone_peligroso_01 y zone_peligroso_02)", priority = 111)]
        public static void CaptureBarrioPeligrosoBeforeMenu()
        {
            RunAuditAndCapture(GetZonePeligroso01Spec(), "00_before");
            RunAuditAndCapture(GetZonePeligroso02Spec(), "00_before");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar After (zone_peligroso_01 y zone_peligroso_02)", priority = 112)]
        public static void CaptureBarrioPeligrosoAfterMenu()
        {
            RunAuditAndCapture(GetZonePeligroso01Spec(), "01_after");
            RunAuditAndCapture(GetZonePeligroso02Spec(), "01_after");
        }

        [MenuItem("Cuidacoches/Debug y Capturas/Capturar Landmarks Peligroso (4 Perspectivas)", priority = 113)]
        public static void CapturePeligrosoLandmarksPerspectivesMenu()
        {
            CapturePeligrosoLandmarksPerspectives("current");
        }

        public static void BatchCaptureBarrioPeligrosoBefore()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            Directory.CreateDirectory("Assets/Screenshots/pulido-peligroso");

            string dumpPath = "Assets/Screenshots/pulido-peligroso/peligroso_scene_dump.txt";
            WritePeligrosoSceneDump(dumpPath);

            string r1 = RunAuditAndCapture(GetZonePeligroso01Spec(), "00_before");
            string r2 = RunAuditAndCapture(GetZonePeligroso02Spec(), "00_before");
            CapturePeligrosoLandmarksPerspectives("00_before");

            var baselineSb = new StringBuilder();
            baselineSb.AppendLine("=== STATIC BATCHING BASELINE (NO-REGRESION - 9 BLOQUES JUGABLES) ===");
            baselineSb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_1", -49.5f, -19.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_2", -82.0f, -51.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_3", -49.5f, -19.0f, 53.0f, 94.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_01", 18.0f, 57.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_02", 40.0f, 88.0f, 53.0f, 94.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_estadio_01", 20.0f, 62.0f, -17.0f, 2.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_estadio_02", -8.0f, 21.5f, -66.0f, -16.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_peligroso_01", -49.5f, -19.0f, -46.0f, -5.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_peligroso_02", -96.0f, -56.0f, -72.0f, -32.0f));

            string baselinePath = "Assets/Screenshots/pulido-peligroso/static_batching_baseline.txt";
            File.WriteAllText(baselinePath, baselineSb.ToString());
            Debug.Log($"[BatchCaptureBarrioPeligrosoBefore] {r1} || {r2}\n{baselineSb}");
        }

        public static void CapturePeligrosoLandmarksPerspectives(string stageFolder)
        {
            string outDir = Path.Combine("Assets/Screenshots/pulido-peligroso/landmarks", stageFolder);
            Directory.CreateDirectory(outDir);

            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var allL = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in allL) { if (l.type == LightType.Directional) { sun = l; break; } }
            }
            ApplyPreviewTime(tod, sun, 10.5f, null);

            Vector3 bolicheCenter = new Vector3(-24.0f, 2.8f, -18.0f);
            Vector3 pneCenter = new Vector3(-17.75f, 1.0f, -25.5f);
            Vector3 garitoCenter = new Vector3(-78.5f, 2.4f, -62.0f);
            Vector3 kioscoCenter = new Vector3(-67.5f, 2.0f, -58.5f);
            Vector3 pswCenter = new Vector3(-77.75f, 1.0f, -73.5f);
            Vector3 busStopPos = new Vector3(-48.0f, 1.5f, -7.6f);

            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (var t in allTransforms)
            {
                if (t.name == "Bld_P_NE_BolicheB")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) bolicheCenter = b.center;
                }
                else if (t.name == "Bld_GaritoClandestino")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) garitoCenter = b.center;
                }
                else if (t.name == "Bld_KioscoReducidor")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) kioscoCenter = b.center;
                }
                else if (t.name == "BusStop_Peligroso")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) busStopPos = b.center;
                }
            }

            Vector3 garitoKioscoMid = Vector3.Lerp(garitoCenter, kioscoCenter, 0.45f);
            garitoKioscoMid.y = 2.4f;

            var camGo = new GameObject("Peligroso_Landmarks_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 350f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            Vector3 p01Pos = new Vector3(-37.5f, 4.2f, -6.5f);
            Vector3 p01Look = new Vector3(bolicheCenter.x + 1.5f, 2.8f, bolicheCenter.z - 2.0f);
            WarmupRender(cam, p01Pos, p01Look);

            // 1. Perspectiva NO hacia Bld_P_NE_BolicheB y P_NE
            RenderToPng(cam, p01Pos, p01Look, Path.Combine(outDir, "01_boliche_nw.png"));
            // 2. Perspectiva SO hacia Bld_P_NE_BolicheB, Bld_P_NE_CasaW0 y hueco entre ambos
            RenderToPng(cam, new Vector3(-37.5f, 3.8f, -35.5f), new Vector3(bolicheCenter.x, 2.8f, bolicheCenter.z - 4.0f), Path.Combine(outDir, "02_boliche_sw.png"));
            // 3. Aérea oblicua de P_NE completa
            RenderToPng(cam, new Vector3(-44.0f, 34.0f, -4.0f), pneCenter, Path.Combine(outDir, "03_boliche_pne_overhead.png"));
            // 4. Frente Norte de Bld_GaritoClandestino y Bld_KioscoReducidor
            RenderToPng(cam, new Vector3(garitoKioscoMid.x + 0.5f, 3.2f, -43.5f), garitoKioscoMid, Path.Combine(outDir, "04_garito_front_north.png"));
            // 5. Frente Sur trasero de Bld_GaritoClandestino y Garito_Puente_Callejon (desde el corredor entre Garito y Bld_P_SW_CasaS*)
            RenderToPng(cam, new Vector3(garitoCenter.x + 2.5f, 2.8f, -79.8f), new Vector3(garitoCenter.x, 2.0f, garitoCenter.z - 4.8f), Path.Combine(outDir, "05_garito_rear_south.png"));
            // 6. Aérea oblicua de P_SW (Garito + KioscoReducidor + P_NW)
            RenderToPng(cam, new Vector3(-52.0f, 38.0f, -26.0f), new Vector3(pswCenter.x, 1.0f, -62.0f), Path.Combine(outDir, "06_garito_kiosco_overhead.png"));
            // 7. Frente a BusStop_Peligroso y Sign_Peligroso en (-48.0, 0.16, -7.6)
            RenderToPng(cam, new Vector3(-48.0f, 2.6f, 2.5f), new Vector3(busStopPos.x, 2.4f, busStopPos.z), Path.Combine(outDir, "07_busstop_sign_peligroso.png"));
            // 8. Noche 21.5f con culling en Garito/Kiosco
            ApplyPreviewTime(tod, sun, 21.5f, new Vector3(-74.0f, 2.0f, -52.0f));
            RenderToPng(cam, new Vector3(-69.5f, 3.0f, -45.5f), garitoKioscoMid, Path.Combine(outDir, "08_peligroso_night_garito.png"));
            // 9. Ranchada con barril de fuego y 3 indigentes (día 10:30)
            ApplyPreviewTime(tod, sun, 10.5f, null);
            RenderToPng(cam, new Vector3(-73.6f, 4.2f, -69.4f), new Vector3(-76.4f, 0.9f, -77.2f), Path.Combine(outDir, "09_garito_backyard_firecamp.png"));
            // 10. Ranchada con barril de fuego y 3 indigentes (noche 21:30 con culling en la ranchada)
            ApplyPreviewTime(tod, sun, 21.5f, new Vector3(-76.5f, 1.5f, -76.5f));
            RenderToPng(cam, new Vector3(-73.6f, 4.2f, -69.4f), new Vector3(-76.4f, 0.9f, -77.2f), Path.Combine(outDir, "10_garito_backyard_firecamp_night.png"));

            ApplyPreviewTime(tod, sun, 10.5f, null);
            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[CityPolishInspector] Peligroso landmarks (boliche={bolicheCenter:F1}, garito={garitoCenter:F1}, kiosco={kioscoCenter:F1}, busStop={busStopPos:F1}) saved to {outDir}");
        }

        private static void WritePeligrosoSceneDump(string dumpPath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== BARRIO PELIGROSO SCENE DUMP ===");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var blocks = new List<Transform>();
            var matched = new List<Transform>();
            var specialTrees = new List<Transform>();
            var textMeshes = new List<TextMesh>();
            var floating = new List<Transform>();

            string[] blockExactNames = { "P_NW", "P_NC", "P_NE", "P_SW", "P_SC", "P_SE" };

            foreach (var t in allTransforms)
            {
                string n = t.name;
                Vector3 p = t.position;

                bool isBlockNode = Array.IndexOf(blockExactNames, n) >= 0 ||
                                   n.StartsWith("Sidewalk_Block_P_") ||
                                   n.StartsWith("Road_Pel_");
                if (isBlockNode)
                {
                    blocks.Add(t);
                }

                if (p.x > -4f || p.z > -4f) continue;

                bool matchesTarget =
                    n.StartsWith("Bld_P_") ||
                    n.StartsWith("Bld_GaritoClandestino") ||
                    n == "Garito_Interior" ||
                    n.StartsWith("Bld_KioscoReducidor") ||
                    n.StartsWith("Sign_") ||
                    n.StartsWith("Lamp_") ||
                    n.StartsWith("Tree_") ||
                    n == "BusStop_Peligroso" ||
                    n.StartsWith("Lider_") ||
                    n.StartsWith("Homeless_") ||
                    n.StartsWith("Hydrant_") ||
                    n.StartsWith("Trash_") ||
                    n.StartsWith("zone_peligroso");

                if (matchesTarget)
                {
                    matched.Add(t);
                }

                if (n == "Garito_Interior" || n.StartsWith("Bld_KioscoReducidor"))
                {
                    specialTrees.Add(t);
                }

                var tm = t.GetComponent<TextMesh>();
                if (tm != null)
                {
                    textMeshes.Add(tm);
                }

                var r = t.GetComponent<Renderer>();
                if (r != null && r.bounds.min.y > 3.2f && !HasExcludedPeligrosoFloatingAncestor(t))
                {
                    floating.Add(t);
                }
            }

            blocks.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));
            matched.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));
            specialTrees.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));
            floating.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));

            sb.AppendLine("--- BLOQUES, VEREDAS Y CALLES (P_*, Sidewalk_Block_P_*, Road_Pel_*) ---");
            foreach (var t in blocks)
            {
                AppendTransformDump(sb, t);
            }

            sb.AppendLine();
            sb.AppendLine("--- OBJETOS OBJETIVO (x <= -4 && z <= -4) ---");
            foreach (var t in matched)
            {
                AppendTransformDump(sb, t);
            }

            sb.AppendLine();
            sb.AppendLine("--- DETALLE COMPLETO HIJOS: Garito_Interior & Bld_KioscoReducidor ---");
            foreach (var root in specialTrees)
            {
                sb.AppendLine($"[ROOT] {GetHierarchyPath(root)} (activeSelf={root.gameObject.activeSelf}, activeInHierarchy={root.gameObject.activeInHierarchy}, pos={root.position:F3}, rot={root.eulerAngles:F1}, childCount={root.childCount})");
                DumpHierarchyDetailed(sb, root, root, 1);
            }

            sb.AppendLine();
            sb.AppendLine("--- TEXTMESHES (x <= -4 && z <= -4) ---");
            foreach (var tm in textMeshes)
            {
                var mr = tm.GetComponent<MeshRenderer>();
                string matInfo = mr != null && mr.sharedMaterial != null
                    ? $"{mr.sharedMaterial.name} ({(mr.sharedMaterial.shader != null ? mr.sharedMaterial.shader.name : "null")})"
                    : "null";
                sb.AppendLine($"  [{GetHierarchyPath(tm.transform)}] active={tm.gameObject.activeInHierarchy} pos={tm.transform.position:F2} rot={tm.transform.eulerAngles:F1} text='{tm.text.Replace("\n", " | ")}' mat={matInfo}");
            }

            sb.AppendLine();
            sb.AppendLine("--- OBJETOS POTENCIALMENTE FLOTANTES (bounds.min.y > 3.2, fuera de Bld_P_/Bld_Garito/Bld_Kiosco/Lamp_/Tree_) ---");
            foreach (var t in floating)
            {
                var r = t.GetComponent<Renderer>();
                Bounds b = r.bounds;
                sb.AppendLine($"  [{GetHierarchyPath(t)}] active={t.gameObject.activeInHierarchy} static={t.gameObject.isStatic} pos={t.position:F2} rot={t.eulerAngles:F1} boundsMin={b.min:F2} boundsMax={b.max:F2} size={b.size:F2}");
            }

            File.WriteAllText(dumpPath, sb.ToString());
            Debug.Log($"[CityPolishInspector] Peligroso scene dump written to {dumpPath} (blocks={blocks.Count}, matched={matched.Count}, special={specialTrees.Count}, textMeshes={textMeshes.Count}, floating={floating.Count})");
        }

        private static bool HasExcludedPeligrosoFloatingAncestor(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                string n = cur.name;
                if (n.StartsWith("Bld_P_") || n.StartsWith("Bld_Garito") || n.StartsWith("Bld_Kiosco") || n.StartsWith("Lamp_") || n.StartsWith("Tree_"))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static void DumpHierarchyDetailed(StringBuilder sb, Transform root, Transform cur, int depth)
        {
            string indent = new string(' ', depth * 2);
            foreach (Transform ch in cur)
            {
                Vector3 localPos = ch.localPosition;
                Vector3 offsetFromRoot = ch.position - root.position;
                var r = ch.GetComponent<Renderer>();
                string rendInfo = r != null
                    ? $"rend={r.GetType().Name}(en={r.enabled}, min={r.bounds.min:F2}, max={r.bounds.max:F2}, size={r.bounds.size:F2}, mat={(r.sharedMaterial != null ? r.sharedMaterial.name : "null")})"
                    : "rend=none";

                var cols = ch.GetComponents<Collider>();
                var colList = new List<string>();
                foreach (var c in cols)
                {
                    if (c == null) continue;
                    string extra = "";
                    if (c is BoxCollider bc) extra = $"center={bc.center:F2},size={bc.size:F2}";
                    else if (c is SphereCollider sc) extra = $"center={sc.center:F2},r={sc.radius:F2}";
                    colList.Add($"{c.GetType().Name}(en={c.enabled},trig={c.isTrigger}{(extra.Length > 0 ? "," + extra : "")})");
                }

                var shop = ch.GetComponent<ShopInteractable>();
                string shopInfo = shop != null
                    ? $" | SHOP(id={shop.ShopId}, nightOnly={shop.NightOnly}, inv={(shop.Inventory != null ? shop.Inventory.name : "null")})"
                    : "";

                sb.AppendLine($"{indent}- {ch.name} | activeSelf={ch.gameObject.activeSelf} activeInHier={ch.gameObject.activeInHierarchy} static={ch.gameObject.isStatic}");
                sb.AppendLine($"{indent}  pos={ch.position:F3} localPos={localPos:F3} offsetFromRoot={offsetFromRoot:F3} rot={ch.eulerAngles:F1} scale={ch.localScale:F2}");
                sb.AppendLine($"{indent}  {rendInfo} | cols({colList.Count})=[{string.Join(", ", colList)}]{shopInfo}");

                if (ch.childCount > 0)
                {
                    DumpHierarchyDetailed(sb, root, ch, depth + 1);
                }
            }
        }

        public static void BatchCaptureBarrioEstadioBefore()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            Directory.CreateDirectory("Assets/Screenshots/pulido-estadio");

            string r1 = RunAuditAndCapture(GetZoneEstadio01Spec(), "00_before");
            string r2 = RunAuditAndCapture(GetZoneEstadio02Spec(), "00_before");
            CaptureEstadioComplex4Perspectives("00_before");

            var baselineSb = new StringBuilder();
            baselineSb.AppendLine("=== STATIC BATCHING BASELINE (NO-REGRESION) ===");
            baselineSb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_1", -49.5f, -19.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_2", -82.0f, -51.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_3", -49.5f, -19.0f, 53.0f, 94.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_01", 18.0f, 57.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_02", 40.0f, 88.0f, 53.0f, 94.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_estadio_01", 20.0f, 62.0f, -17.0f, 2.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_estadio_02", -8.0f, 21.5f, -66.0f, -16.0f));

            string baselinePath = "Assets/Screenshots/pulido-estadio/static_batching_baseline.txt";
            File.WriteAllText(baselinePath, baselineSb.ToString());
            Debug.Log($"[BatchCaptureBarrioEstadioBefore] {r1} || {r2}\n{baselineSb}");
        }

        public static void CaptureEstadioComplex4Perspectives(string stageFolder)
        {
            string outDir = Path.Combine("Assets/Screenshots/pulido-estadio/complejo", stageFolder);
            Directory.CreateDirectory(outDir);

            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var allL = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in allL) { if (l.type == LightType.Directional) { sun = l; break; } }
            }
            ApplyPreviewTime(tod, sun, 10.5f, null);

            var camGo = new GameObject("Estadio_Complex_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 350f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            WarmupRender(cam, new Vector3(34.0f, 5.5f, -18.0f), new Vector3(68.0f, 7.5f, -49.5f));
            RenderToPng(cam, new Vector3(34.0f, 5.5f, -18.0f), new Vector3(68.0f, 7.5f, -49.5f), Path.Combine(outDir, "01_estadio_nw.png"));
            RenderToPng(cam, new Vector3(34.0f, 5.5f, -81.0f), new Vector3(68.0f, 7.5f, -49.5f), Path.Combine(outDir, "02_estadio_sw.png"));
            RenderToPng(cam, new Vector3(98.0f, 6.5f,  -7.5f), new Vector3(76.0f, 5.0f, -24.0f), Path.Combine(outDir, "03_estadio_ne.png"));
            RenderToPng(cam, new Vector3(98.0f, 6.5f, -92.0f), new Vector3(76.0f, 5.0f, -78.0f), Path.Combine(outDir, "04_estadio_se.png"));
            RenderToPng(cam, new Vector3(22.0f, 48.0f, -2.0f), new Vector3(58.0f, 1.0f, -52.0f), Path.Combine(outDir, "05_estadio_overhead.png"));

            ApplyPreviewTime(tod, sun, 21.5f, new Vector3(46.0f, 2.0f, -49.5f));
            RenderToPng(cam, new Vector3(36.0f, 4.5f, -36.0f), new Vector3(64.0f, 6.5f, -50.5f), Path.Combine(outDir, "06_estadio_night_lot.png"));

            ApplyPreviewTime(tod, sun, 10.5f, null);
            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[CityPolishInspector] Estadio complex perspectives saved to {outDir}");
        }

        public static void BatchCaptureBarrioRicosBefore()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            Directory.CreateDirectory("Assets/Screenshots/pulido-ricos");

            string dumpPath = "Assets/Screenshots/pulido-ricos/ricos_scene_dump.txt";
            WriteRicosSceneDump(dumpPath);

            string r1 = RunAuditAndCapture(GetZoneRicos01Spec(), "00_before");
            string r2 = RunAuditAndCapture(GetZoneRicos02Spec(), "00_before");
            CaptureRicosLandmarksPerspectives("00_before");

            var baselineSb = new StringBuilder();
            baselineSb.AppendLine();
            baselineSb.AppendLine("=== STATIC BATCHING BASELINE (NO-REGRESION) ===");
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_1", -49.5f, -19.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_2", -82.0f, -51.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("cuadra_3", -49.5f, -19.0f, 53.0f, 94.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_01", 18.0f, 57.0f, 5.0f, 46.0f));
            baselineSb.AppendLine(FormatStaticBatchingBaseline("zone_ricos_02", 40.0f, 88.0f, 53.0f, 94.0f));

            File.AppendAllText(dumpPath, baselineSb.ToString());
            Debug.Log($"[BatchCaptureBarrioRicosBefore] {r1} || {r2}\n{baselineSb}");
        }

        public static void CaptureRicosLandmarksPerspectives(string stageFolder)
        {
            string outDir = Path.Combine("Assets/Screenshots/pulido-ricos/landmarks", stageFolder);
            Directory.CreateDirectory(outDir);

            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var allL = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in allL) { if (l.type == LightType.Directional) { sun = l; break; } }
            }
            ApplyPreviewTime(tod, sun, 10.5f, null);

            // Detectar centros reales en escena con fallbacks robustos
            Vector3 vipCenter = new Vector3(50.5f, 1.8f, 71.5f);
            Vector3 rncCenter = new Vector3(50.5f, 1.0f, 71.5f);
            Vector3 rscCenter = new Vector3(17.5f, 1.0f, 25.5f);
            Vector3 rneCenter = new Vector3(82.5f, 1.0f, 73.5f);

            var vipBoundsList = new List<Bounds>();
            var rscBoundsList = new List<Bounds>();
            var rneBoundsList = new List<Bounds>();
            var rncBoundsList = new List<Bounds>();

            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            foreach (var t in allTransforms)
            {
                if (t.name == "Bld_R_NC_Garita" || t.name == "Bld_R_NC_CafeCheto" || t.name.StartsWith("VIP_"))
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) vipBoundsList.Add(b);
                }
                if (t.name == "R_NC" || t.name == "Sidewalk_Block_R_NC")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) rncBoundsList.Add(b);
                }
                if (t.name == "R_SC" || t.name == "Sidewalk_Block_R_SC")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) rscBoundsList.Add(b);
                }
                if (t.name == "R_NE" || t.name == "Sidewalk_Block_R_NE")
                {
                    Bounds b = CalculateCombinedBounds(t.gameObject);
                    if (b.size.sqrMagnitude > 0.01f) rneBoundsList.Add(b);
                }
            }

            if (vipBoundsList.Count > 0)
            {
                Bounds vb = vipBoundsList[0];
                for (int i = 1; i < vipBoundsList.Count; i++) vb.Encapsulate(vipBoundsList[i]);
                vipCenter = new Vector3(vb.center.x, 1.8f, vb.center.z);
            }
            if (rncBoundsList.Count > 0)
            {
                Bounds rb = rncBoundsList[0];
                for (int i = 1; i < rncBoundsList.Count; i++) rb.Encapsulate(rncBoundsList[i]);
                rncCenter = new Vector3(rb.center.x, 1.0f, rb.center.z);
            }
            if (rscBoundsList.Count > 0)
            {
                Bounds rb = rscBoundsList[0];
                for (int i = 1; i < rscBoundsList.Count; i++) rb.Encapsulate(rscBoundsList[i]);
                rscCenter = new Vector3(rb.center.x, 1.0f, rb.center.z);
            }
            if (rneBoundsList.Count > 0)
            {
                Bounds rb = rneBoundsList[0];
                for (int i = 1; i < rneBoundsList.Count; i++) rb.Encapsulate(rneBoundsList[i]);
                rneCenter = new Vector3(rb.center.x, 1.0f, rb.center.z);
            }

            var camGo = new GameObject("Ricos_Landmarks_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 350f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            Vector3 pSe = vipCenter + new Vector3(17.5f, 3.2f, -15.5f);
            Vector3 pNe = vipCenter + new Vector3(18.5f, 3.2f,  15.5f);
            Vector3 pNw = vipCenter + new Vector3(-16.5f, 3.8f, 15.5f);
            Vector3 pSw = vipCenter + new Vector3(-16.5f, 3.8f, -15.5f);

            WarmupRender(cam, pSe, vipCenter);
            // 1. Vista SE hacia Darsena VIP y Bld_R_NC_Garita / CafeCheto
            RenderToPng(cam, pSe, vipCenter, Path.Combine(outDir, "01_vip_se.png"));
            // 2. Vista NE hacia Darsena VIP y entrada Este
            RenderToPng(cam, pNe, vipCenter, Path.Combine(outDir, "02_vip_ne.png"));
            // 3. Vista NW hacia Darsena VIP
            RenderToPng(cam, pNw, vipCenter, Path.Combine(outDir, "03_vip_nw.png"));
            // 4. Vista SW hacia Darsena VIP
            RenderToPng(cam, pSw, vipCenter, Path.Combine(outDir, "04_vip_sw.png"));
            // 5. Vista aerea oblicua de R_NC y la Darsena VIP
            RenderToPng(cam, rncCenter + new Vector3(18.0f, 28.0f, -24.0f), rncCenter, Path.Combine(outDir, "05_vip_overhead.png"));
            // 6. Vista aerea/oblicua del perimetro completo de R_SC (mansiones)
            RenderToPng(cam, rscCenter + new Vector3(-22.0f, 28.0f, 26.0f), rscCenter, Path.Combine(outDir, "06_rsc_perimeter_nw.png"));
            // 7. Vista aerea/oblicua del perimetro completo de R_NE (mansiones)
            RenderToPng(cam, rneCenter + new Vector3(-24.0f, 28.0f, -26.0f), rneCenter, Path.Combine(outDir, "07_rne_perimeter_sw.png"));

            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[CityPolishInspector] Ricos landmarks (vipCenter={vipCenter:F1}, rnc={rncCenter:F1}, rsc={rscCenter:F1}, rne={rneCenter:F1}) saved to {outDir}");
        }

        private static string FormatStaticBatchingBaseline(string blockId, float xMin, float xMax, float zMin, float zMax)
        {
            var allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int total = 0;
            int isStatic = 0;
            foreach (var r in allRenderers)
            {
                var p = r.bounds.center;
                if (p.x < xMin || p.x > xMax || p.z < zMin || p.z > zMax) continue;
                total++;
                if (r.gameObject.isStatic) isStatic++;
            }
            float pct = total > 0 ? (isStatic * 100f / total) : 100f;
            return $"  {blockId}: Static={isStatic}/{total} ({pct:F1}%) [bounds x={xMin}..{xMax}, z={zMin}..{zMax}]";
        }

        private static void WriteRicosSceneDump(string dumpPath)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== BARRIO DE LOS RICOS SCENE DUMP ===");
            sb.AppendLine($"Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine();

            var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include);
            var matched = new List<Transform>();
            var blocks = new List<Transform>();
            var floating = new List<Transform>();
            var textMeshes = new List<TextMesh>();

            string[] blockExactNames = { "R_SC", "R_NE", "R_NC", "R_SW", "R_NW", "R_SE" };

            foreach (var t in allTransforms)
            {
                string n = t.name;
                Vector3 p = t.position;

                bool isBlockNode = Array.IndexOf(blockExactNames, n) >= 0 ||
                                   n.StartsWith("Sidewalk_Block_R_") ||
                                   n.StartsWith("Road_Ricos_") ||
                                   n.StartsWith("VIP_");
                if (isBlockNode)
                {
                    blocks.Add(t);
                }

                if (p.x < 4f || p.z < 4f) continue;

                bool matchesTarget =
                    n.StartsWith("Bld_R_") ||
                    n.StartsWith("Ricos_Tree_") ||
                    n.StartsWith("Tree_AvN_") ||
                    n.StartsWith("Lamp_") ||
                    n.StartsWith("Sign_") ||
                    n.StartsWith("Broker_zone_ricos_") ||
                    n.StartsWith("Homeless_Ricos_") ||
                    n == "BusStop_Ricos" ||
                    n.StartsWith("VIP_") ||
                    n.StartsWith("zone_ricos");

                if (matchesTarget)
                {
                    matched.Add(t);
                }

                var tm = t.GetComponent<TextMesh>();
                if (tm != null)
                {
                    textMeshes.Add(tm);
                }

                var r = t.GetComponent<Renderer>();
                if (r != null && r.bounds.min.y > 3.2f && !HasExcludedFloatingAncestor(t))
                {
                    floating.Add(t);
                }
            }

            blocks.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));
            matched.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));
            floating.Sort((a, b) => string.CompareOrdinal(GetHierarchyPath(a), GetHierarchyPath(b)));

            sb.AppendLine("--- BLOQUES, VEREDAS, CALLES Y VIP ---");
            foreach (var t in blocks)
            {
                AppendTransformDump(sb, t);
            }

            sb.AppendLine();
            sb.AppendLine("--- OBJETOS OBJETIVO (x >= 4 && z >= 4) ---");
            foreach (var t in matched)
            {
                AppendTransformDump(sb, t);
            }

            sb.AppendLine();
            sb.AppendLine("--- TEXTMESHES (x >= 4 && z >= 4) ---");
            foreach (var tm in textMeshes)
            {
                var mr = tm.GetComponent<MeshRenderer>();
                string matInfo = mr != null && mr.sharedMaterial != null ? $"{mr.sharedMaterial.name} ({(mr.sharedMaterial.shader != null ? mr.sharedMaterial.shader.name : "null")})" : "null";
                sb.AppendLine($"  [{GetHierarchyPath(tm.transform)}] active={tm.gameObject.activeInHierarchy} pos={tm.transform.position:F2} rot={tm.transform.eulerAngles:F1} text='{tm.text.Replace("\n", " | ")}' mat={matInfo}");
            }

            sb.AppendLine();
            sb.AppendLine("--- OBJETOS POTENCIALMENTE FLOTANTES (bounds.min.y > 3.2, fuera de Bld_R_/Bld3D_/Lamp_/Tree_/Ricos_Tree_) ---");
            foreach (var t in floating)
            {
                var r = t.GetComponent<Renderer>();
                Bounds b = r.bounds;
                sb.AppendLine($"  [{GetHierarchyPath(t)}] active={t.gameObject.activeInHierarchy} static={t.gameObject.isStatic} pos={t.position:F2} rot={t.eulerAngles:F1} boundsMin={b.min:F2} boundsMax={b.max:F2} size={b.size:F2}");
            }

            File.WriteAllText(dumpPath, sb.ToString());
            Debug.Log($"[CityPolishInspector] Ricos scene dump written to {dumpPath} (blocks={blocks.Count}, matched={matched.Count}, textMeshes={textMeshes.Count}, floating={floating.Count})");
        }

        private static bool HasExcludedFloatingAncestor(Transform t)
        {
            Transform cur = t;
            while (cur != null)
            {
                string n = cur.name;
                if (n.StartsWith("Bld_R_") || n.StartsWith("Bld3D_") || n.StartsWith("Lamp_") || n.StartsWith("Tree_") || n.StartsWith("Ricos_Tree_"))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static void AppendTransformDump(StringBuilder sb, Transform t)
        {
            Bounds b = CalculateCombinedBounds(t.gameObject);
            var cols = t.GetComponentsInChildren<Collider>(true);
            var colTypes = new List<string>();
            foreach (var c in cols)
            {
                if (c != null) colTypes.Add(c.GetType().Name + (c.isTrigger ? "(trigger)" : ""));
            }
            var rends = t.GetComponentsInChildren<Renderer>(true);
            var matNames = new HashSet<string>();
            foreach (var r in rends)
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null) matNames.Add(m.name);
                }
            }
            var sortedMats = new List<string>(matNames);
            sortedMats.Sort(StringComparer.Ordinal);

            string parentPath = t.parent != null ? GetHierarchyPath(t.parent) : "<root>";
            sb.AppendLine($"OBJECT: {t.name} | active={t.gameObject.activeInHierarchy} | isStatic={t.gameObject.isStatic} | parent={parentPath}");
            sb.AppendLine($"  pos={t.position:F2} | rot={t.eulerAngles:F1} | scale={t.localScale:F2}");
            if (rends.Length > 0)
            {
                sb.AppendLine($"  boundsMin={b.min:F2} | boundsMax={b.max:F2} | size={b.size:F2} | renderers={rends.Length}");
            }
            sb.AppendLine($"  colliders({colTypes.Count})=[{string.Join(", ", colTypes)}]");
            sb.AppendLine($"  materials({sortedMats.Count})=[{string.Join(", ", sortedMats)}]");
        }

        private static string GetHierarchyPath(Transform t)
        {
            var stack = new Stack<string>();
            Transform cur = t;
            while (cur != null)
            {
                stack.Push(cur.name);
                cur = cur.parent;
            }
            return string.Join("/", stack);
        }

        public static void BatchAuditAndFixComisaria()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Single);
            if (!Directory.Exists("Assets/Screenshots/audit-comisaria/00_before"))
                CaptureComisaria4Perspectives("00_before");
            string summary = BarrioUrbanoPolishApplier.ApplyToOpenScene();
            CityPolishToolkit.ApplyMorningAtmosphereAndSave();
            CaptureComisaria4Perspectives("01_after");
            string c3After = RunAuditAndCapture(GetCuadra3Spec(), "01_after");
            Debug.Log($"[BatchAuditAndFixComisaria] {summary} || {c3After}");
        }

        public static void CaptureComisaria4Perspectives(string stageFolder)
        {
            string outDir = Path.Combine("Assets/Screenshots/audit-comisaria", stageFolder);
            Directory.CreateDirectory(outDir);

            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var allL = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in allL) { if (l.type == LightType.Directional) { sun = l; break; } }
            }
            ApplyPreviewTime(tod, sun, 10.5f, null);

            var camGo = new GameObject("Comisaria_4Views_Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            WarmupRender(cam, new Vector3(-31.5f, 3.0f, 51.0f), new Vector3(-16.5f, 2.2f, 67.5f));
            // 1. Perspectiva Sur-Oeste (esquina cuadra_3 + lateral sur)
            RenderToPng(cam, new Vector3(-31.5f, 3.0f, 51.0f), new Vector3(-16.5f, 2.2f, 67.5f), Path.Combine(outDir, "01_southwest.png"));
            // 2. Perspectiva Sur-Este (frente Av_NS_North + lateral sur)
            RenderToPng(cam, new Vector3(-1.5f, 3.0f, 51.5f), new Vector3(-16.5f, 2.2f, 67.0f), Path.Combine(outDir, "02_southeast.png"));
            // 3. Perspectiva Nor-Este (frente Av_NS_North + encuentro norte con Bld3D_U_NE_N0)
            RenderToPng(cam, new Vector3(-1.5f, 3.4f, 83.5f), new Vector3(-17.0f, 2.2f, 67.5f), Path.Combine(outDir, "03_northeast.png"));
            // 4. Perspectiva Nor-Oeste (cuadra_3 + encuentro norte con Bld3D_U_NE_W0)
            RenderToPng(cam, new Vector3(-32.5f, 3.4f, 82.0f), new Vector3(-17.5f, 2.2f, 67.5f), Path.Combine(outDir, "04_northwest.png"));
            // 5. Vista aérea oblicua de la manzana completa U_NE
            RenderToPng(cam, new Vector3(-17.5f, 30.0f, 44.0f), new Vector3(-17.5f, 0.5f, 70.0f), Path.Combine(outDir, "05_overhead.png"));

            UnityEngine.Object.DestroyImmediate(camGo);
            Debug.Log($"[CityPolishInspector] Comisaria 4 perspectives + overhead saved to {outDir}");
        }

        public static string RunAuditAndCapture(BlockCaptureSpec spec, string stageFolder)
        {
            string outputDir = Path.Combine(spec.ScreenshotRoot, stageFolder);
            Directory.CreateDirectory(outputDir);

            var sb = new StringBuilder();
            sb.AppendLine($"=== {spec.BlockId.ToUpperInvariant()} POLISH AUDIT ({stageFolder.ToUpperInvariant()}) ===");

            // 1. Render Pipeline & Atmosphere
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            sb.AppendLine($"[RenderPipeline] {(rp != null ? rp.name : "NULL")}");
            sb.AppendLine($"[RenderSettings] Fog={RenderSettings.fog} Mode={RenderSettings.fogMode} Density={RenderSettings.fogDensity:F5} Skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "NULL")}");

            // 2. Lights in block & distance culling verification (Day 10:30 vs Night 21:30)
            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var allL = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in allL) { if (l.type == LightType.Directional) { sun = l; break; } }
            }

            // Save original lighting
            Color origSunCol = sun != null ? sun.color : Color.white;
            float origSunInt = sun != null ? sun.intensity : 1f;
            Quaternion origSunRot = sun != null ? sun.transform.rotation : Quaternion.identity;
            Color origAmb = RenderSettings.ambientLight;
            Color origSky = RenderSettings.ambientSkyColor;
            Color origEq = RenderSettings.ambientEquatorColor;
            Color origGnd = RenderSettings.ambientGroundColor;
            bool origFog = RenderSettings.fog;
            Color origFogCol = RenderSettings.fogColor;
            float origFogDens = RenderSettings.fogDensity;

            var allLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            int blockLampCount = 0;
            sb.AppendLine("[Lights in Block]");
            foreach (var l in allLights)
            {
                var p = l.transform.position;
                if (l.type == LightType.Point && p.x >= spec.XMin && p.x <= spec.XMax && p.z >= spec.ZMin && p.z <= spec.ZMax)
                {
                    blockLampCount++;
                    var prof = l.GetComponent<StreetLampProfile>();
                    string profInfo = prof != null ? $"profile(max={prof.MaxIntensity:F1},cull={prof.CullDistance:F0}m)" : "fallback";
                    sb.AppendLine($"  Light '{l.name}' pos={p:F2} range={l.range:F1} shadows={l.shadows} {profInfo}");
                }
            }
            sb.AppendLine($"  BlockPointLights={blockLampCount}");

            // Check Day vs Night active street lamps globally with culling at BlockCenter
            ApplyPreviewTime(tod, sun, 10.5f, spec.BlockCenter);
            int activeDayGlobal = CountActiveStreetLamps(allLights);
            ApplyPreviewTime(tod, sun, 21.5f, spec.BlockCenter);
            int activeNightGlobal = CountActiveStreetLamps(allLights);
            int totalStreetLampsGlobal = CountTotalStreetLamps(allLights);
            sb.AppendLine($"[StreetLampCulling] TotalSceneLamps={totalStreetLampsGlobal} | ActiveDay(10:30)={activeDayGlobal} | ActiveNight(21:30 at {spec.BlockId})={activeNightGlobal}");

            // 3. Static Batching & Groundedness check in Block
            sb.AppendLine($"[{spec.BlockId} Renderers & Groundedness]");
            var allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int totalRenderers = 0;
            int staticRenderers = 0;
            int floatingWarnings = 0;
            var checkedRoots = new HashSet<Transform>();

            foreach (var r in allRenderers)
            {
                var p = r.bounds.center;
                if (p.x < spec.XMin || p.x > spec.XMax || p.z < spec.ZMin || p.z > spec.ZMax) continue;
                totalRenderers++;
                if (r.gameObject.isStatic) staticRenderers++;

                Transform root = r.transform;
                while (root.parent != null && root.parent.name != "07_SidewalkDressing" && root.parent.name != "Environment_Buildings3D" && root.parent.name != "08_VerticalSigns" && root.parent.parent != null)
                {
                    if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Bld_R_") || root.name.StartsWith("Bld_E_") || root.name.StartsWith("Bld_Estadio_") || root.name.StartsWith("Bld_P_") || root.name.StartsWith("Bld_Garito") || root.name.StartsWith("Bld_Kiosco") || root.name.StartsWith("BusStop_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_") || root.name.StartsWith("Ricos_Tree_") || root.name.StartsWith("Sign_"))
                        break;
                    root = root.parent;
                }
                if (checkedRoots.Contains(root)) continue;
                if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Bld_R_") || root.name.StartsWith("Bld_E_") || root.name.StartsWith("Bld_Estadio_") || root.name.StartsWith("Bld_P_") || root.name.StartsWith("Bld_Garito") || root.name.StartsWith("Bld_Kiosco") || root.name.StartsWith("BusStop_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_") || root.name.StartsWith("Ricos_Tree_"))
                {
                    checkedRoots.Add(root);
                    Bounds b = CalculateCombinedBounds(root.gameObject);
                    float expectedY = spec.IsEastWestRoad
                        ? ((b.center.z > spec.RoadZMin && b.center.z < spec.RoadZMax) ? 0.015f : 0.16f)
                        : ((b.center.x > spec.RoadXMin && b.center.x < spec.RoadXMax) ? 0.015f : 0.16f);
                    float deltaY = b.min.y - expectedY;
                    if (Mathf.Abs(deltaY) > 0.08f)
                    {
                        floatingWarnings++;
                        sb.AppendLine($"  OFFSET '{root.name}' pos={root.position:F2} boundsMinY={b.min.y:F3} expectedY={expectedY:F3} delta={deltaY:+0.000;-0.000}");
                    }
                }
            }
            float staticPct = totalRenderers > 0 ? (staticRenderers * 100f / totalRenderers) : 100f;
            sb.AppendLine($"  Renderers={totalRenderers}, Static={staticRenderers} ({staticPct:F1}%), GroundingWarnings={floatingWarnings}");

            // 4. TextMeshes in block
            var textMeshes = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include);
            sb.AppendLine("[TextMeshes in Block]");
            foreach (var tm in textMeshes)
            {
                if (!tm.gameObject.activeInHierarchy) continue;
                var p = tm.transform.position;
                if (p.x >= spec.XMin - 12f && p.x <= spec.XMax + 15f && p.z >= spec.ZMin && p.z <= spec.ZMax)
                {
                    var mr = tm.GetComponent<MeshRenderer>();
                    string sh = (mr != null && mr.sharedMaterial != null && mr.sharedMaterial.shader != null) ? mr.sharedMaterial.shader.name : "null";
                    sb.AppendLine($"  TextMesh '{tm.name}' text='{tm.text.Replace("\n", " ")}' pos={p:F2} shader={sh}");
                }
            }

            // 5. Capture standardized 7 views
            CaptureViews(spec, outputDir, tod, sun);

            // Restore morning/original lighting
            if (sun != null)
            {
                sun.color = origSunCol;
                sun.intensity = origSunInt;
                sun.transform.rotation = origSunRot;
            }
            RenderSettings.ambientLight = origAmb;
            RenderSettings.ambientSkyColor = origSky;
            RenderSettings.ambientEquatorColor = origEq;
            RenderSettings.ambientGroundColor = origGnd;
            RenderSettings.fog = origFog;
            RenderSettings.fogColor = origFogCol;
            RenderSettings.fogDensity = origFogDens;
            ApplyPreviewTime(tod, sun, 10.5f, null);

            string reportPath = Path.Combine(outputDir, "audit.txt");
            File.WriteAllText(reportPath, sb.ToString());
            string summary = $"{spec.BlockId} ({stageFolder}): Static={staticRenderers}/{totalRenderers} ({staticPct:F1}%), BlockLamps={blockLampCount}, ActiveDay={activeDayGlobal}, ActiveNight={activeNightGlobal}, GroundWarnings={floatingWarnings}";
            Debug.Log($"[CityPolishInspector] {summary} -> {outputDir}");
            return summary;
        }

        private static void CaptureViews(BlockCaptureSpec spec, string outputDir, TimeOfDaySystem tod, Light sun)
        {
            var camGo = new GameObject($"{spec.BlockId}_CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 350f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            if (spec.Shots != null && spec.Shots.Length > 0)
            {
                ApplyPreviewTime(tod, sun, spec.Shots[0].Hour, spec.Shots[0].UseFocusCulling ? (Vector3?)spec.Shots[0].Pos : null);
                WarmupRender(cam, spec.Shots[0].Pos, spec.Shots[0].LookAt);

                for (int i = 0; i < spec.Shots.Length; i++)
                {
                    var shot = spec.Shots[i];
                    ApplyPreviewTime(tod, sun, shot.Hour, shot.UseFocusCulling ? (Vector3?)shot.Pos : null);
                    RenderToPng(cam, shot.Pos, shot.LookAt, Path.Combine(outputDir, shot.FileName));
                }
            }

            UnityEngine.Object.DestroyImmediate(camGo);
        }

        private static void ApplyPreviewTime(TimeOfDaySystem tod, Light sun, float hour, Vector3? focusPos)
        {
            if (tod != null)
            {
                if (tod.Clock == null)
                {
                    var ensure = typeof(TimeOfDaySystem).GetMethod("EnsureClock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    ensure?.Invoke(tod, null);
                }
                tod.Clock?.SetTime(1, hour);
                tod.ApplyCurrentAtmosphere(focusPos);
            }
            else if (sun != null)
            {
                TimeOfDaySystem.EvaluateLighting(hour, out Color sCol, out float sInt, out float pitch, out Color amb);
                sun.color = sCol;
                sun.intensity = sInt;
                sun.transform.rotation = Quaternion.Euler(pitch, -32f, 0f);
                RenderSettings.ambientLight = amb;
            }
        }

        private static int CountActiveStreetLamps(Light[] lights)
        {
            int c = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Point &&
                    lights[i].name.IndexOf("StreetLampLight", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    lights[i].enabled && lights[i].intensity > 0.01f)
                    c++;
            }
            return c;
        }

        private static int CountTotalStreetLamps(Light[] lights)
        {
            int c = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null && lights[i].type == LightType.Point &&
                    lights[i].name.IndexOf("StreetLampLight", StringComparison.OrdinalIgnoreCase) >= 0)
                    c++;
            }
            return c;
        }

        private static void WarmupRender(Camera cam, Vector3 pos, Vector3 lookAt)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            var rt = new RenderTexture(256, 144, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
        }

        private static void RenderToPng(Camera cam, Vector3 pos, Vector3 lookAt, string path)
        {
            const int width = 1280;
            const int height = 720;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();

                byte[] png = tex.EncodeToPNG();
                WriteAllBytesWithRetry(path, png);
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        private static void WriteAllBytesWithRetry(string path, byte[] data)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    File.WriteAllBytes(path, data);
                    return;
                }
                catch (IOException) when (attempt < 4)
                {
                    System.Threading.Thread.Sleep(150 * (attempt + 1));
                }
            }
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, data);
            File.Copy(tmp, path, true);
            File.Delete(tmp);
        }

        private static Bounds CalculateCombinedBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }
    }
}
#endif
