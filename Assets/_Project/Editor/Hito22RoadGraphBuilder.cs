#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Genera el mapa de navegación vial completo (Hito22_RoadWaypointGraph)
    /// estrictamente sobre el asfalto de la red vial Opción A v2 en Neighborhood_01.unity:
    /// - Mano derecha real en todas las avenidas (offset = 2.40 m, dejando el borde de 4.85 m libre para autos estacionados)
    /// - Rotonda central antihoraria (12 nodos circulares a radio 13.5 m)
    /// - 4 uniones en T sobre el anillo exterior SIN ningún atajo diagonal por manzanas
    /// - Semáforos vinculados a las 4 líneas de detención de la rotonda
    /// - RoadTrafficManager configurado con 18 autos circulando fluidamente
    /// </summary>
    public static class Hito22RoadGraphBuilder
    {
        private const string RootName = "Hito22_RoadWaypointGraph";

        private static readonly Vector2 Center = new Vector2(3.5f, 64f);
        private const float HalfSpanX = 105f;
        private const float HalfSpanZ = 104f;
        private const float LaneOffset = 2.40f;      // Mano derecha en avenidas de 12 m (estacionados van a 4.85 m)
        private const float RingLaneOffset = 2.40f;  // Mano derecha en anillo exterior de 11 m
        private const float RoundaboutR = 13.5f;     // Radio de circulación en la rotonda

        [MenuItem("Cuidacoches/Fase 4/Build Hito 22 Road Navigation Graph")]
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

            var existing = GameObject.Find(RootName);
            if (existing != null) Undo.DestroyObjectImmediate(existing);

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Hito 22 Road Navigation Graph");

            var allNodes = new List<RoadWaypointNode>();

            // Desactivar el spawner de tráfico heredado de TrafficLightIntersection_Corner que metía autos en el pasto de la rotonda
            var legacyCorner = GameObject.Find("TrafficLightIntersection_Corner");
            if (legacyCorner != null)
            {
                var legacyTl = legacyCorner.GetComponent<TrafficLightIntersection>();
                if (legacyTl != null)
                {
                    var so = new SerializedObject(legacyTl);
                    var prefabsProp = so.FindProperty("trafficCarPrefabs");
                    if (prefabsProp != null)
                    {
                        prefabsProp.ClearArray();
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // Buscar los 4 semáforos de la rotonda
            var lightNW = FindLight("TrafficLight_Roundabout_NW");
            var lightNE = FindLight("TrafficLight_Roundabout_NE");
            var lightSW = FindLight("TrafficLight_Roundabout_SW");
            var lightSE = FindLight("TrafficLight_Roundabout_SE");

            // 1. ROTONDA CENTRAL (12 nodos en sentido ANTIHORARIO: 0° = Este, 90° = Norte, 180° = Oeste, 270° = Sur)
            var grpRot = CreateGroup(root, "01_Roundabout_CCW");
            var rot = new RoadWaypointNode[12];
            for (int i = 0; i < 12; i++)
            {
                float rad = (i * 30f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(
                    Center.x + Mathf.Cos(rad) * RoundaboutR,
                    0.05f,
                    Center.y + Mathf.Sin(rad) * RoundaboutR);
                rot[i] = CreateNode(grpRot, $"Rot_{i:00}", pos, 6.8f, false, true, null, allNodes);
            }
            for (int i = 0; i < 12; i++)
            {
                rot[i].AddNextNode(rot[(i + 1) % 12]);
            }

            float minX = Center.x - HalfSpanX; // -101.5
            float maxX = Center.x + HalfSpanX; // 108.5
            float minZ = Center.y - HalfSpanZ; // -40.0
            float maxZ = Center.y + HalfSpanZ; // 168.0

            float oMinX = minX - RingLaneOffset; // -103.9
            float oMaxX = maxX + RingLaneOffset; // 110.9
            float oMinZ = minZ - RingLaneOffset; // -42.4
            float oMaxZ = maxZ + RingLaneOffset; // 170.4

            float iMinX = minX + RingLaneOffset; // -99.1
            float iMaxX = maxX - RingLaneOffset; // 106.1
            float iMinZ = minZ + RingLaneOffset; // -37.6
            float iMaxZ = maxZ - RingLaneOffset; // 165.6

            // 2. AVENIDAS PRINCIPALES (4 ramas, mano derecha estricta en offset = 2.40 m)
            var grpAv = CreateGroup(root, "02_Avenues_2Lane");

            // --- Rama OESTE (z_in = 61.60 hacia Este, z_out = 66.40 hacia Oeste) ---
            var avW_In = BuildChain(grpAv, "AvW_In", new Vector3[]
            {
                new Vector3(minX + 10.5f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 72f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 46f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 23.5f, 0.05f, Center.y - LaneOffset)
            }, 9.0f, allNodes);
            avW_In[avW_In.Length - 1].Configure("AvW_In_Stop", 7.5f, true, false, lightSW);
            avW_In[avW_In.Length - 1].AddNextNode(rot[7]);

            var avW_Out = BuildChain(grpAv, "AvW_Out", new Vector3[]
            {
                new Vector3(Center.x - 22f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x - 52f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x - 82f, 0.05f, Center.y + LaneOffset),
                new Vector3(iMinX, 0.05f, Center.y + LaneOffset) // Exactamente sobre el anillo Oeste
            }, 9.0f, allNodes);
            rot[5].AddNextNode(avW_Out[0]);

            // --- Rama ESTE (z_in = 66.40 hacia Oeste, z_out = 61.60 hacia Este) ---
            var avE_In = BuildChain(grpAv, "AvE_In", new Vector3[]
            {
                new Vector3(maxX - 10.5f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 72f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 46f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 23.5f, 0.05f, Center.y + LaneOffset)
            }, 9.0f, allNodes);
            avE_In[avE_In.Length - 1].Configure("AvE_In_Stop", 7.5f, true, false, lightNE);
            avE_In[avE_In.Length - 1].AddNextNode(rot[1]);

            var avE_Out = BuildChain(grpAv, "AvE_Out", new Vector3[]
            {
                new Vector3(Center.x + 22f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x + 52f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x + 82f, 0.05f, Center.y - LaneOffset),
                new Vector3(iMaxX, 0.05f, Center.y - LaneOffset) // Exactamente sobre el anillo Este
            }, 9.0f, allNodes);
            rot[11].AddNextNode(avE_Out[0]);

            // --- Rama SUR (x_in = 5.90 hacia Norte, x_out = 1.10 hacia Sur) ---
            var avS_In = BuildChain(grpAv, "AvS_In", new Vector3[]
            {
                new Vector3(Center.x + LaneOffset, 0.05f, minZ + 10.5f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 72f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 46f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 23.5f)
            }, 9.0f, allNodes);
            avS_In[avS_In.Length - 1].Configure("AvS_In_Stop", 7.5f, true, false, lightSE);
            avS_In[avS_In.Length - 1].AddNextNode(rot[10]);

            var avS_Out = BuildChain(grpAv, "AvS_Out", new Vector3[]
            {
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y - 22f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y - 52f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y - 82f),
                new Vector3(Center.x - LaneOffset, 0.05f, iMinZ) // Exactamente sobre el anillo Sur
            }, 9.0f, allNodes);
            rot[8].AddNextNode(avS_Out[0]);

            // --- Rama NORTE (x_in = 1.10 hacia Sur, x_out = 5.90 hacia Norte) ---
            var avN_In = BuildChain(grpAv, "AvN_In", new Vector3[]
            {
                new Vector3(Center.x - LaneOffset, 0.05f, maxZ - 10.5f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 72f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 46f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 23.5f)
            }, 9.0f, allNodes);
            avN_In[avN_In.Length - 1].Configure("AvN_In_Stop", 7.5f, true, false, lightNW);
            avN_In[avN_In.Length - 1].AddNextNode(rot[4]);

            var avN_Out = BuildChain(grpAv, "AvN_Out", new Vector3[]
            {
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y + 22f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y + 52f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y + 82f),
                new Vector3(Center.x + LaneOffset, 0.05f, iMaxZ) // Exactamente sobre el anillo Norte
            }, 9.0f, allNodes);
            rot[2].AddNextNode(avN_Out[0]);

            // 3. ANILLO PERIMETRAL EXTERIOR (2 manos con nodos exactos en cada boca en T — 0 diagonales!)
            var grpRing = CreateGroup(root, "03_OuterRing_2Lane");

            // Bucle HORARIO (carril exterior): Norte->Este, Este->Sur, Sur->Oeste, Oeste->Norte
            var ringCW = BuildChain(grpRing, "RingCW", new Vector3[]
            {
                new Vector3(oMinX + 6f, 0.05f, oMaxZ),               // 0 NW
                new Vector3(Center.x - 52f, 0.05f, oMaxZ),           // 1
                new Vector3(Center.x - LaneOffset, 0.05f, oMaxZ),    // 2 N-T entrada avN_In
                new Vector3(Center.x + 10f, 0.05f, oMaxZ),           // 3 N-T salida avN_Out -> Este
                new Vector3(Center.x + 56f, 0.05f, oMaxZ),           // 4
                new Vector3(oMaxX - 6f, 0.05f, oMaxZ),               // 5 NE
                new Vector3(oMaxX, 0.05f, oMaxZ - 6f),               // 6 NE giro
                new Vector3(oMaxX, 0.05f, Center.y + 52f),           // 7
                new Vector3(oMaxX, 0.05f, Center.y + LaneOffset),    // 8 E-T entrada avE_In
                new Vector3(oMaxX, 0.05f, Center.y - 10f),           // 9 E-T salida avE_Out -> Sur
                new Vector3(oMaxX, 0.05f, Center.y - 56f),           // 10
                new Vector3(oMaxX, 0.05f, oMinZ + 6f),               // 11 SE
                new Vector3(oMaxX - 6f, 0.05f, oMinZ),               // 12 SE giro
                new Vector3(Center.x + 52f, 0.05f, oMinZ),           // 13
                new Vector3(Center.x + LaneOffset, 0.05f, oMinZ),    // 14 S-T entrada avS_In
                new Vector3(Center.x - 10f, 0.05f, oMinZ),           // 15 S-T salida avS_Out -> Oeste
                new Vector3(Center.x - 56f, 0.05f, oMinZ),           // 16
                new Vector3(oMinX + 6f, 0.05f, oMinZ),               // 17 SW
                new Vector3(oMinX, 0.05f, oMinZ + 6f),               // 18 SW giro
                new Vector3(oMinX, 0.05f, Center.y - 52f),           // 19
                new Vector3(oMinX, 0.05f, Center.y - LaneOffset),    // 20 W-T entrada avW_In
                new Vector3(oMinX, 0.05f, Center.y + 10f),           // 21 W-T salida avW_Out -> Norte
                new Vector3(oMinX, 0.05f, Center.y + 56f),           // 22
                new Vector3(oMinX, 0.05f, oMaxZ - 6f)                // 23 NW giro
            }, 9.5f, allNodes);
            ringCW[ringCW.Length - 1].AddNextNode(ringCW[0]);

            // Entradas desde RingCW a las 4 avenidas (giro limpio de 90° a la derecha)
            ringCW[2].AddNextNode(avN_In[0]);
            ringCW[8].AddNextNode(avE_In[0]);
            ringCW[14].AddNextNode(avS_In[0]);
            ringCW[20].AddNextNode(avW_In[0]);

            // Salidas desde las 4 avenidas hacia RingCW (nodos a solo ~8 m en el cruce exacto!)
            avN_Out[avN_Out.Length - 1].AddNextNode(ringCW[3]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCW[9]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCW[15]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCW[21]);

            // Bucle ANTIHORARIO (carril interior): Norte->Oeste, Oeste->Sur, Sur->Este, Este->Norte
            var ringCCW = BuildChain(grpRing, "RingCCW", new Vector3[]
            {
                new Vector3(iMaxX - 6f, 0.05f, iMaxZ),               // 0 NE
                new Vector3(Center.x + 52f, 0.05f, iMaxZ),           // 1
                new Vector3(Center.x - LaneOffset, 0.05f, iMaxZ),    // 2 N-T entrada avN_In
                new Vector3(Center.x - 10f, 0.05f, iMaxZ),           // 3 N-T salida avN_Out -> Oeste
                new Vector3(Center.x - 56f, 0.05f, iMaxZ),           // 4
                new Vector3(iMinX + 6f, 0.05f, iMaxZ),               // 5 NW
                new Vector3(iMinX, 0.05f, iMaxZ - 6f),               // 6 NW giro
                new Vector3(iMinX, 0.05f, Center.y + 52f),           // 7
                new Vector3(iMinX, 0.05f, Center.y - LaneOffset),    // 8 W-T entrada avW_In
                new Vector3(iMinX, 0.05f, Center.y - 10f),           // 9 W-T salida avW_Out -> Sur
                new Vector3(iMinX, 0.05f, Center.y - 56f),           // 10
                new Vector3(iMinX, 0.05f, iMinZ + 6f),               // 11 SW
                new Vector3(iMinX + 6f, 0.05f, iMinZ),               // 12 SW giro
                new Vector3(Center.x - 52f, 0.05f, iMinZ),           // 13
                new Vector3(Center.x + LaneOffset, 0.05f, iMinZ),    // 14 S-T entrada avS_In
                new Vector3(Center.x + 10f, 0.05f, iMinZ),           // 15 S-T salida avS_Out -> Este
                new Vector3(Center.x + 56f, 0.05f, iMinZ),           // 16
                new Vector3(iMaxX - 6f, 0.05f, iMinZ),               // 17 SE
                new Vector3(iMaxX, 0.05f, iMinZ + 6f),               // 18 SE giro
                new Vector3(iMaxX, 0.05f, Center.y - 52f),           // 19
                new Vector3(iMaxX, 0.05f, Center.y + LaneOffset),    // 20 E-T entrada avE_In
                new Vector3(iMaxX, 0.05f, Center.y + 10f),           // 21 E-T salida avE_Out -> Norte
                new Vector3(iMaxX, 0.05f, Center.y + 56f),           // 22
                new Vector3(iMaxX, 0.05f, iMaxZ - 6f)                // 23 NE giro
            }, 9.5f, allNodes);
            ringCCW[ringCCW.Length - 1].AddNextNode(ringCCW[0]);

            // Entradas desde RingCCW a las 4 avenidas
            ringCCW[2].AddNextNode(avN_In[0]);
            ringCCW[8].AddNextNode(avW_In[0]);
            ringCCW[14].AddNextNode(avS_In[0]);
            ringCCW[20].AddNextNode(avE_In[0]);

            // Salidas desde las 4 avenidas hacia RingCCW (nodos a solo ~8 m en el cruce exacto!)
            avN_Out[avN_Out.Length - 1].AddNextNode(ringCCW[3]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCCW[9]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCCW[15]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCCW[21]);

            // 4. Configurar RoadTrafficManager con prefabs reales de autos
            var manager = root.AddComponent<RoadTrafficManager>();
            var prefabs = new List<GameObject>();
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_Compact.prefab");
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_Sedan.prefab");
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_SUV.prefab");
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_Fiorino.prefab");
            manager.Configure(prefabs.ToArray(), allNodes, 18);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return $"OK: {RootName} reconstruido con {allNodes.Count} nodos (0 diagonales, mano derecha a 2.40 m, target=18 autos).";
        }

        private static RoadWaypointNode[] BuildChain(GameObject parent, string prefix, Vector3[] points, float speed, List<RoadWaypointNode> allNodes)
        {
            var chain = new RoadWaypointNode[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                chain[i] = CreateNode(parent, $"{prefix}_{i:00}", points[i], speed, false, false, null, allNodes);
                if (i > 0) chain[i - 1].AddNextNode(chain[i]);
            }
            return chain;
        }

        private static RoadWaypointNode CreateNode(
            GameObject parent,
            string name,
            Vector3 pos,
            float speed,
            bool isStopLine,
            bool isRoundabout,
            TrafficLightIntersection light,
            List<RoadWaypointNode> allNodes)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.transform.position = pos;
            var node = go.AddComponent<RoadWaypointNode>();
            node.Configure(name, speed, isStopLine, isRoundabout, light);
            allNodes.Add(node);
            return node;
        }

        private static GameObject CreateGroup(GameObject parent, string name)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent.transform, false);
            return g;
        }

        private static TrafficLightIntersection FindLight(string name)
        {
            var go = GameObject.Find("Hito21_RoadNetwork/07_TrafficLights/" + name);
            return go != null ? go.GetComponent<TrafficLightIntersection>() : null;
        }

        private static void AddPrefabIfExists(List<GameObject> list, string path)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (pf != null) list.Add(pf);
        }
    }
}
#endif
