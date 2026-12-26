using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.UI
{
    public class TopDownMinimapTests
    {
        [Test]
        public void ResolveStreetColor_ReturnsBrightGreenForPlayerControlledStreet()
        {
            Color32 playerCol = TopDownMinimapUI.ResolveStreetColor("Player");
            Color32 rivalCol = TopDownMinimapUI.ResolveStreetColor("Rival_Estadio");
            Color32 neutralCol = TopDownMinimapUI.ResolveStreetColor("");

            Assert.Greater(playerCol.g, 200, "Player-controlled street must highlight bright green.");
            Assert.Greater(playerCol.g, playerCol.r * 2, "Player street color must be unmistakably green.");
            Assert.Greater(rivalCol.r, rivalCol.g, "Rival street should be red/warm, not green.");
            Assert.Less(neutralCol.g, 200, "Neutral street must not highlight bright green.");
        }

        [Test]
        public void TopDownMinimapUI_BuildsTopLeftPanelAndCountsPlayerControlledStreets()
        {
            var canvasGo = new GameObject("TestCanvas", typeof(Canvas));
            var minimapGo = new GameObject("TopDownMinimap", typeof(RectTransform));
            var zoneOwnedGo = new GameObject("ZoneOwned");
            var zoneRivalGo = new GameObject("ZoneRival");
            try
            {
                minimapGo.transform.SetParent(canvasGo.transform, false);
                var minimap = minimapGo.AddComponent<TopDownMinimapUI>();

                var zOwned = zoneOwnedGo.AddComponent<StreetZone>();
                zOwned.SetOwner("Player");
                zoneOwnedGo.transform.position = new Vector3(-1.35f, 0f, 38f);

                var zRival = zoneRivalGo.AddComponent<StreetZone>();
                zRival.SetOwner("Rival_Peligroso");
                zoneRivalGo.transform.position = new Vector3(-48f, 0f, 59.15f);

                minimap.SetZonesForTest(new[] { zOwned, zRival });

                Assert.IsNotNull(minimap.PanelRoot);
                Assert.AreEqual(new Vector2(0f, 1f), minimap.PanelRoot.anchorMin, "Minimap must be anchored top-left.");
                Assert.AreEqual(new Vector2(0f, 1f), minimap.PanelRoot.anchorMax, "Minimap must be anchored top-left.");
                Assert.IsNotNull(minimap.MapImage.texture, "Minimap must generate top-down Texture2D.");
                Assert.AreEqual("TUS CALLES: 1/2", minimap.StatusText.text);

                // Conquistar segunda calle y verificar que el contador y overlay se actualizan
                zRival.SetOwner("Player");
                minimap.RedrawStreetOverlays();
                Assert.AreEqual("TUS CALLES: 2/2", minimap.StatusText.text);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
                Object.DestroyImmediate(zoneOwnedGo);
                Object.DestroyImmediate(zoneRivalGo);
            }
        }
    }
}
