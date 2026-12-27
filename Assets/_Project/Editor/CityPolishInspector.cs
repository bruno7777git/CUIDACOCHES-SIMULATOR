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
                    if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_") || root.name.StartsWith("Sign_"))
                        break;
                    root = root.parent;
                }
                if (checkedRoots.Contains(root)) continue;
                if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_"))
                {
                    checkedRoots.Add(root);
                    Bounds b = CalculateCombinedBounds(root.gameObject);
                    float expectedY = (b.center.x > spec.RoadXMin && b.center.x < spec.RoadXMax) ? 0.015f : 0.16f;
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
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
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
