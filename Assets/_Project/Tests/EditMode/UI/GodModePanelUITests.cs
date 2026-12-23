using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Cheats;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.UI
{
    public class GodModePanelUITests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Panel_BuildsEntryButtonAndHidesCheatPanelUntilGodModeIsOn()
        {
            var canvasGo = new GameObject("HudRoot", typeof(RectTransform));
            var pauseGo = new GameObject("PausePanel", typeof(RectTransform));
            pauseGo.transform.SetParent(canvasGo.transform, false);
            var pauseRt = pauseGo.GetComponent<RectTransform>();
            pauseRt.anchorMin = Vector2.zero;
            pauseRt.anchorMax = Vector2.one;
            var uiGo = new GameObject("GodModePanelUI");
            var controllerGo = new GameObject("GodModeController");
            try
            {
                var controller = controllerGo.AddComponent<GodModeController>();
                controller.Configure(null, null, null, null, null, null, null);
                var ui = uiGo.AddComponent<GodModePanelUI>();
                ui.Configure(controller, pauseRt, null);
                ui.BuildUi();

                Assert.IsNotNull(ui.EntryButton);
                var entryRect = ui.EntryButton.GetComponent<RectTransform>();
                Assert.AreEqual(new Vector2(0.5f, 0.5f), entryRect.anchorMin);
                Assert.AreEqual(new Vector2(0.5f, 0.5f), entryRect.pivot);
                Assert.Less(entryRect.anchoredPosition.y, 0f, "Debe quedar debajo del selector de idioma");
                Assert.IsNotNull(ui.GodPanel);
                Assert.IsFalse(ui.GodPanel.activeSelf);
                Assert.IsFalse(ui.GodModeToggleButton == null);

                ui.EntryButton.onClick.Invoke();
                Assert.IsTrue(controller.IsEnabled);
                Assert.IsTrue(ui.GodPanel.activeSelf);

                ui.EntryButton.onClick.Invoke();
                Assert.IsFalse(controller.IsEnabled);
                Assert.IsFalse(ui.GodPanel.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(controllerGo);
                Object.DestroyImmediate(uiGo);
                Object.DestroyImmediate(pauseGo);
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
