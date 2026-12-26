using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Gameplay.Prison
{
    /// <summary>
    /// Reemplaza la multa instantanea de V1: suspende CityWorldRoot, pausa la simulacion
    /// remota de empleados, carga Prison_01 aditivamente y restaura la ciudad al salir.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class PrisonSceneJailHandler : IJailFlowHandler
    {
        public const string PrisonSceneName = "Prison_01";
        public const string PrisonSpawnObjectName = "Prison_PlayerSpawn";

        private readonly WalletSystem _wallet;
        private readonly InventoryBag _inventory;
        private Vector3 _previousPlayerPosition;
        private Quaternion _previousPlayerRotation;

        public PlayerRecognitionState Recognition { get; set; }
        public Transform Player { get; set; }
        public Transform ComisariaExitSpawn { get; set; }
        public GameObject CityWorldRoot { get; set; }
        public EmpireRuntime EmpireRuntime { get; set; }
        public StreetZone[] PlayerZones { get; set; }
        public Vector3 PrisonSpawnPosition { get; set; } = new Vector3(0f, -199.7f, 0f);
        public Action<string> LoadPrisonScene { get; set; }
        public Action<string> UnloadPrisonScene { get; set; }
        public Action<int> AdvanceHours { get; set; }
        public Action<int> SnitchPenaltyCallback { get; set; }

        public PrisonSessionState Session { get; private set; }
        public bool IsPlayerInPrison { get; private set; }
        public PrisonExitOutcome LastExitOutcome { get; private set; }
        public static PrisonSceneJailHandler ActiveInstance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveInstance = null;
        }

        public PrisonSceneJailHandler(WalletSystem wallet, InventoryBag inventory)
        {
            _wallet = wallet;
            _inventory = inventory;
        }

        public ArrestResult HandleArrest(ArrestContext context)
        {
            if (IsPlayerInPrison && Session != null)
            {
                return new ArrestResult(0, 0, 0);
            }
            int confiscated = context.ConfiscateContraband
                ? PrisonSessionState.ConfiscateContraband(_inventory)
                : 0;
            Session = new PrisonSessionState(context, confiscated);
            ActiveInstance = this;
            IsPlayerInPrison = true;
            LastExitOutcome = default;

            bool canLoadPrison = LoadPrisonScene != null || !Application.isPlaying || Application.CanStreamedLevelBeLoaded(PrisonSceneName);
            if (CityWorldRoot != null && canLoadPrison) CityWorldRoot.SetActive(false);
            if (EmpireRuntime != null) EmpireRuntime.RemoteSimulationPaused = true;

            (LoadPrisonScene ?? DefaultLoadPrisonScene)(PrisonSceneName);

            if (Player != null)
            {
                _previousPlayerPosition = Player.position;
                _previousPlayerRotation = Player.rotation;
                var spawn = GameObject.Find(PrisonSpawnObjectName);
                Vector3 target = spawn != null ? spawn.transform.position : PrisonSpawnPosition;
                Player.position = target;
            }

            EventBus.Publish(new PlayerArrestedEvent(0, confiscated, 0, context.Reason));
            EventBus.Publish(new PrisonEnteredEvent(context.Reason, Session.BailCost, Session.RemainingSentenceSeconds));
            return new ArrestResult(0, confiscated, 0);
        }

        public void CompletePrisonExit(PrisonExitOutcome outcome)
        {
            if (!outcome.Success || !IsPlayerInPrison) return;
            LastExitOutcome = outcome;
            (UnloadPrisonScene ?? DefaultUnloadPrisonScene)(PrisonSceneName);

            if (CityWorldRoot != null) CityWorldRoot.SetActive(true);
            if (EmpireRuntime != null) EmpireRuntime.RemoteSimulationPaused = false;

            if (Player != null)
            {
                if (ComisariaExitSpawn != null)
                {
                    Player.position = ComisariaExitSpawn.position;
                    Player.rotation = ComisariaExitSpawn.rotation;
                }
                else
                {
                    Player.position = _previousPlayerPosition;
                    Player.rotation = _previousPlayerRotation;
                }
            }

            if (outcome.HoursLost > 0) AdvanceHours?.Invoke(outcome.HoursLost);

            IsPlayerInPrison = false;
            Session = null;
            if (ActiveInstance == this) ActiveInstance = null;
        }

        public PrisonExitOutcome TryBail()
        {
            if (Session == null) return new PrisonExitOutcome(false, PrisonExitMethod.Bail, 0, 0, 0);
            var outcome = PrisonExitResolver.TryExitByBail(Session, _wallet, Recognition);
            if (outcome.Success) CompletePrisonExit(outcome);
            return outcome;
        }

        public PrisonExitOutcome TryServeSentence()
        {
            if (Session == null) return new PrisonExitOutcome(false, PrisonExitMethod.ServeSentence, 0, 0, 0);
            var outcome = PrisonExitResolver.ExitByServeSentence(Session, Recognition);
            if (outcome.Success) CompletePrisonExit(outcome);
            return outcome;
        }

        public PrisonExitOutcome SleepOnBunkAndExit()
        {
            if (Session == null) return new PrisonExitOutcome(false, PrisonExitMethod.ServeSentence, 0, 0, 0);
            Session.SleepOnBunk();
            return TryServeSentence();
        }

        public PrisonExitOutcome TryEscape(bool minigameSucceeded)
        {
            if (Session == null) return new PrisonExitOutcome(false, PrisonExitMethod.Escape, 0, 0, 0);
            var outcome = PrisonExitResolver.TryExitByEscape(Session, minigameSucceeded, Recognition);
            if (outcome.Success) CompletePrisonExit(outcome);
            return outcome;
        }

        public void OnEscapeAttemptCaught()
        {
            Session?.OnEscapeCaught();
        }

        public PrisonExitOutcome TrySnitch()
        {
            if (Session == null) return new PrisonExitOutcome(false, PrisonExitMethod.Snitch, 0, 0, 0);
            var outcome = PrisonExitResolver.ExitBySnitch(Session, Recognition, ApplySnitchPenalty);
            if (outcome.Success) CompletePrisonExit(outcome);
            return outcome;
        }

        private void ApplySnitchPenalty(int delta)
        {
            if (SnitchPenaltyCallback != null)
            {
                SnitchPenaltyCallback(delta);
                return;
            }
            if (PlayerZones == null) return;
            for (int i = 0; i < PlayerZones.Length; i++)
            {
                if (PlayerZones[i] != null && PlayerZones[i].OwnerId == "Player")
                {
                    PlayerZones[i].AddReputation(delta);
                }
            }
        }

        private void DefaultLoadPrisonScene(string sceneName)
        {
            if (!Application.isPlaying) return;
            SceneManager.LoadScene(sceneName, LoadSceneMode.Additive);
        }

        private void DefaultUnloadPrisonScene(string sceneName)
        {
            if (!Application.isPlaying) return;
            var scene = SceneManager.GetSceneByName(sceneName);
            if (scene.IsValid() && scene.isLoaded)
            {
                SceneManager.UnloadSceneAsync(scene);
            }
        }
    }
}
