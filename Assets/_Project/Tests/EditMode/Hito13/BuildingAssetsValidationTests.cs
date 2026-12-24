using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Cuidacoches.Tests.EditMode.Hito13
{
    public class BuildingAssetsValidationTests
    {
        private static readonly string[] ExpectedPrefabs =
        {
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_AlmacenMalaFama.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_CafeteriaUrbana.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_Comisaria.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_FeriaPuesto.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_ContactoEsquina.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_DeptoUrbano_A.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_DeptoUrbano_B.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_DeptoUrbano_C.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_LocalComercial_A.prefab",
            "Assets/_Project/Prefabs/Buildings/Urbano/Bld_LocalComercial_B.prefab",
            "Assets/_Project/Prefabs/Buildings/Estadio/Bld_EstadioFachada.prefab",
            "Assets/_Project/Prefabs/Buildings/Estadio/Bld_PuestoChoripan.prefab",
            "Assets/_Project/Prefabs/Buildings/Estadio/Bld_GalponEstadio.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_BolicheNocturno_A.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_BolicheNocturno_B.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_KioscoReducidor.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_GaritoClandestino.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_CasaDeteriorada_A.prefab",
            "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_CasaDeteriorada_B.prefab",
            "Assets/_Project/Prefabs/Buildings/Ricos/Bld_Mansion_A.prefab",
            "Assets/_Project/Prefabs/Buildings/Ricos/Bld_Mansion_B.prefab",
            "Assets/_Project/Prefabs/Buildings/Ricos/Bld_CafeCheto.prefab",
            "Assets/_Project/Prefabs/Buildings/Ricos/Bld_TorreResidencial.prefab",
            "Assets/_Project/Prefabs/Buildings/Ricos/Bld_GaritaSeguridad.prefab",
            "Assets/_Project/Prefabs/Buildings/Props/Prop_BancoParque.prefab",
            "Assets/_Project/Prefabs/Buildings/Props/Prop_TachoBasura.prefab",
            "Assets/_Project/Prefabs/Buildings/Props/Prop_PosteLuz.prefab",
            "Assets/_Project/Prefabs/Buildings/Props/Prop_ParadaColectivo.prefab",
        };

        [Test]
        public void AllBuildingPrefabs_ExistAndMeetTriangleBudgetAndNoMeshColliders()
        {
            foreach (string path in ExpectedPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing building prefab: {path}");

                var meshColliders = prefab.GetComponentsInChildren<MeshCollider>(true);
                Assert.AreEqual(0, meshColliders.Length, $"Prefab {path} must not contain MeshColliders.");

                var filters = prefab.GetComponentsInChildren<MeshFilter>(true);
                Assert.Greater(filters.Length, 0, $"Prefab {path} has no MeshFilter.");

                int totalTris = 0;
                foreach (var mf in filters)
                {
                    Assert.IsNotNull(mf.sharedMesh, $"Null mesh on {path}");
                    totalTris += mf.sharedMesh.triangles.Length / 3;
                }

                int maxTris = path.Contains("Bld_EstadioFachada") ? 4500 : 2500;
                Assert.LessOrEqual(totalTris, maxTris, $"Prefab {path} exceeds tri budget: {totalTris} > {maxTris}");
                Assert.Greater(totalTris, 10, $"Prefab {path} mesh looks empty ({totalTris} tris)");
            }
        }

        [Test]
        public void AllBuildingPrefabs_PivotAtGroundAndRealisticScale()
        {
            foreach (string path in ExpectedPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing prefab: {path}");

                var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                try
                {
                    var renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.Greater(renderers.Length, 0, $"No MeshRenderer in {path}");

                    Bounds combined = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                    {
                        combined.Encapsulate(renderers[i].bounds);
                    }

                    Assert.That(combined.min.y, Is.InRange(-0.12f, 0.12f), $"Prefab {path} pivot not at ground Y=0 (min.y={combined.min.y:F3})");
                    float minHeight = path.Contains("/Props/") ? 0.7f : 2.5f;
                    Assert.That(combined.size.y, Is.InRange(minHeight, 24.0f), $"Prefab {path} unrealistic height: {combined.size.y:F2}m");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        [Test]
        public void AllBuildingPrefabs_HaveValidUrpMaterials()
        {
            foreach (string path in ExpectedPrefabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(prefab, $"Missing prefab: {path}");

                var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
                Assert.Greater(renderers.Length, 0, $"No MeshRenderer in {path}");

                foreach (var mr in renderers)
                {
                    Assert.Greater(mr.sharedMaterials.Length, 0, $"No materials on {path}");
                    foreach (var mat in mr.sharedMaterials)
                    {
                        Assert.IsNotNull(mat, $"Null material slot on {path}");
                        Assert.IsNotNull(mat.shader, $"Null shader on material {mat.name} in {path}");
                        Assert.IsTrue(
                            mat.shader.name.Contains("Universal Render Pipeline"),
                            $"Non-URP shader '{mat.shader.name}' on {mat.name} in {path}");
                    }
                }
            }
        }

        [Test]
        public void GaritoClandestinoPrefab_InteriorAndDoorsAreWalkable()
        {
            const string path = "Assets/_Project/Prefabs/Buildings/Peligroso/Bld_GaritoClandestino.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(prefab, "Missing Bld_GaritoClandestino.prefab");

            var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var boxes = instance.GetComponentsInChildren<BoxCollider>(true);
                Assert.GreaterOrEqual(boxes.Length, 6, "Garito must use composite wall/roof BoxColliders (>= 6).");

                // Check interior center (0, 1.1, 0), front doorway (0, 1.1, -5.18), rear doorway (0, 1.1, +5.18)
                var clearPoints = new List<(string label, Vector3 pt)>
                {
                    ("interior_center", new Vector3(0f, 1.1f, 0f)),
                    ("front_doorway", new Vector3(0f, 1.1f, -5.18f)),
                    ("rear_doorway", new Vector3(0f, 1.1f, 5.18f)),
                };

                foreach (var (label, pt) in clearPoints)
                {
                    foreach (var box in boxes)
                    {
                        Bounds b = box.bounds;
                        bool inside = b.Contains(pt);
                        Assert.IsFalse(inside, $"Garito BoxCollider '{box.name}' blocks walkable point '{label}' at {pt} (bounds={b})");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }
    }
}
