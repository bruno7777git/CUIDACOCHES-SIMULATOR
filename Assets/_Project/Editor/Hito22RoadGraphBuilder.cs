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
    /// sobre la red vial Opción A v2 en Neighborhood_01.unity:
    /// - Rotonda central antihoraria (12 nodos circulares suaves)
    /// - 4 ramas de avenidas doble mano (carril derecho) con nodos de semáforo
    /// - Anillo perimetral exterior doble mano conectado en las 4 bocas cardinales
    /// - RoadTrafficManager configurado con Car_Compact, Car_Sedan y Car_SUV
    /// </summary>
    public static class Hito22RoadGraphBuilder
    {
        private const string RootName = "Hito22_RoadWaypointGraph";

        private static readonly Vector2 Center = new Vector2(3.5f, 64f);
        private const float HalfSpanX = 105f;
        private const float HalfSpanZ = 104f;
        private const float LaneOffset = 3.0f;       // Mano derecha en avenidas de 12 m
        private const float RingLaneOffset = 2.6f;   // Mano derecha en anillo de 11 m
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
                float angleDeg = i * 30f;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(
                    Center.x + Mathf.Cos(rad) * RoundaboutR,
                    0.05f,
                    Center.y + Mathf.Sin(rad) * RoundaboutR);
                rot[i] = CreateNode(grpRot, $"Rot_{i:00}", pos, 7.2f, false, true, null, allNodes);
            }
            for (int i = 0; i < 12; i++)
            {
                rot[i].AddNextNode(rot[(i + 1) % 12]);
            }

            // Puntos de entrada/salida en la rotonda (antihorario):
            // Oeste entra a rot[7] (210°), sale desde rot[5] (150°) hacia Oeste
            // Sur entra a rot[10] (300°), sale desde rot[8] (240°) hacia Sur
            // Este entra a rot[1] (30°), sale desde rot[11] (330°) hacia Este
            // Norte entra a rot[4] (120°), sale desde rot[2] (60°) hacia Norte

            float minX = Center.x - HalfSpanX;
            float maxX = Center.x + HalfSpanX;
            float minZ = Center.y - HalfSpanZ;
            float maxZ = Center.y + HalfSpanZ;

            // 2. AVENIDAS PRINCIPALES (4 ramas, ida y vuelta mano derecha)
            var grpAv = CreateGroup(root, "02_Avenues_2Lane");

            // --- Rama OESTE ---
            // Inbound (hacia Este, carril sur z = Center.y - LaneOffset)
            var avW_In = BuildChain(grpAv, "AvW_In", new Vector3[]
            {
                new Vector3(minX + 12f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 62f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 36f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x - 23.5f, 0.05f, Center.y - LaneOffset) // StopLine Oeste
            }, 9.5f, allNodes);
            avW_In[avW_In.Length - 1].Configure("AvW_In_Stop", 8.0f, true, false, lightSW);
            avW_In[avW_In.Length - 1].AddNextNode(rot[7]);

            // Outbound (hacia Oeste, carril norte z = Center.y + LaneOffset)
            var avW_Out = BuildChain(grpAv, "AvW_Out", new Vector3[]
            {
                new Vector3(Center.x - 24f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x - 58f, 0.05f, Center.y + LaneOffset),
                new Vector3(minX + 12f, 0.05f, Center.y + LaneOffset)
            }, 9.5f, allNodes);
            rot[5].AddNextNode(avW_Out[0]);

            // --- Rama ESTE ---
            // Inbound (hacia Oeste, carril norte z = Center.y + LaneOffset)
            var avE_In = BuildChain(grpAv, "AvE_In", new Vector3[]
            {
                new Vector3(maxX - 12f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 62f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 36f, 0.05f, Center.y + LaneOffset),
                new Vector3(Center.x + 23.5f, 0.05f, Center.y + LaneOffset) // StopLine Este
            }, 9.5f, allNodes);
            avE_In[avE_In.Length - 1].Configure("AvE_In_Stop", 8.0f, true, false, lightNE);
            avE_In[avE_In.Length - 1].AddNextNode(rot[1]);

            // Outbound (hacia Este, carril sur z = Center.y - LaneOffset)
            var avE_Out = BuildChain(grpAv, "AvE_Out", new Vector3[]
            {
                new Vector3(Center.x + 24f, 0.05f, Center.y - LaneOffset),
                new Vector3(Center.x + 58f, 0.05f, Center.y - LaneOffset),
                new Vector3(maxX - 12f, 0.05f, Center.y - LaneOffset)
            }, 9.5f, allNodes);
            rot[11].AddNextNode(avE_Out[0]);

            // --- Rama SUR ---
            // Inbound (hacia Norte, carril este x = Center.x + LaneOffset)
            var avS_In = BuildChain(grpAv, "AvS_In", new Vector3[]
            {
                new Vector3(Center.x + LaneOffset, 0.05f, minZ + 12f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 60f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 34f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y - 23.5f) // StopLine Sur
            }, 9.5f, allNodes);
            avS_In[avS_In.Length - 1].Configure("AvS_In_Stop", 8.0f, true, false, lightSE);
            avS_In[avS_In.Length - 1].AddNextNode(rot[10]);

            // Outbound (hacia Sur, carril oeste x = Center.x - LaneOffset)
            var avS_Out = BuildChain(grpAv, "AvS_Out", new Vector3[]
            {
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y - 24f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y - 58f),
                new Vector3(Center.x - LaneOffset, 0.05f, minZ + 12f)
            }, 9.5f, allNodes);
            rot[8].AddNextNode(avS_Out[0]);

            // --- Rama NORTE ---
            // Inbound (hacia Sur, carril oeste x = Center.x - LaneOffset)
            var avN_In = BuildChain(grpAv, "AvN_In", new Vector3[]
            {
                new Vector3(Center.x - LaneOffset, 0.05f, maxZ - 12f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 60f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 34f),
                new Vector3(Center.x - LaneOffset, 0.05f, Center.y + 23.5f) // StopLine Norte
            }, 9.5f, allNodes);
            avN_In[avN_In.Length - 1].Configure("AvN_In_Stop", 8.0f, true, false, lightNW);
            avN_In[avN_In.Length - 1].AddNextNode(rot[4]);

            // Outbound (hacia Norte, carril este x = Center.x + LaneOffset)
            var avN_Out = BuildChain(grpAv, "AvN_Out", new Vector3[]
            {
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y + 24f),
                new Vector3(Center.x + LaneOffset, 0.05f, Center.y + 58f),
                new Vector3(Center.x + LaneOffset, 0.05f, maxZ - 12f)
            }, 9.5f, allNodes);
            rot[2].AddNextNode(avN_Out[0]);

            // 3. ANILLO PERIMETRAL EXTERIOR (2 carriles: bucle exterior horario + bucle interior antihorario)
            var grpRing = CreateGroup(root, "03_OuterRing_2Lane");

            // Bucle horario (carril derecho exterior): Norte va Este, Este va Sur, Sur va Oeste, Oeste va Norte
            float oMinX = minX - RingLaneOffset;
            float oMaxX = maxX + RingLaneOffset;
            float oMinZ = minZ - RingLaneOffset;
            float oMaxZ = maxZ + RingLaneOffset;

            var ringCW = BuildChain(grpRing, "RingCW", new Vector3[]
            {
                new Vector3(oMinX + 6f, 0.05f, oMaxZ),              // 0 NW
                new Vector3(Center.x - 50f, 0.05f, oMaxZ),          // 1
                new Vector3(Center.x - LaneOffset, 0.05f, oMaxZ),   // 2 N junction
                new Vector3(Center.x + 50f, 0.05f, oMaxZ),          // 3
                new Vector3(oMaxX - 6f, 0.05f, oMaxZ),              // 4 NE
                new Vector3(oMaxX, 0.05f, oMaxZ - 6f),              // 5 NE turn
                new Vector3(oMaxX, 0.05f, Center.y + 50f),          // 6
                new Vector3(oMaxX, 0.05f, Center.y + LaneOffset),   // 7 E junction
                new Vector3(oMaxX, 0.05f, Center.y - 50f),          // 8
                new Vector3(oMaxX, 0.05f, oMinZ + 6f),              // 9 SE
                new Vector3(oMaxX - 6f, 0.05f, oMinZ),              // 10 SE turn
                new Vector3(Center.x + 50f, 0.05f, oMinZ),          // 11
                new Vector3(Center.x + LaneOffset, 0.05f, oMinZ),   // 12 S junction
                new Vector3(Center.x - 50f, 0.05f, oMinZ),          // 13
                new Vector3(oMinX + 6f, 0.05f, oMinZ),              // 14 SW
                new Vector3(oMinX, 0.05f, oMinZ + 6f),              // 15 SW turn
                new Vector3(oMinX, 0.05f, Center.y - 50f),          // 16
                new Vector3(oMinX, 0.05f, Center.y - LaneOffset),   // 17 W junction
                new Vector3(oMinX, 0.05f, Center.y + 50f),          // 18
                new Vector3(oMinX, 0.05f, oMaxZ - 6f)               // 19 NW turn
            }, 10.0f, allNodes);
            ringCW[ringCW.Length - 1].AddNextNode(ringCW[0]);

            // Conectar salidas de las 4 avenidas al Anillo y entradas desde el Anillo a las 4 avenidas
            ringCW[2].AddNextNode(avN_In[0]);
            ringCW[7].AddNextNode(avE_In[0]);
            ringCW[12].AddNextNode(avS_In[0]);
            ringCW[17].AddNextNode(avW_In[0]);

            avN_Out[avN_Out.Length - 1].AddNextNode(ringCW[3]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCW[8]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCW[13]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCW[18]);

            // Bucle antihorario (carril interior): Norte va Oeste, Oeste va Sur, Sur va Este, Este va Norte
            float iMinX = minX + RingLaneOffset;
            float iMaxX = maxX - RingLaneOffset;
            float iMinZ = minZ + RingLaneOffset;
            float iMaxZ = maxZ - RingLaneOffset;

            var ringCCW = BuildChain(grpRing, "RingCCW", new Vector3[]
            {
                new Vector3(iMaxX - 6f, 0.05f, iMaxZ),              // 0 NE
                new Vector3(Center.x + 50f, 0.05f, iMaxZ),          // 1
                new Vector3(Center.x - LaneOffset, 0.05f, iMaxZ),   // 2 N junction
                new Vector3(Center.x - 50f, 0.05f, iMaxZ),          // 3
                new Vector3(iMinX + 6f, 0.05f, iMaxZ),              // 4 NW
                new Vector3(iMinX, 0.05f, iMaxZ - 6f),              // 5 NW turn
                new Vector3(iMinX, 0.05f, Center.y + 50f),          // 6
                new Vector3(iMinX, 0.05f, Center.y - LaneOffset),   // 7 W junction
                new Vector3(iMinX, 0.05f, Center.y - 50f),          // 8
                new Vector3(iMinX, 0.05f, iMinZ + 6f),              // 9 SW
                new Vector3(iMinX + 6f, 0.05f, iMinZ),              // 10 SW turn
                new Vector3(Center.x - 50f, 0.05f, iMinZ),          // 11
                new Vector3(Center.x + LaneOffset, 0.05f, iMinZ),   // 12 S junction
                new Vector3(Center.x + 50f, 0.05f, iMinZ),          // 13
                new Vector3(iMaxX - 6f, 0.05f, iMinZ),              // 14 SE
                new Vector3(iMaxX, 0.05f, iMinZ + 6f),              // 15 SE turn
                new Vector3(iMaxX, 0.05f, Center.y - 50f),          // 16
                new Vector3(iMaxX, 0.05f, Center.y + LaneOffset),   // 17 E junction
                new Vector3(iMaxX, 0.05f, Center.y + 50f),          // 18
                new Vector3(iMaxX, 0.05f, iMaxZ - 6f)               // 19 NE turn
            }, 10.0f, allNodes);
            ringCCW[ringCCW.Length - 1].AddNextNode(ringCCW[0]);

            ringCCW[2].AddNextNode(avN_In[0]);
            ringCCW[7].AddNextNode(avW_In[0]);
            ringCCW[12].AddNextNode(avS_In[0]);
            ringCCW[17].AddNextNode(avE_In[0]);

            avN_Out[avN_Out.Length - 1].AddNextNode(ringCCW[3]);
            avW_Out[avW_Out.Length - 1].AddNextNode(ringCCW[8]);
            avS_Out[avS_Out.Length - 1].AddNextNode(ringCCW[13]);
            avE_Out[avE_Out.Length - 1].AddNextNode(ringCCW[18]);

            // 4. Configurar RoadTrafficManager con prefabs reales de autos
            var manager = root.AddComponent<RoadTrafficManager>();
            var prefabs = new List<GameObject>();
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_Compact.prefab");
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_Sedan.prefab");
            AddPrefabIfExists(prefabs, "Assets/_Project/Prefabs/Vehicles/Car_SUV.prefab");
            manager.Configure(prefabs.ToArray(), allNodes, 16);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            return $"OK: {RootName} construido con {allNodes.Count} nodos (rotonda + cruz + anillo 2 manos) y {prefabs.Count} prefabs de autos (target=16).";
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
