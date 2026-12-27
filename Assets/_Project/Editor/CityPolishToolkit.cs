#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Biblioteca estática compartida para el pulido visual y técnico de todas las cuadras y barrios
    /// de Neighborhood_01.unity. Centraliza materiales, overrides por instancia, molduras 3D,
    /// carteles depth-tested, árboles low-poly facetados, parches orgánicos, luminarias con perfil
    /// y static batching sin tocar cuadra_1 ni prefabs globales.
    /// </summary>
    public static class CityPolishToolkit
    {
        public const float RoadTopY = 0.015f;
        public const float SidewalkTopY = 0.16f;

        public const string SharedTexDir = "Assets/_Project/Art/Textures/Cuadra1Polish";
        public const string SharedMatDir = "Assets/_Project/Art/Materials/Cuadra1Polish";
        public const string SharedMeshDir = "Assets/_Project/Art/Meshes/Cuadra1Polish";
        public const string DistrictMatRoot = "Assets/_Project/Art/Materials/DistrictPolish";
        public const string LampPrefabPath = "Assets/_Project/Prefabs/Buildings/Props/Prop_PosteLuz.prefab";
        public const string TrashPrefabPath = "Assets/_Project/Prefabs/Buildings/Props/Prop_TachoBasura.prefab";

        // =====================================================================
        // CARGA DE ASSETS COMPARTIDOS
        // =====================================================================
        public static void EnsureFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath)) return;
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        public static Texture2D LoadSharedTexture(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{SharedTexDir}/{fileName}");
        }

        public static Material LoadSharedMaterial(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Material>($"{SharedMatDir}/{fileName}");
        }

        public static Mesh LoadSharedMesh(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Mesh>($"{SharedMeshDir}/{fileName}");
        }

        public static Mesh[] LoadCanopyMeshes()
        {
            return new[]
            {
                LoadSharedMesh("Mesh_C1_Canopy_A.asset"),
                LoadSharedMesh("Mesh_C1_Canopy_B.asset"),
                LoadSharedMesh("Mesh_C1_Canopy_C.asset"),
            };
        }

        public static Mesh LoadTrunkMesh()
        {
            return LoadSharedMesh("Mesh_C1_Trunk.asset");
        }

        // =====================================================================
        // FÁBRICA DE MATERIALES Y OVERRIDES LOCALES POR INSTANCIA
        // =====================================================================
        public static Material GetOrCreateSimpleMat(string matDir, string name, Color color, float smoothness)
        {
            EnsureFolder(matDir);
            string path = $"{matDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetOrCreateTexturedMat(string matDir, string name, Texture2D tex, Vector2 tiling, Color tint, float smoothness)
        {
            var mat = GetOrCreateSimpleMat(matDir, name, tint, smoothness);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", tiling); }
                if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", tiling); }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetOrCreateGlassMat(string matDir, string name, Texture2D tex, Color tint, Color emission, float smoothness)
        {
            var mat = GetOrCreateTexturedMat(matDir, name, tex, Vector2.one, tint, smoothness);
            if (emission.maxColorComponent > 0.001f)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        public static Material GetOrCreateEmissiveMat(string matDir, string name, Color baseColor, Color emissionColor)
        {
            var mat = GetOrCreateSimpleMat(matDir, name, baseColor, 0.25f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Reemplaza materiales únicamente en la instancia de escena del edificio (sharedMaterials),
        /// sin modificar prefabs globales.
        /// </summary>
        public static int OverrideBuildingMaterials(string buildingName, Dictionary<string, Material> replacements)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;
            var mr = go.GetComponentInChildren<MeshRenderer>();
            if (mr == null) return 0;

            var mats = mr.sharedMaterials;
            int changed = 0;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string origName = mats[i].name;
                foreach (var kv in replacements)
                {
                    if (kv.Value == null) continue;
                    if (origName == kv.Key || origName == kv.Key + " (Instance)")
                    {
                        mats[i] = kv.Value;
                        changed++;
                        break;
                    }
                }
            }
            if (changed > 0)
            {
                mr.sharedMaterials = mats;
                EditorUtility.SetDirty(mr);
            }
            return changed;
        }

        // =====================================================================
        // PRIMITIVAS ARQUITECTÓNICAS 3D
        // =====================================================================
        public static GameObject CreateBox(GameObject parent, string name, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        public static int BuildPlinth(GameObject parent, string name, float facadeX, float normalX, float zMin, float zMax, float height, Material bodyMat, Material capMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float zLen = zMax - zMin;
            float depth = 0.12f;
            float cx = facadeX + normalX * (depth * 0.35f);
            // Hundido 0.02 m en la vereda para contacto 0-gap
            CreateBox(parent, name, new Vector3(cx, SidewalkTopY + height * 0.5f - 0.01f, zMid), new Vector3(depth, height + 0.02f, zLen), bodyMat);
            CreateBox(parent, name + "_Cap", new Vector3(facadeX + normalX * (depth * 0.45f), SidewalkTopY + height + 0.025f, zMid), new Vector3(depth + 0.03f, 0.05f, zLen + 0.02f), capMat);
            return 2;
        }

        public static int BuildShopWindowFrame(GameObject parent, string name, float glassX, float normalX, float zMin, float zMax, float yMin, float yMax, Material frameMat, Material shutterMat, Material sillMat, bool hasShutterBox)
        {
            int c = 0;
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float yMid = (yMin + yMax) * 0.5f;
            float h = yMax - yMin;

            float frameDepth = 0.14f;
            float frameThick = 0.10f;
            float fx = glassX + normalX * (frameDepth * 0.45f);

            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - frameThick * 0.35f), new Vector3(frameDepth, h + 0.12f, frameThick), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + frameThick * 0.35f), new Vector3(frameDepth, h + 0.12f, frameThick), frameMat);
            CreateBox(parent, name + "_Header", new Vector3(fx, yMax + frameThick * 0.35f, zMid), new Vector3(frameDepth + 0.03f, frameThick, w + frameThick * 1.6f), frameMat);
            CreateBox(parent, name + "_Sill", new Vector3(glassX + normalX * 0.09f, yMin - 0.045f, zMid), new Vector3(0.20f, 0.09f, w + 0.24f), sillMat);
            c += 4;

            if (hasShutterBox)
            {
                CreateBox(parent, name + "_ShutterBox", new Vector3(glassX + normalX * 0.10f, yMax + 0.16f, zMid), new Vector3(0.20f, 0.22f, w + 0.18f), shutterMat);
                c++;
            }
            return c;
        }

        public static int BuildUpperWindowFrame(GameObject parent, string name, float glassX, float normalX, float zMin, float zMax, float yMin, float yMax, Material frameMat, Material sillMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float yMid = (yMin + yMax) * 0.5f;
            float h = yMax - yMin;

            float frameDepth = 0.12f;
            float frameThick = 0.08f;
            float fx = glassX + normalX * (frameDepth * 0.40f);

            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - 0.03f), new Vector3(frameDepth, h + 0.08f, frameThick), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + 0.03f), new Vector3(frameDepth, h + 0.08f, frameThick), frameMat);
            CreateBox(parent, name + "_Lintel", new Vector3(glassX + normalX * 0.08f, yMax + 0.05f, zMid), new Vector3(0.16f, 0.10f, w + 0.22f), sillMat);
            CreateBox(parent, name + "_Sill", new Vector3(glassX + normalX * 0.10f, yMin - 0.05f, zMid), new Vector3(0.20f, 0.09f, w + 0.24f), sillMat);
            return 4;
        }

        public static int BuildDoorFrame(GameObject parent, string name, float doorX, float normalX, float zMin, float zMax, float yTop, Material frameMat, Material thresholdMat, Material handleMat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float w = zMax - zMin;
            float h = yTop - SidewalkTopY;
            float yMid = SidewalkTopY + h * 0.5f;
            float fx = doorX + normalX * 0.06f;

            CreateBox(parent, name + "_JambL", new Vector3(fx, yMid, zMin - 0.04f), new Vector3(0.14f, h, 0.09f), frameMat);
            CreateBox(parent, name + "_JambR", new Vector3(fx, yMid, zMax + 0.04f), new Vector3(0.14f, h, 0.09f), frameMat);
            CreateBox(parent, name + "_Header", new Vector3(fx, yTop + 0.05f, zMid), new Vector3(0.16f, 0.11f, w + 0.20f), frameMat);
            CreateBox(parent, name + "_Step", new Vector3(doorX + normalX * 0.14f, SidewalkTopY + 0.045f, zMid), new Vector3(0.30f, 0.09f, w + 0.14f), thresholdMat);
            CreateBox(parent, name + "_Handle", new Vector3(doorX + normalX * 0.08f, SidewalkTopY + 1.08f, zMin + 0.20f), new Vector3(0.05f, 0.34f, 0.04f), handleMat);
            return 5;
        }

        public static int BuildCornice(GameObject parent, string name, float facadeX, float normalX, float zMin, float zMax, float yPos, Material mat)
        {
            float zMid = (zMin + zMax) * 0.5f;
            float zLen = zMax - zMin;
            CreateBox(parent, name + "_Lower", new Vector3(facadeX + normalX * 0.08f, yPos - 0.09f, zMid), new Vector3(0.18f, 0.10f, zLen + 0.08f), mat);
            CreateBox(parent, name + "_Upper", new Vector3(facadeX + normalX * 0.13f, yPos + 0.02f, zMid), new Vector3(0.28f, 0.12f, zLen + 0.16f), mat);
            return 2;
        }

        public static int BuildFacadeSign(
            GameObject parent,
            string name,
            string label,
            float facadeX,
            float normalX,
            float zCenter,
            float yCenter,
            float width,
            float height,
            Material boardMat,
            Material trimMat,
            Color textColor,
            float charSize = 0.044f)
        {
            var signRoot = new GameObject(name);
            signRoot.transform.SetParent(parent.transform, false);

            float bx = facadeX + normalX * 0.10f;
            CreateBox(signRoot, name + "_Board", new Vector3(bx, yCenter, zCenter), new Vector3(0.12f, height, width), boardMat);
            CreateBox(signRoot, name + "_TrimTop", new Vector3(bx + normalX * 0.02f, yCenter + height * 0.5f + 0.03f, zCenter), new Vector3(0.16f, 0.06f, width + 0.08f), trimMat);
            CreateBox(signRoot, name + "_TrimBot", new Vector3(bx + normalX * 0.02f, yCenter - height * 0.5f - 0.03f, zCenter), new Vector3(0.16f, 0.06f, width + 0.08f), trimMat);

            var textGo = new GameObject(name + "_Text");
            textGo.transform.SetParent(signRoot.transform, false);
            textGo.transform.position = new Vector3(bx + normalX * 0.075f, yCenter, zCenter);
            textGo.transform.rotation = Quaternion.Euler(0f, normalX > 0f ? -90f : 90f, 0f);
            textGo.transform.localScale = Vector3.one;

            var tm = textGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.fontSize = 52;
            tm.characterSize = charSize;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = textColor;

            ApplyDepthTestedTextMaterial(tm);
            return 4;
        }

        public static void ApplyDepthTestedTextMaterial(TextMesh tm)
        {
            if (tm == null) return;
            var shader = Shader.Find("Cuidacoches/WorldTextDepthTested");
            var mr = tm.GetComponent<MeshRenderer>();
            if (shader == null || mr == null || tm.font == null) return;

            string matPath = $"{SharedMatDir}/Mat_WorldText_{tm.font.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                EnsureFolder(SharedMatDir);
                mat = new Material(shader);
                if (tm.font.material != null) mat.mainTexture = tm.font.material.mainTexture;
                mat.color = Color.white;
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
                if (tm.font.material != null) mat.mainTexture = tm.font.material.mainTexture;
                EditorUtility.SetDirty(mat);
            }
            mr.sharedMaterial = mat;
            EditorUtility.SetDirty(mr);
        }

        /// <summary>
        /// Garantiza que un cartel TextMesh existente use WorldTextDepthTested y le agrega respaldo de chapa
        /// detrás de su plano local (en el contenedor de pulido, sin mover el GameObject original).
        /// </summary>
        public static int UpgradeExistingWorldSign(GameObject parent, string signName, Material boardMat, Material trimMat, float width, float height, float charSize = 0.055f)
        {
            var go = GameObject.Find(signName);
            if (go == null) return 0;
            var tm = go.GetComponent<TextMesh>();
            if (tm == null) return 0;

            tm.characterSize = charSize;
            tm.fontStyle = FontStyle.Bold;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.96f, 0.92f, 0.82f, 1f);
            ApplyDepthTestedTextMaterial(tm);
            EditorUtility.SetDirty(tm);

            var backRoot = new GameObject($"SignBack_{signName}");
            backRoot.transform.SetParent(parent.transform, false);
            // En TextMesh el texto mira hacia -transform.forward, así que el respaldo va en +transform.forward
            backRoot.transform.position = go.transform.position + go.transform.forward * 0.08f;
            backRoot.transform.rotation = go.transform.rotation;

            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = $"{signName}_Board";
            board.transform.SetParent(backRoot.transform, false);
            board.transform.localPosition = Vector3.zero;
            board.transform.localScale = new Vector3(width, height, 0.10f);
            board.GetComponent<Renderer>().sharedMaterial = boardMat;
            UnityEngine.Object.DestroyImmediate(board.GetComponent<Collider>());

            var topTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            topTrim.name = $"{signName}_TrimTop";
            topTrim.transform.SetParent(backRoot.transform, false);
            topTrim.transform.localPosition = new Vector3(0f, height * 0.5f + 0.03f, -0.01f);
            topTrim.transform.localScale = new Vector3(width + 0.08f, 0.06f, 0.14f);
            topTrim.GetComponent<Renderer>().sharedMaterial = trimMat;
            UnityEngine.Object.DestroyImmediate(topTrim.GetComponent<Collider>());

            var botTrim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            botTrim.name = $"{signName}_TrimBot";
            botTrim.transform.SetParent(backRoot.transform, false);
            botTrim.transform.localPosition = new Vector3(0f, -height * 0.5f - 0.03f, -0.01f);
            botTrim.transform.localScale = new Vector3(width + 0.08f, 0.06f, 0.14f);
            botTrim.GetComponent<Renderer>().sharedMaterial = trimMat;
            UnityEngine.Object.DestroyImmediate(botTrim.GetComponent<Collider>());

            return 3;
        }

        // =====================================================================
        // BUILDERS DE FACHADA POR PREFAB ESTÁNDAR (LocalComercial A/B y Depto A/B/C)
        // =====================================================================
        /// <summary>
        /// Construye zócalo, escaparate 3D con persiana, puerta con escalón y manija,
        /// ventanas de planta alta, cornisa superior y cartel comercial para Bld_LocalComercial_A o B.
        /// Calcula automáticamente posición y orientación (normalX = +1 vereda Oeste, -1 vereda Este).
        /// </summary>
        public static int BuildLocalComercialFacade(
            GameObject parent,
            string buildingName,
            string tag,
            string signLabel,
            bool isTypeB,
            Material plinthMat,
            Material frameMat,
            Material upperFrameMat,
            Material shutterMat,
            Material corniceMat,
            Material thresholdMat,
            Material handleMat,
            Material signBoardMat,
            Material signTrimMat,
            Color signTextColor,
            bool hasShutterBox = true,
            float signWidth = 3.05f)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;

            float rotY = Mathf.Repeat(go.transform.eulerAngles.y, 360f);
            // rotY ~ 90 => vereda Este, mira hacia -X (normalX = -1); rotY ~ 270 => vereda Oeste, mira hacia +X (normalX = +1)
            float normalX = (rotY > 180f) ? +1f : -1f;
            float wallOffset = isTypeB ? 2.68f : 2.71f;
            float facadeX = go.transform.position.x + normalX * wallOffset;
            float bldZ = go.transform.position.z;

            float halfWidth = isTypeB ? 3.68f : 3.63f;
            float zMin = bldZ - halfWidth;
            float zMax = bldZ + halfWidth;

            float doorCenterZ = bldZ + normalX * 2.20f;
            float shopWinCenterZ = bldZ - normalX * 0.95f;
            float upWin1CenterZ = bldZ - 1.85f;
            float upWin2CenterZ = bldZ + 1.85f;

            float plinthX = facadeX + normalX * 0.05f;
            float glassX = facadeX + normalX * 0.08f;
            float doorX = facadeX + normalX * 0.10f;
            float corniceY = isTypeB ? 7.68f : 6.76f;

            int pieces = 0;
            pieces += BuildPlinth(parent, $"Plinth_{tag}", plinthX, normalX, zMin, zMax, 0.52f, plinthMat, corniceMat);
            pieces += BuildShopWindowFrame(parent, $"Win_{tag}_Main", glassX, normalX, shopWinCenterZ - 1.65f, shopWinCenterZ + 1.65f, 1.04f, 2.69f, frameMat, shutterMat, corniceMat, hasShutterBox);
            pieces += BuildDoorFrame(parent, $"Door_{tag}", doorX, normalX, doorCenterZ - 0.675f, doorCenterZ + 0.675f, 2.59f, frameMat, thresholdMat, handleMat);
            pieces += BuildUpperWindowFrame(parent, $"UpWin_{tag}_L", glassX, normalX, upWin1CenterZ - 0.75f, upWin1CenterZ + 0.75f, 4.39f, 5.74f, upperFrameMat, corniceMat);
            pieces += BuildUpperWindowFrame(parent, $"UpWin_{tag}_R", glassX, normalX, upWin2CenterZ - 0.75f, upWin2CenterZ + 0.75f, 4.39f, 5.74f, upperFrameMat, corniceMat);
            pieces += BuildCornice(parent, $"Cornice_{tag}", plinthX, normalX, zMin - 0.02f, zMax + 0.02f, corniceY, corniceMat);

            if (!string.IsNullOrEmpty(signLabel))
            {
                pieces += BuildFacadeSign(parent, $"Sign_{tag}_Facade", signLabel, glassX, normalX, bldZ, 3.68f, signWidth, 0.54f, signBoardMat, signTrimMat, signTextColor);
            }
            return pieces;
        }

        /// <summary>
        /// Construye zócalo, abertura PB, puerta de consorcio con escalón/manija,
        /// cornisa de planta baja y cornisa de remate superior para Bld_DeptoUrbano_A / B / C.
        /// </summary>
        public static int BuildDeptoUrbanoFacade(
            GameObject parent,
            string buildingName,
            string tag,
            char variant,
            Material plinthMat,
            Material frameMat,
            Material shutterMat,
            Material corniceMat,
            Material thresholdMat,
            Material handleMat,
            bool hasShutterBox = true)
        {
            var go = GameObject.Find(buildingName);
            if (go == null) return 0;

            float rotY = Mathf.Repeat(go.transform.eulerAngles.y, 360f);
            float normalX = (rotY > 180f) ? +1f : -1f;
            float wallOffset = (variant == 'C') ? 2.92f : 2.87f;
            float facadeX = go.transform.position.x + normalX * wallOffset;
            float bldZ = go.transform.position.z;

            float halfWidth = (variant == 'C') ? 3.78f : 3.68f;
            float zMin = bldZ - halfWidth;
            float zMax = bldZ + halfWidth;

            float doorCenterZ = bldZ + normalX * 2.10f;
            float pbWinCenterZ = bldZ - normalX * 1.10f;

            float plinthX = facadeX + normalX * 0.02f;
            float glassX = facadeX + normalX * 0.12f;
            float doorX = facadeX + normalX * 0.14f;
            float topCorniceY = variant == 'A' ? 9.94f : (variant == 'B' ? 12.14f : 13.34f);

            int pieces = 0;
            pieces += BuildPlinth(parent, $"Plinth_{tag}", plinthX, normalX, zMin, zMax, 0.50f, plinthMat, corniceMat);
            pieces += BuildShopWindowFrame(parent, $"Win_{tag}_PB", glassX, normalX, pbWinCenterZ - 1.45f, pbWinCenterZ + 1.45f, 1.14f, 2.69f, frameMat, shutterMat, corniceMat, hasShutterBox);
            pieces += BuildDoorFrame(parent, $"Door_{tag}_PB", doorX, normalX, doorCenterZ - 0.66f, doorCenterZ + 0.66f, 2.64f, frameMat, thresholdMat, handleMat);
            pieces += BuildCornice(parent, $"Cornice_{tag}_PB", facadeX + normalX * 0.04f, normalX, zMin, zMax, 3.52f, corniceMat);
            pieces += BuildCornice(parent, $"Cornice_{tag}_Top", plinthX, normalX, zMin - 0.02f, zMax + 0.02f, topCorniceY, corniceMat);
            return pieces;
        }

        // =====================================================================
        // INTEGRACIÓN AMBIENTAL (ÁRBOLES, ASFALTO, FAROLES, COLLARINES, PROPS)
        // =====================================================================
        public static bool ReplaceSphericalTreeWithFaceted(
            GameObject parent,
            string origTreeName,
            string newTreeName,
            int variant,
            Material matTrunk,
            Material matLeafMid,
            Material matLeafSun,
            Material matLeafDeep,
            Material matLeafOlive)
        {
            var origTree = GameObject.Find(origTreeName);
            if (origTree == null) return false;

            var oldRends = origTree.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < oldRends.Length; i++) oldRends[i].enabled = false;

            Vector3 basePos = new Vector3(origTree.transform.position.x, 0.20f, origTree.transform.position.z);
            BuildFacetedUrbanTree(parent, newTreeName, basePos, variant, matTrunk, matLeafMid, matLeafSun, matLeafDeep, matLeafOlive, createPlanter: false);
            return true;
        }

        public static void BuildFacetedUrbanTree(
            GameObject parent,
            string name,
            Vector3 basePos,
            int variant,
            Material matTrunk,
            Material matLeafMid,
            Material matLeafSun,
            Material matLeafDeep,
            Material matLeafOlive,
            bool createPlanter = false,
            Material matRim = null,
            Material matSoil = null)
        {
            Mesh trunkMesh = LoadTrunkMesh();
            Mesh[] canopyMeshes = LoadCanopyMeshes();
            if (trunkMesh == null || canopyMeshes[0] == null) return;

            var root = new GameObject(name);
            root.transform.SetParent(parent.transform, false);
            root.transform.position = basePos;

            if (createPlanter)
            {
                if (matRim != null)
                    CreateBox(root, $"{name}_PlanterRim", new Vector3(basePos.x, SidewalkTopY + 0.06f, basePos.z), new Vector3(1.18f, 0.14f, 1.18f), matRim);
                if (matSoil != null)
                    CreateBox(root, $"{name}_PlanterSoil", new Vector3(basePos.x, SidewalkTopY + 0.10f, basePos.z), new Vector3(0.96f, 0.10f, 0.96f), matSoil);
            }

            var treeBody = new GameObject("TreeBody");
            treeBody.transform.SetParent(root.transform, false);
            treeBody.transform.localPosition = Vector3.zero;
            treeBody.transform.localRotation = Quaternion.Euler(0f, (variant % 2 == 0) ? 18f + variant * 23f : 124f + variant * 19f, 0f);

            var trunk = new GameObject("Trunk_Main");
            trunk.transform.SetParent(treeBody.transform, false);
            trunk.transform.localPosition = Vector3.zero;
            trunk.transform.localRotation = Quaternion.Euler(variant % 2 == 0 ? 2f : -2.5f, 0f, variant % 2 == 0 ? -2f : 3f);
            trunk.transform.localScale = variant % 2 == 0 ? Vector3.one : new Vector3(0.92f, 1.08f, 0.92f);
            trunk.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
            trunk.AddComponent<MeshRenderer>().sharedMaterial = matTrunk;

            CreateBranch(treeBody, "Branch_A", new Vector3(-0.08f, 2.05f, 0.04f), new Vector3(16f, 0f, 34f), new Vector3(0.42f, 0.42f, 0.42f), trunkMesh, matTrunk);
            CreateBranch(treeBody, "Branch_B", new Vector3(0.08f, 2.25f, -0.06f), new Vector3(-18f, 30f, -32f), new Vector3(0.36f, 0.38f, 0.36f), trunkMesh, matTrunk);

            (Vector3 pos, Vector3 scale, Vector3 rot, int meshIdx, Material mat)[] clusters = (variant % 2 == 0)
                ? new[]
                {
                    (new Vector3( 0.00f, 3.25f,  0.00f), new Vector3(1.18f, 0.86f, 1.12f), new Vector3( 5f,  15f, -4f), 0, matLeafMid),
                    (new Vector3(-0.68f, 2.95f,  0.34f), new Vector3(0.84f, 0.68f, 0.80f), new Vector3(-8f,  60f, 12f), 1, matLeafDeep),
                    (new Vector3( 0.64f, 3.05f, -0.28f), new Vector3(0.88f, 0.72f, 0.82f), new Vector3(10f, 130f, -8f), 2, matLeafSun),
                    (new Vector3( 0.14f, 3.82f,  0.14f), new Vector3(0.82f, 0.64f, 0.78f), new Vector3(-4f, 210f,  6f), 1, matLeafSun),
                    (new Vector3(-0.24f, 3.45f, -0.52f), new Vector3(0.76f, 0.60f, 0.74f), new Vector3( 6f, 290f,-10f), 2, matLeafOlive),
                    (new Vector3( 0.34f, 2.82f,  0.52f), new Vector3(0.70f, 0.56f, 0.68f), new Vector3(-9f,  95f,  5f), 0, matLeafDeep),
                }
                : new[]
                {
                    (new Vector3( 0.05f, 3.45f, -0.05f), new Vector3(1.06f, 0.92f, 1.02f), new Vector3(-6f,  42f,  5f), 1, matLeafOlive),
                    (new Vector3(-0.56f, 3.10f, -0.35f), new Vector3(0.82f, 0.68f, 0.78f), new Vector3(12f, 115f, -9f), 2, matLeafDeep),
                    (new Vector3( 0.62f, 3.18f,  0.30f), new Vector3(0.80f, 0.66f, 0.84f), new Vector3(-7f, 195f, 11f), 0, matLeafMid),
                    (new Vector3(-0.12f, 4.02f,  0.10f), new Vector3(0.76f, 0.68f, 0.72f), new Vector3( 4f, 260f, -6f), 0, matLeafSun),
                    (new Vector3( 0.25f, 3.62f, -0.48f), new Vector3(0.72f, 0.58f, 0.70f), new Vector3(-5f, 320f,  8f), 1, matLeafSun),
                };

            for (int c = 0; c < clusters.Length; c++)
            {
                var leaf = new GameObject($"CanopyFaceted_{c}");
                leaf.transform.SetParent(treeBody.transform, false);
                leaf.transform.localPosition = clusters[c].pos;
                leaf.transform.localRotation = Quaternion.Euler(clusters[c].rot);
                leaf.transform.localScale = clusters[c].scale;
                leaf.AddComponent<MeshFilter>().sharedMesh = canopyMeshes[clusters[c].meshIdx];
                leaf.AddComponent<MeshRenderer>().sharedMaterial = clusters[c].mat;
            }
        }

        private static void CreateBranch(GameObject parent, string name, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Mesh trunkMesh, Material mat)
        {
            var b = new GameObject(name);
            b.transform.SetParent(parent.transform, false);
            b.transform.localPosition = localPos;
            b.transform.localRotation = Quaternion.Euler(localEuler);
            b.transform.localScale = localScale;
            b.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
            b.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }

        public static void PlaceOrganicAsphaltPatch(GameObject parent, string name, Vector3 pos, Vector3 scale, float yaw)
        {
            Material matOrganicPatch = LoadSharedMaterial("Mat_C1_OrganicAsphaltPatch.mat");
            if (matOrganicPatch == null) return;

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            q.transform.SetParent(parent.transform, false);
            q.transform.position = new Vector3(pos.x, RoadTopY + 0.005f, pos.z);
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = scale;
            q.GetComponent<Renderer>().sharedMaterial = matOrganicPatch;
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
        }

        public static bool AlignLampLightAndBulb(
            GameObject parent,
            GameObject lampGo,
            float roadCenterX,
            string bulbName,
            string lightName,
            Material matBulbGlow,
            float maxIntensity,
            Color lampColor,
            float cullDistance = StreetLampProfile.DefaultCullDistance,
            float range = 15.5f)
        {
            if (lampGo == null) return false;

            // En Prop_PosteLuz local: la luminaria está en (0, 5.01, ±0.52) hacia el lado de la calzada (bajo la carcasa 4.99..5.26)
            Vector3 pNeg = lampGo.transform.TransformPoint(new Vector3(0f, 5.01f, -0.52f));
            Vector3 pPos = lampGo.transform.TransformPoint(new Vector3(0f, 5.01f, +0.52f));
            Vector3 headCenter = (Mathf.Abs(pNeg.x - roadCenterX) < Mathf.Abs(pPos.x - roadCenterX)) ? pNeg : pPos;

            CreateBox(parent, bulbName, headCenter, new Vector3(0.24f, 0.045f, 0.16f), matBulbGlow);

            var lgo = new GameObject(lightName);
            lgo.transform.SetParent(parent.transform, false);
            lgo.transform.position = headCenter + Vector3.down * 0.22f;

            var light = lgo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = lampColor;
            light.intensity = 0f;
            light.range = range;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var profile = lgo.AddComponent<StreetLampProfile>();
            profile.Configure(maxIntensity, lampColor, cullDistance);
            return true;
        }

        public static bool AlignLampLightAndBulb(
            GameObject parent,
            string lampObjName,
            float roadCenterX,
            string bulbName,
            string lightName,
            Material matBulbGlow,
            float maxIntensity,
            Color lampColor,
            float cullDistance = StreetLampProfile.DefaultCullDistance,
            float range = 15.5f)
        {
            return AlignLampLightAndBulb(parent, GameObject.Find(lampObjName), roadCenterX, bulbName, lightName, matBulbGlow, maxIntensity, lampColor, cullDistance, range);
        }

        public static GameObject SpawnBalanceLamp(
            GameObject parent,
            string lampName,
            Vector3 sidewalkPos,
            float yaw,
            float roadCenterX,
            string bulbName,
            string lightName,
            Material matBulbGlow,
            float maxIntensity,
            Color lampColor,
            float cullDistance = StreetLampProfile.DefaultCullDistance,
            float range = 15.5f)
        {
            var pfLamp = AssetDatabase.LoadAssetAtPath<GameObject>(LampPrefabPath);
            if (pfLamp == null) return null;

            var lampGo = (GameObject)PrefabUtility.InstantiatePrefab(pfLamp, parent.transform);
            lampGo.name = lampName;
            lampGo.transform.position = new Vector3(sidewalkPos.x, SidewalkTopY, sidewalkPos.z);
            lampGo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            AlignLampLightAndBulb(parent, lampGo, roadCenterX, bulbName, lightName, matBulbGlow, maxIntensity, lampColor, cullDistance, range);
            return lampGo;
        }

        public static bool AddSignBaseCollar(GameObject parent, string signName, Material matPostBase)
        {
            var sgo = GameObject.Find(signName);
            if (sgo == null) return false;

            var collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            collar.name = $"BaseCollar_{signName}";
            collar.transform.SetParent(parent.transform, false);
            collar.transform.position = new Vector3(sgo.transform.position.x, SidewalkTopY + 0.035f, sgo.transform.position.z);
            collar.transform.localScale = new Vector3(0.22f, 0.045f, 0.22f);
            collar.GetComponent<Renderer>().sharedMaterial = matPostBase;
            UnityEngine.Object.DestroyImmediate(collar.GetComponent<Collider>());
            return true;
        }

        public static void PlaceSewerGrate(GameObject parent, string name, Vector3 pos)
        {
            Material matGrate = LoadSharedMaterial("Mat_Croto_SewerGrate.mat");
            if (matGrate == null) return;
            CreateBox(parent, name, new Vector3(pos.x, RoadTopY + 0.008f, pos.z), new Vector3(0.55f, 0.016f, 0.95f), matGrate);
        }

        public static bool PlaceLampFlyer(GameObject parent, string name, string lampObjName, float faceNormalX, float heightAboveSidewalk, float tiltDeg)
        {
            var lampGo = GameObject.Find(lampObjName);
            Material matFlyer = LoadSharedMaterial("Mat_Croto_StreetFlyer.mat");
            if (lampGo == null || matFlyer == null) return false;

            // Calcular centro real del fuste en coordenadas mundo a partir de la base del MeshFilter
            Vector3 shaftCenter = lampGo.transform.position;
            var mf = lampGo.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var verts = mf.sharedMesh.vertices;
                float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
                bool found = false;
                for (int i = 0; i < verts.Length; i++)
                {
                    if (verts[i].y > 1.0f) continue;
                    Vector3 wp = mf.transform.TransformPoint(verts[i]);
                    if (wp.x < minX) minX = wp.x;
                    if (wp.x > maxX) maxX = wp.x;
                    if (wp.z < minZ) minZ = wp.z;
                    if (wp.z > maxZ) maxZ = wp.z;
                    found = true;
                }
                if (found)
                {
                    shaftCenter = new Vector3((minX + maxX) * 0.5f, SidewalkTopY, (minZ + maxZ) * 0.5f);
                }
            }

            var go = CreateBox(
                parent,
                name,
                new Vector3(shaftCenter.x + faceNormalX * 0.088f, SidewalkTopY + heightAboveSidewalk, shaftCenter.z),
                new Vector3(0.015f, 0.26f, 0.17f),
                matFlyer);
            go.transform.rotation = Quaternion.Euler(0f, 0f, tiltDeg);
            return true;
        }

        public static void PlaceUtilityBoxWithConduit(GameObject parent, string name, float facadeX, float normalX, float zPos, Material matBox, Material matConduit)
        {
            CreateBox(parent, name, new Vector3(facadeX + normalX * 0.10f, SidewalkTopY + 1.42f, zPos), new Vector3(0.18f, 0.56f, 0.42f), matBox);
            CreateBox(parent, name + "_ConduitDown", new Vector3(facadeX + normalX * 0.05f, SidewalkTopY + 0.60f, zPos), new Vector3(0.05f, 1.24f, 0.05f), matConduit);
            CreateBox(parent, name + "_ConduitUp", new Vector3(facadeX + normalX * 0.05f, SidewalkTopY + 2.32f, zPos), new Vector3(0.05f, 1.32f, 0.05f), matConduit);
        }

        public static void PlacePlanterWithBush(GameObject parent, string name, Vector3 groundPos, Material matPot, Material matSoil, Material matLeaf, int canopyIndex = 2)
        {
            Mesh[] canopies = LoadCanopyMeshes();
            CreateBox(parent, name + "_Box", new Vector3(groundPos.x, SidewalkTopY + 0.22f, groundPos.z), new Vector3(0.46f, 0.44f, 0.56f), matPot);
            CreateBox(parent, name + "_Soil", new Vector3(groundPos.x, SidewalkTopY + 0.42f, groundPos.z), new Vector3(0.38f, 0.06f, 0.48f), matSoil);
            if (canopies != null && canopies.Length > 0)
            {
                Mesh mesh = canopies[Mathf.Clamp(canopyIndex, 0, canopies.Length - 1)];
                if (mesh != null)
                {
                    var bush = new GameObject(name + "_Bush");
                    bush.transform.SetParent(parent.transform, false);
                    bush.transform.position = new Vector3(groundPos.x, SidewalkTopY + 0.66f, groundPos.z);
                    bush.transform.localScale = new Vector3(0.42f, 0.36f, 0.46f);
                    bush.AddComponent<MeshFilter>().sharedMesh = mesh;
                    bush.AddComponent<MeshRenderer>().sharedMaterial = matLeaf;
                }
            }
        }

        public static GameObject PlaceGroundedBox(GameObject parent, string name, Vector3 groundPos, Vector3 size, float yaw, Material mat)
        {
            var go = CreateBox(parent, name, new Vector3(groundPos.x, groundPos.y + size.y * 0.5f, groundPos.z), size, mat);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        public static GameObject SpawnTrashBin(GameObject parent, string name, Vector3 sidewalkPos, float yaw)
        {
            var pfTrash = AssetDatabase.LoadAssetAtPath<GameObject>(TrashPrefabPath);
            if (pfTrash == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pfTrash, parent.transform);
            go.name = name;
            go.transform.position = new Vector3(sidewalkPos.x, SidewalkTopY, sidewalkPos.z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        // =====================================================================
        // STATIC BATCHING & GUARDADO
        // =====================================================================
        public static int MarkBranchStatic(GameObject root)
        {
            if (root == null) return 0;
            StaticEditorFlags flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            var rends = root.GetComponentsInChildren<MeshRenderer>(true);
            int count = 0;
            for (int i = 0; i < rends.Length; i++)
            {
                var go = rends[i].gameObject;
                if (go.GetComponentInParent<TrafficLightIntersection>() != null) continue;
                if (go.GetComponentInParent<Rigidbody>() != null) continue;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                count++;
            }
            return count;
        }

        public static void ApplyMorningAtmosphereAndSave()
        {
            var tod = UnityEngine.Object.FindAnyObjectByType<TimeOfDaySystem>();
            if (tod != null)
            {
                var ensure = typeof(TimeOfDaySystem).GetMethod("EnsureClock", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                ensure?.Invoke(tod, null);
                tod.Clock?.SetTime(1, 10.5f);
                tod.ApplyCurrentAtmosphere();
            }

            EditorSettings.serializationMode = SerializationMode.ForceText;
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
