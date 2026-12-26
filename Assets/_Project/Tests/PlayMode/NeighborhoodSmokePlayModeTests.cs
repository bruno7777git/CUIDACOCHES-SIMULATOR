using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.PlayMode
{
    public class NeighborhoodSmokePlayModeTests
    {
        [UnityTest]
        public IEnumerator Neighborhood01_BootsCleanlyAndSystemsTick()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("Neighborhood_01", LoadSceneMode.Single);
            Assert.IsNotNull(load, "Neighborhood_01 must be in Build Settings.");
            while (!load.isDone) yield return null;

            yield return null;
            yield return null;

            var bootstrap = Object.FindAnyObjectByType<GameBootstrap>();
            var timeSystem = Object.FindAnyObjectByType<TimeOfDaySystem>();
            var weather = Object.FindAnyObjectByType<WeatherSystem>();
            var progression = Object.FindAnyObjectByType<ProgressionRuntime>();
            var hud = Object.FindAnyObjectByType<MinimalHudController>();
            var mainMenu = Object.FindAnyObjectByType<MainMenuOverlayUI>();
            var player = GameObject.FindWithTag("Player");

            Assert.IsNotNull(bootstrap, "GameBootstrap missing in Neighborhood_01");
            Assert.IsNotNull(timeSystem, "TimeOfDaySystem missing in Neighborhood_01");
            Assert.IsNotNull(weather, "WeatherSystem missing in Neighborhood_01");
            Assert.IsNotNull(progression, "ProgressionRuntime missing in Neighborhood_01");
            Assert.IsNotNull(hud, "MinimalHudController missing in Neighborhood_01");
            Assert.IsNotNull(mainMenu, "MainMenuOverlayUI missing in Neighborhood_01");
            Assert.IsNotNull(player, "Player missing in Neighborhood_01");

            if (mainMenu.IsOpen)
            {
                mainMenu.CloseMainMenu();
                yield return null;
            }

            var survival = player.GetComponent<SurvivalRuntime>();
            Assert.IsNotNull(survival, "SurvivalRuntime missing on Player");

            float startHour = timeSystem.Clock.CurrentHour;
            float startEnergy = survival.Survival.Energy;

            for (int i = 0; i < 20; i++) yield return null;

            Assert.Greater(timeSystem.Clock.CurrentHour, startHour, "TimeOfDayClock should advance in PlayMode.");
            Assert.Less(survival.Survival.Energy, startEnergy, "Survival energy should tick in PlayMode.");
        }
    }
}
