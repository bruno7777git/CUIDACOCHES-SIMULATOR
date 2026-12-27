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
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Herramienta de diagnóstico y captura de referencia para la Fase de Pulido de la Primera Cuadra (cuadra_1).
    /// Permite auditar iluminación, materiales, groundedness, cámara, audio, UI y capturar vistas consistentes antes/después.
    /// </summary>
    public static class Cuadra1PolishInspector
    {
        private const string ScenePath = "Assets/_Project/Scenes/Neighborhood_01.unity";
        private const string BaselineDir = "Assets/Screenshots/pulido-cuadra1/before";
        private const string AfterDir = "Assets/Screenshots/pulido-cuadra1/after";

        public static void RunBaselineAuditAndCapture()
        {
            RunAuditAndCapture(BaselineDir, "before");
        }

        public static void RunAfterAuditAndCapture()
        {
            RunAuditAndCapture(AfterDir, "after");
        }

        public static void CaptureStage(string stageFolderName)
        {
            string dir = Path.Combine("Assets/Screenshots/pulido-cuadra1-v2", stageFolderName);
            RunAuditAndCapture(dir, stageFolderName, openScene: false);
        }

        private static void RunAuditAndCapture(string outputDir, string tag, bool openScene = true)
        {
            if (openScene)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Directory.CreateDirectory(outputDir);

            var sb = new StringBuilder();
            sb.AppendLine($"=== CUADRA 1 POLISH AUDIT ({tag.ToUpperInvariant()}) ===");

            // 1. Render Pipeline & Quality
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            sb.AppendLine($"[RenderPipeline] {(rp != null ? rp.name : "NULL")}");
            if (rp != null)
            {
                sb.AppendLine($"  HDR={rp.supportsHDR} MSAA={rp.msaaSampleCount} ShadowDist={rp.shadowDistance} Cascades={rp.shadowCascadeCount} MainShadowRes={rp.mainLightShadowmapResolution} SoftShadows={rp.supportsSoftShadows}");
            }

            // 2. RenderSettings
            sb.AppendLine($"[RenderSettings] Fog={RenderSettings.fog} Mode={RenderSettings.fogMode} Density={RenderSettings.fogDensity:F5} Color={RenderSettings.fogColor}");
            sb.AppendLine($"  AmbientMode={RenderSettings.ambientMode} Sky={RenderSettings.ambientSkyColor} Equator={RenderSettings.ambientEquatorColor} Ground={RenderSettings.ambientGroundColor} Flat={RenderSettings.ambientLight}");
            sb.AppendLine($"  Skybox={(RenderSettings.skybox != null ? RenderSettings.skybox.name : "NULL")}");

            // 3. Global Volumes
            var volumes = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include);
            sb.AppendLine($"[Volumes] Count={volumes.Length}");
            foreach (var v in volumes)
            {
                sb.AppendLine($"  Volume '{v.name}' active={v.gameObject.activeInHierarchy} global={v.isGlobal} weight={v.weight} profile={(v.sharedProfile != null ? v.sharedProfile.name : "NULL")}");
            }

            // 4. Lights
            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
            sb.AppendLine($"[Lights] Count={lights.Length}");
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional || (l.transform.position.x >= -46f && l.transform.position.x <= -24f && l.transform.position.z >= 4f && l.transform.position.z <= 48f))
                {
                    sb.AppendLine($"  Light '{l.name}' type={l.type} active={l.gameObject.activeInHierarchy} int={l.intensity:F2} col={l.color} shadows={l.shadows} strength={l.shadowStrength:F2} bias={l.shadowBias:F3} normalBias={l.shadowNormalBias:F3} rot={l.transform.eulerAngles}");
                }
            }

            // 5. Main Camera & Player
            var cam = Camera.main;
            if (cam != null)
            {
                var ucd = cam.GetComponent<UniversalAdditionalCameraData>();
                sb.AppendLine($"[Camera.main] '{cam.name}' fov={cam.fieldOfView} near={cam.nearClipPlane} far={cam.farClipPlane} hdr={cam.allowHDR} msaa={cam.allowMSAA} postProc={(ucd != null ? ucd.renderPostProcessing.ToString() : "no-ucd")} aa={(ucd != null ? ucd.antialiasing.ToString() : "no-ucd")}");
            }
            var fps = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
            if (fps != null)
            {
                var cc = fps.GetComponent<CharacterController>();
                sb.AppendLine($"[Player] pos={fps.transform.position} cc.height={cc?.height} cc.radius={cc?.radius} cc.stepOffset={cc?.stepOffset} cc.slopeLimit={cc?.slopeLimit} cc.skinWidth={cc?.skinWidth}");
            }

            // 6. AudioManager & Radios
            var audioMgr = UnityEngine.Object.FindAnyObjectByType<AudioManager>();
            if (audioMgr != null)
            {
                var so = new SerializedObject(audioMgr);
                bool proc = so.FindProperty("enableProceduralAudio")?.boolValue ?? false;
                sb.AppendLine($"[AudioManager] '{audioMgr.name}' enableProceduralAudio={proc} pos={audioMgr.transform.position}");
            }
            var radios = UnityEngine.Object.FindObjectsByType<DiegeticRadio>(FindObjectsInactive.Include);
            sb.AppendLine($"[DiegeticRadios] Count={radios.Length}");
            foreach (var r in radios)
            {
                sb.AppendLine($"  Radio '{r.name}' active={r.gameObject.activeInHierarchy} pos={r.transform.position} freq={r.FrequencyHz}");
            }

            // 7. TextMeshes / StreetSignBoards in or near Cuadra 1
            var textMeshes = UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include);
            sb.AppendLine($"[TextMeshes] Total={textMeshes.Length}");
            foreach (var tm in textMeshes)
            {
                if (!tm.gameObject.activeInHierarchy) continue;
                var p = tm.transform.position;
                bool inCuadra1 = p.x >= -55f && p.x <= -18f && p.z >= 0f && p.z <= 52f;
                if (inCuadra1 || tm.text.Contains("BARRIO") || tm.text.Contains("CAFETERIA"))
                {
                    sb.AppendLine($"  TextMesh '{GetPath(tm.transform)}' text='{tm.text.Replace("\n", " ")}' pos={p} scale={tm.transform.lossyScale} charSize={tm.characterSize} fontSize={tm.fontSize} color={tm.color}");
                }
            }

            // 8. Groundedness check in Cuadra 1 (props, buildings, NPCs)
            sb.AppendLine("[Cuadra1 Objects Groundedness Check]");
            var allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude);
            int c1Renderers = 0;
            int c1StaticRenderers = 0;
            int floatingWarnings = 0;
            var checkedRoots = new HashSet<Transform>();
            foreach (var r in allRenderers)
            {
                var p = r.bounds.center;
                if (p.x < -46f || p.x > -24f || p.z < 5f || p.z > 47f) continue;
                c1Renderers++;
                if (r.gameObject.isStatic) c1StaticRenderers++;

                Transform root = r.transform;
                while (root.parent != null && root.parent.name != "07_SidewalkDressing" && root.parent.name != "Environment_Buildings3D" && root.parent.name != "08_VerticalSigns" && root.parent.parent != null)
                {
                    if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_") || root.name.StartsWith("Sign_") || root.name.StartsWith("NPC") || root.name.StartsWith("Pedestrian") || root.name.StartsWith("Cuidacoches") || root.name.StartsWith("Police"))
                        break;
                    root = root.parent;
                }
                if (checkedRoots.Contains(root)) continue;
                if (root.name.StartsWith("Bld3D_") || root.name.StartsWith("Lamp_") || root.name.StartsWith("Trash_") || root.name.StartsWith("Tree_") || root.name.StartsWith("NPC") || root.name.StartsWith("Pedestrian") || root.name.StartsWith("Cuidacoches") || root.name.StartsWith("Police"))
                {
                    checkedRoots.Add(root);
                    Bounds b = CalculateCombinedBounds(root.gameObject);
                    float expectedY = (b.center.x > -38.5f && b.center.x < -29.5f) ? 0.015f : 0.16f;
                    float deltaY = b.min.y - expectedY;
                    if (Mathf.Abs(deltaY) > 0.08f)
                    {
                        floatingWarnings++;
                        sb.AppendLine($"  OFFSET '{root.name}' pos={root.position} boundsMinY={b.min.y:F3} expectedY={expectedY:F3} delta={deltaY:+0.000;-0.000}");
                    }
                }
            }
            sb.AppendLine($"  Cuadra1 Renderers={c1Renderers}, Static={c1StaticRenderers}, GroundingWarnings={floatingWarnings}");

            // 9. Capture standardized views of Cuadra 1
            CaptureViews(outputDir);

            string reportPath = Path.Combine(outputDir, "audit.txt");
            File.WriteAllText(reportPath, sb.ToString());
            Debug.Log($"[Cuadra1PolishInspector] Audit & screenshots written to {outputDir}");
        }

        private static void CaptureViews(string outputDir)
        {
            var camGo = new GameObject("Cuadra1_CaptureCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 62f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 350f;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var ucd = camGo.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude);
                foreach (var l in lights) { if (l.type == LightType.Directional) { sun = l; break; } }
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

            // Warmup frame so URP compiles all shaders before capturing the first screenshot
            ApplyPreviewTime(tod, sun, 10.5f);
            WarmupRender(cam, new Vector3(-36.5f, 1.75f, 9.5f), new Vector3(-35.2f, 2.2f, 34.0f));

            // Daytime views (10:30 morning)
            RenderToPng(cam, new Vector3(-36.5f, 1.75f, 9.5f), new Vector3(-35.2f, 2.2f, 34.0f), Path.Combine(outputDir, "01_cuadra1_north_morning.png"));
            RenderToPng(cam, new Vector3(-32.2f, 1.75f, 13.5f), new Vector3(-39.5f, 2.4f, 23.5f), Path.Combine(outputDir, "02_cuadra1_cafe_curb.png"));
            RenderToPng(cam, new Vector3(-36.2f, 1.75f, 41.5f), new Vector3(-34.5f, 2.0f, 12.0f), Path.Combine(outputDir, "03_cuadra1_south_view.png"));

            // Neutral midday facade views (12:30)
            ApplyPreviewTime(tod, sun, 12.5f);
            RenderToPng(cam, new Vector3(-33.5f, 2.0f, 22.0f), new Vector3(-25.7f, 3.2f, 29.0f), Path.Combine(outputDir, "06_cuadra1_east_facades_noon.png"));
            RenderToPng(cam, new Vector3(-32.8f, 2.0f, 28.0f), new Vector3(-42.1f, 2.8f, 26.0f), Path.Combine(outputDir, "07_cuadra1_west_facades_noon.png"));

            // Golden hour / Sunset view (18:00)
            ApplyPreviewTime(tod, sun, 18.0f);
            RenderToPng(cam, new Vector3(-36.5f, 1.75f, 9.5f), new Vector3(-35.2f, 2.2f, 34.0f), Path.Combine(outputDir, "04_cuadra1_sunset.png"));

            // Night view (21:30)
            ApplyPreviewTime(tod, sun, 21.5f);
            RenderToPng(cam, new Vector3(-36.5f, 1.75f, 9.5f), new Vector3(-35.2f, 2.2f, 34.0f), Path.Combine(outputDir, "05_cuadra1_night.png"));

            // Restore lighting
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

            UnityEngine.Object.DestroyImmediate(camGo);
        }

        private static void ApplyPreviewTime(TimeOfDaySystem tod, Light sun, float hour)
        {
            if (tod != null)
            {
                if (tod.Clock == null)
                {
                    var ensure = typeof(TimeOfDaySystem).GetMethod("EnsureClock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    ensure?.Invoke(tod, null);
                }
                tod.Clock?.SetTime(1, hour);
                tod.ApplyCurrentAtmosphere();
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

        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
#endif
