using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Fase3
{
    public class Hito15And16Tests
    {
        private readonly List<Object> _created = new List<Object>();

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) _created.Add(obj);
            return obj;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            EventBus.ClearAll();
            MainMenuOverlayUI.ResetSessionFlagForTest();
            StartingTraitApplier.Apply(StartingTraitId.None, null, null, null);
        }

        [Test]
        public void MainMenuOverlayUI_SelectsExBoxerAndStartsNewGameApplyingBonus()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"cuidacoches_h15_{System.Guid.NewGuid():N}.json");
            try
            {
                var playerGo = Track(new GameObject("H15_Player"));
                var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
                var survival = playerGo.AddComponent<SurvivalRuntime>();
                survival.ConfigureRuntime(cfg, null, null);

                var bootGo = Track(new GameObject("H15_Boot"));
                var boot = bootGo.AddComponent<GameBootstrap>();
                boot.ConfigureHito3(survival);
                boot.SetSaveManager(new SaveManager(tempPath));
                boot.Wallet.AddMoney(500, TransactionSource.ParkingTip);
                Assert.IsTrue(boot.SaveCurrentState());
                Assert.IsTrue(boot.SaveManager.HasSave());

                var menuGo = Track(new GameObject("H15_Menu", typeof(RectTransform)));
                var menu = menuGo.AddComponent<MainMenuOverlayUI>();
                menu.OpenMainMenu();
                Assert.IsTrue(menu.IsOpen);

                menu.OnOpenNewGameTraits();
                menu.SelectTrait(StartingTraitId.ExBoxer);
                Assert.AreEqual(StartingTraitId.ExBoxer, menu.SelectedTrait);

                menu.OnStartNewGameConfirmed();
                Assert.IsFalse(menu.IsOpen);
                Assert.IsFalse(boot.SaveManager.HasSave(), "Starting a new game should clear old save.");
                Assert.AreEqual(0, boot.Wallet.Balance);
                Assert.AreEqual(120f, survival.Survival.MaxHealth, 0.01f);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        [Test]
        public void TimeOfDaySystem_EvaluateLighting_SmoothlyTransitionsMorningNoonSunsetNight()
        {
            TimeOfDaySystem.EvaluateLighting(7f, out _, out float dawnInt, out float dawnPitch, out _);
            TimeOfDaySystem.EvaluateLighting(12.5f, out _, out float noonInt, out float noonPitch, out _);
            TimeOfDaySystem.EvaluateLighting(18f, out Color sunsetCol, out float sunsetInt, out _, out _);
            TimeOfDaySystem.EvaluateLighting(23f, out Color nightCol, out float nightInt, out _, out _);

            Assert.Greater(noonInt, dawnInt);
            Assert.Greater(noonPitch, dawnPitch);
            Assert.Greater(sunsetCol.r, sunsetCol.b, "Sunset should be warm orange.");
            Assert.Greater(sunsetInt, nightInt);
            Assert.Greater(nightCol.b, nightCol.r, "Night light should be cool blue.");
            Assert.LessOrEqual(nightInt, 0.35f);
        }

        [Test]
        public void WeatherVisualEffects_TracksActiveWeatherCleanly()
        {
            var go = Track(new GameObject("H16_WeatherVfx"));
            var vfx = go.AddComponent<WeatherVisualEffects>();
            vfx.ApplyWeather(WeatherType.Rain);
            Assert.AreEqual(WeatherType.Rain, vfx.ActiveWeather);
            vfx.ApplyWeather(WeatherType.Snow);
            Assert.AreEqual(WeatherType.Snow, vfx.ActiveWeather);
            vfx.ApplyWeather(WeatherType.Clear);
            Assert.AreEqual(WeatherType.Clear, vfx.ActiveWeather);
        }
    }
}
