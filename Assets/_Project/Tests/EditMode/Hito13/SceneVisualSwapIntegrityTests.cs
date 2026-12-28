using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Hito13
{
    public class SceneVisualSwapIntegrityTests
    {
        [Test]
        public void Neighborhood01_BuildingsSwappedTo3DPrefabs_AndInteractablesIntact()
        {
            // Se abre de forma aditiva y se cierra al terminar: con OpenSceneMode.Single la escena
            // quedaba cargada para el resto de la suite EditMode y sus StreetZone contaminaban
            // tests posteriores que buscan zonas por id con FindObjectsByType.
            var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Neighborhood_01.unity", OpenSceneMode.Additive);
            try
            {
                RunIntegrityChecks(scene);
            }
            finally
            {
                if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, removeScene: true);
            }
        }

        private static void RunIntegrityChecks(UnityEngine.SceneManagement.Scene scene)
        {
            Assert.IsTrue(scene.IsValid(), "Neighborhood_01.unity failed to open.");

            // Verify key gameplay interactables and radios remain intact
            var shops = Object.FindObjectsByType<ShopInteractable>();
            Assert.GreaterOrEqual(shops.Length, 3, "Expected at least 3 ShopInteractable (Almacen, Feria, Contacto) intact.");

            var radios = Object.FindObjectsByType<DiegeticRadio>();
            Assert.GreaterOrEqual(radios.Length, 2, "Expected at least 2 DiegeticRadio intact.");

            // Verify 3D visual container exists and populated with low-poly building prefabs
            var swapRoot = GameObject.Find("Environment_Buildings3D");
            Assert.IsNotNull(swapRoot, "Expected Environment_Buildings3D root in Neighborhood_01.unity.");
            Assert.GreaterOrEqual(swapRoot.transform.childCount, 20, "Expected >= 20 placed 3D buildings/props in Neighborhood_01.unity.");

            // Verify greybox placeholder cube renderers were hidden/replaced cleanly
            var left0 = GameObject.Find("Environment_Cuadra1/Building_Left_0");
            Assert.IsNotNull(left0, "Building_Left_0 root should still exist for collider stability.");
            var mr = left0.GetComponent<MeshRenderer>();
            Assert.IsTrue(mr == null || !mr.enabled, "Greybox MeshRenderer on Building_Left_0 should be disabled after 3D swap.");

            // Every placed 3D building under Environment_Buildings3D must have an enabled solid BoxCollider (no walk-through)
            int checked3DBuildings = 0;
            for (int i = 0; i < swapRoot.transform.childCount; i++)
            {
                var child = swapRoot.transform.GetChild(i);
                if (!child.name.StartsWith("Bld3D_")) continue;
                var boxes = child.GetComponentsInChildren<BoxCollider>(false);
                bool hasEnabledSolid = false;
                foreach (var bc in boxes)
                {
                    if (bc.enabled && !bc.isTrigger && bc.size.sqrMagnitude > 0.5f)
                    {
                        hasEnabledSolid = true;
                        break;
                    }
                }
                Assert.IsTrue(hasEnabledSolid, $"Placed 3D building '{child.name}' is missing an enabled solid BoxCollider (walk-through bug).");
                checked3DBuildings++;
            }
            Assert.GreaterOrEqual(checked3DBuildings, 25, "Expected >= 25 solid Bld3D_* buildings checked.");
        }
    }
}
