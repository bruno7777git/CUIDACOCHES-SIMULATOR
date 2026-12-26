#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Cuidacoches.EditorTools
{
    /// <summary>
    /// Organiza todos los edificios, torres y bloques de los 4 barrios dentro de las manzanas
    /// edificables de la red vial Hito 21 (Opción A v2), garantizando:
    /// - 0 edificios fuera del anillo perimetral
    /// - 0 edificios tapando avenidas, anillo, calles internas, rotonda o playa del Estadio
    /// - Cuadrante NO (Urbano) poblado y balanceado
    /// - Estadio rotado 90° en cuadrante SE entre la playa de parking y el anillo Este
    /// </summary>
    public static class Hito21CityLayoutOrganizer
    {
        private const string FillerRootName = "Hito21_Urbano_BlockFillers";

        private struct Slot
        {
            public Vector2 Center;
            public Vector2 Size;
            public bool Used;
            public Slot(float cx, float cz, float sx, float sz)
            {
                Center = new Vector2(cx, cz);
                Size = new Vector2(sx, sz);
                Used = false;
            }
        }

        [MenuItem("Cuidacoches/Fase 4/Organize Districts Into Hito 21 Blocks")]
        public static void OrganizeFromMenu()
        {
            Organize();
        }

        public static string Organize()
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.name != "Neighborhood_01")
                return "ABORT: La escena activa debe ser Neighborhood_01.";
            if (Application.isPlaying)
                return "ABORT: Salir de Play Mode primero.";

            var h21 = GameObject.Find("Hito21_RoadNetwork");
            if (h21 == null)
                return "ABORT: Falta Hito21_RoadNetwork.";

            // Recolectar bounds exactos de todas las calles/avenidas/rotonda/parking
            var roadBounds = CollectRoadBounds(h21);

            // 1. Ubicar el Estadio principal rotado 90° en SE (x=[74..94], z=[-25..49])
            PlaceStadiumClusterSE();

            // 2. Definir slots edificables garantizados dentro de cada cuadrante
            //    (todos verificados dentro de x=[-93..100], z=[-31..159] y lejos de calles)
            var urbanoSlots = BuildUrbanoSlots();      // NO: x=[-93..-6], z=[76..159]
            var ricosSlots = BuildRicosSlots();        // NE: x=[13..100], z=[76..159]
            var peligrosoSlots = BuildPeligrosoSlots();// SO: x=[-93..-6], z=[-31..52]
            var estadioSlots = BuildEstadioSlots();    // SE: x=[66..99], z=[-31..52] (alrededor del estadio)

            int relocated = 0;
            int deactivatedOversize = 0;

            string[] containers =
            {
                "WorldExpansion_Fase4",
                "Distrito_Urbano",
                "Distrito_Estadio",
                "Distrito_Peligroso",
                "Distrito_Ricos",
                "Districts_LifeAndBuildings3D",
                "Environment_Buildings3D",
                "Hito5_World",
                "Environment_Hito6"
            };

            foreach (var cname in containers)
            {
                var cgo = GameObject.Find(cname);
                if (cgo == null) continue;

                for (int i = 0; i < cgo.transform.childCount; i++)
                {
                    var ch = cgo.transform.GetChild(i);
                    if (!ch.gameObject.activeInHierarchy) continue;
                    string n = ch.name;

                    // Ignorar suelo maestro, estadio ya ubicado, NPCs, spawners, zonas lógicas y luces
                    if (n.Contains("Ground") || n.StartsWith("Estadio_Facade") || n.StartsWith("Estadio_Trim")
                        || n.StartsWith("Estadio_Tower") || n.Contains("Spawner") || n.Contains("StreetZone")
                        || n.Contains("NPC") || n.Contains("Defender") || n.Contains("Lider")
                        || n.Contains("Broker") || n.Contains("TrafficLight") || n.Contains("Radio"))
                        continue;

                    if (!TryGetBounds(ch, out Bounds b)) continue;
                    if (b.size.y < 0.75f && !n.Contains("Garden") && !n.Contains("Plaza")) continue;

                    bool oob = b.min.x < -94f || b.max.x > 100.5f || b.min.z < -32f || b.max.z > 160f;
                    bool hitsRoad = IntersectsAny(b, roadBounds);

                    // También mover objetos de Ricos/Peligroso/Estadio si quedaron en el cuadrante equivocado o OOB/road
                    if (!oob && !hitsRoad) continue;

                    List<Slot> targetList = ChooseQuadrantSlots(cname, n, urbanoSlots, ricosSlots, peligrosoSlots, estadioSlots);
                    if (TryClaimSlot(targetList, b.size.x, b.size.z, out Vector2 slotCenter))
                    {
                        Undo.RecordObject(ch, "Place building in Hito 21 block");
                        Vector3 delta = new Vector3(slotCenter.x - b.center.x, 0f, slotCenter.y - b.center.z);
                        ch.position += delta;
                        relocated++;
                    }
                    else if (TryClaimSlot(urbanoSlots, b.size.x, b.size.z, out slotCenter)
                             || TryClaimSlot(peligrosoSlots, b.size.x, b.size.z, out slotCenter)
                             || TryClaimSlot(ricosSlots, b.size.x, b.size.z, out slotCenter))
                    {
                        Undo.RecordObject(ch, "Place building in fallback Hito 21 block");
                        Vector3 delta = new Vector3(slotCenter.x - b.center.x, 0f, slotCenter.y - b.center.z);
                        ch.position += delta;
                        relocated++;
                    }
                    else
                    {
                        // Si era una plaza gigante vieja (ej. 46m) que no entra en ninguna manzana sin pisar calles
                        Undo.RecordObject(ch.gameObject, "Deactivate oversize legacy block");
                        ch.gameObject.SetActive(false);
                        deactivatedOversize++;
                    }
                }
            }

            // 3. Poblar los slots vacíos del cuadrante NO (Urbano) para que nunca quede vacío
            int fillersCreated = PopulateEmptyUrbanoSlots(urbanoSlots);

            // 4. Rebakear NavMesh
            string navMsg = BakeNavMesh();

            // 5. Auditoría final automática
            int finalOob = 0;
            int finalRoad = 0;
            foreach (var cname in containers)
            {
                var cgo = GameObject.Find(cname);
                if (cgo == null) continue;
                for (int i = 0; i < cgo.transform.childCount; i++)
                {
                    var ch = cgo.transform.GetChild(i);
                    if (!ch.gameObject.activeInHierarchy) continue;
                    string n = ch.name;
                    if (n.Contains("Ground") || n.Contains("Spawner") || n.Contains("StreetZone")
                        || n.Contains("NPC") || n.Contains("Defender") || n.Contains("Lider")
                        || n.Contains("Broker") || n.Contains("TrafficLight") || n.Contains("Radio"))
                        continue;
                    if (!TryGetBounds(ch, out Bounds b)) continue;
                    if (b.size.y < 0.8f && !n.Contains("Garden") && !n.Contains("Plaza")) continue;
                    if (b.min.x < -94.5f || b.max.x > 101f || b.min.z < -32.5f || b.max.z > 160.5f) finalOob++;
                    if (IntersectsAny(b, roadBounds)) finalRoad++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);

            return $"OK: relocated={relocated}, deactivatedOversize={deactivatedOversize}, urbanoFillers={fillersCreated}, finalOOB={finalOob}, finalRoadHits={finalRoad} | {navMsg}";
        }

        private static void PlaceStadiumClusterSE()
        {
            var exp = GameObject.Find("WorldExpansion_Fase4");
            if (exp == null) return;

            // Centro del estadio en SE: x=84, z=12 (largo 66m en Z => z=[-21..45], ancho 18m en X => x=[75..93])
            // Parking lot está en x=[20.5..62.5], Ring_East en x=[103..114] => 100% libre!
            var facade = exp.transform.Find("Estadio_Facade_Main");
            if (facade != null)
            {
                Undo.RecordObject(facade, "Place Estadio_Facade_Main");
                facade.position = new Vector3(84f, 8f, 12f);
                facade.rotation = Quaternion.Euler(0f, 90f, 0f);
                facade.localScale = new Vector3(66f, 16f, 18f);
            }

            var trim = exp.transform.Find("Estadio_Trim_Band");
            if (trim != null)
            {
                Undo.RecordObject(trim, "Place Estadio_Trim_Band");
                trim.position = new Vector3(74.8f, 13.5f, 12f);
                trim.rotation = Quaternion.Euler(0f, 90f, 0f);
                trim.localScale = new Vector3(66.4f, 2.2f, 0.8f);
            }

            PlaceTower(exp.transform, "Estadio_Tower_NW", "Estadio_Tower_NW_Light", new Vector3(75.5f, 14f, 44f));
            PlaceTower(exp.transform, "Estadio_Tower_NE", "Estadio_Tower_NE_Light", new Vector3(75.5f, 14f, -20f));
        }

        private static void PlaceTower(Transform parent, string towerName, string lightName, Vector3 basePos)
        {
            var t = parent.Find(towerName);
            if (t != null)
            {
                Undo.RecordObject(t, "Place stadium tower");
                t.position = basePos;
                t.rotation = Quaternion.identity;
            }
            var l = parent.Find(lightName);
            if (l != null)
            {
                Undo.RecordObject(l, "Place stadium light");
                l.position = new Vector3(basePos.x, 28.5f, basePos.z);
                l.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
        }

        private static List<Slot> BuildUrbanoSlots()
        {
            // NO cuadrante: 6 manzanas limpias (calles en x=-32.5, x=-66.5, z=116)
            var list = new List<Slot>();
            float[] xs = { -82.5f, -49.5f, -18.5f };
            float[] zs = { 148f, 131f, 100f, 84f };
            foreach (float x in xs)
                foreach (float z in zs)
                    list.Add(new Slot(x, z, 18f, 14f));
            return list;
        }

        private static List<Slot> BuildRicosSlots()
        {
            // NE cuadrante: 5 manzanas limpias (calles en x=41.5, x=77.5, z=116; VIP bay en x=[46..73], z=[138..154])
            var list = new List<Slot>();
            // NW block (x=13..36, z=122..159)
            list.Add(new Slot(24.5f, 149f, 18f, 15f));
            list.Add(new Slot(24.5f, 131f, 18f, 15f));
            // NE block (x=83..100, z=122..159)
            list.Add(new Slot(91.5f, 149f, 14f, 15f));
            list.Add(new Slot(91.5f, 131f, 14f, 15f));
            // South of VIP bay (x=47..72, z=122..135)
            list.Add(new Slot(59.5f, 128.5f, 20f, 11f));
            // SW block (x=13..36, z=76..110)
            list.Add(new Slot(24.5f, 101f, 18f, 14f));
            list.Add(new Slot(24.5f, 84f, 18f, 14f));
            // SC block (x=47..72, z=76..110)
            list.Add(new Slot(59.5f, 101f, 20f, 14f));
            list.Add(new Slot(59.5f, 84f, 20f, 14f));
            // SE block (x=83..100, z=76..110)
            list.Add(new Slot(91.5f, 101f, 14f, 14f));
            list.Add(new Slot(91.5f, 84f, 14f, 14f));
            return list;
        }

        private static List<Slot> BuildPeligrosoSlots()
        {
            // SO cuadrante: calles en x=-38.5, x=-70.5 (norte), x=-58.5 (sur), z=12
            var list = new List<Slot>();
            // NW block (x=-93..-76, z=18..52)
            list.Add(new Slot(-84.5f, 43f, 15f, 14f));
            list.Add(new Slot(-84.5f, 26f, 15f, 14f));
            // NC block (x=-65..-44, z=18..52)
            list.Add(new Slot(-54.5f, 43f, 18f, 14f));
            list.Add(new Slot(-54.5f, 26f, 18f, 14f));
            // NE block (x=-33..-12, z=18..48)
            list.Add(new Slot(-22.5f, 41f, 16f, 13f));
            list.Add(new Slot(-22.5f, 25f, 16f, 13f));
            // SW block (x=-93..-64, z=-31..6)
            list.Add(new Slot(-78.5f, -3f, 24f, 14f));
            list.Add(new Slot(-78.5f, -21f, 24f, 14f));
            // SE block (x=-33..-12, z=-31..6)
            list.Add(new Slot(-22.5f, -3f, 16f, 14f));
            list.Add(new Slot(-22.5f, -21f, 16f, 14f));
            return list;
        }

        private static List<Slot> BuildEstadioSlots()
        {
            // SE cuadrante: espacios libres alrededor del Estadio y el parking (norte/sur del estadio)
            var list = new List<Slot>();
            list.Add(new Slot(84f, 50f, 20f, 8f));
            list.Add(new Slot(84f, -27f, 20f, 9f));
            list.Add(new Slot(67f, 49f, 10f, 8f));
            list.Add(new Slot(67f, -26f, 10f, 9f));
            return list;
        }

        private static List<Slot> ChooseQuadrantSlots(
            string container,
            string name,
            List<Slot> urbano,
            List<Slot> ricos,
            List<Slot> peligroso,
            List<Slot> estadio)
        {
            string key = (container + "_" + name).ToLowerInvariant();
            if (key.Contains("ricos") || key.Contains("mansion") || key.Contains("cheto") || key.Contains("garita") || key.Contains("torre"))
                return ricos;
            if (key.Contains("estadio") || key.Contains("choripan") || key.Contains("galpon"))
                return estadio;
            if (key.Contains("peligroso") || key.Contains("monoblock") || key.Contains("casilla") || key.Contains("boliche") || key.Contains("garito") || key.Contains("reducidor"))
                return peligroso;
            return urbano;
        }

        private static bool TryClaimSlot(List<Slot> slots, float sizeX, float sizeZ, out Vector2 center)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Used) continue;
                if (sizeX <= slots[i].Size.x + 2.5f && sizeZ <= slots[i].Size.y + 2.5f)
                {
                    var s = slots[i];
                    s.Used = true;
                    slots[i] = s;
                    center = s.Center;
                    return true;
                }
            }
            center = Vector2.zero;
            return false;
        }

        private static int PopulateEmptyUrbanoSlots(List<Slot> urbanoSlots)
        {
            var old = GameObject.Find(FillerRootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var root = new GameObject(FillerRootName);
            Undo.RegisterCreatedObjectUndo(root, "Create Urbano block fillers");

            Color[] palette =
            {
                new Color(0.68f, 0.56f, 0.45f),
                new Color(0.55f, 0.62f, 0.68f),
                new Color(0.72f, 0.44f, 0.38f),
                new Color(0.60f, 0.64f, 0.54f)
            };

            Material[] mats = new Material[palette.Length];
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string matDir = "Assets/_Project/Art/Materials/Hito21";
            for (int m = 0; m < palette.Length; m++)
            {
                string path = $"{matDir}/Mat_H21_UrbanoBld_{m}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader) { name = $"Mat_H21_UrbanoBld_{m}" };
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", palette[m]);
                    else mat.color = palette[m];
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mats[m] = mat;
            }

            int created = 0;
            for (int i = 0; i < urbanoSlots.Count; i++)
            {
                if (urbanoSlots[i].Used) continue;
                var s = urbanoSlots[i];
                float h = 6.5f + (i % 3) * 2.5f;
                float w = Mathf.Min(13f, s.Size.x - 2f);
                float d = Mathf.Min(10.5f, s.Size.y - 2f);

                var bld = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bld.name = $"Urbano_BlockBld_{i:00}";
                bld.transform.SetParent(root.transform, false);
                bld.transform.position = new Vector3(s.Center.x, h * 0.5f, s.Center.y);
                bld.transform.localScale = new Vector3(w, h, d);
                bld.GetComponent<Renderer>().sharedMaterial = mats[i % mats.Length];
                created++;
            }

            return created;
        }

        private static List<Bounds> CollectRoadBounds(GameObject h21)
        {
            var roadBounds = new List<Bounds>();
            string[] roadGroups = { "01_Avenues_2Lane", "02_OuterRing_2Lane", "03_Neighborhood_LocalStreets", "04_CentralRoundabout_Plaza" };
            foreach (var gn in roadGroups)
            {
                var g = h21.transform.Find(gn);
                if (g == null) continue;
                for (int i = 0; i < g.childCount; i++)
                {
                    var r = g.GetChild(i).GetComponent<Renderer>();
                    if (r == null) continue;
                    var b = r.bounds;
                    b.Expand(new Vector3(0.8f, 20f, 0.8f));
                    roadBounds.Add(b);
                }
            }
            return roadBounds;
        }

        private static bool TryGetBounds(Transform t, out Bounds bounds)
        {
            var rends = t.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0)
            {
                bounds = default;
                return false;
            }
            bounds = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) bounds.Encapsulate(rends[i].bounds);
            return true;
        }

        private static bool IntersectsAny(Bounds b, List<Bounds> list)
        {
            for (int i = 0; i < list.Count; i++)
                if (b.Intersects(list[i])) return true;
            return false;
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
