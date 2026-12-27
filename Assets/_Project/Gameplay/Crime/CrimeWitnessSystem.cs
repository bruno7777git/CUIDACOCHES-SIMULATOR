using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.AI;

namespace Cuidacoches.Gameplay.Crime
{
    public sealed class CrimeWitnessRouter
    {
        private readonly List<IPerceptionWitness> _witnesses = new List<IPerceptionWitness>();

        public PlayerRecognitionState RecognitionState { get; } = new PlayerRecognitionState();
        public int WitnessCount => _witnesses.Count;

        public void RegisterWitness(IPerceptionWitness witness)
        {
            if (witness != null && !_witnesses.Contains(witness))
            {
                _witnesses.Add(witness);
            }
        }

        public void UnregisterWitness(IPerceptionWitness witness)
        {
            if (witness != null)
            {
                _witnesses.Remove(witness);
            }
        }

        public int EvaluateCrime(CrimeCommittedEvent evt)
        {
            int notified = 0;
            int visualWitnesses = 0;
            for (int i = _witnesses.Count - 1; i >= 0; i--)
            {
                var w = _witnesses[i];
                if (IsDeadWitness(w))
                {
                    _witnesses.RemoveAt(i);
                    continue;
                }
                bool sees = w.CanSeeEvent(evt.Position, evt.VisibilityRadius);
                if (w.CanPerceiveEvent(evt.Position, evt.VisibilityRadius))
                {
                    w.OnCrimeWitnessed(evt);
                    notified++;
                }
                if (sees) visualWitnesses++;
            }
            RecognitionState.RegisterWitnessedCrime(evt, visualWitnesses);
            return notified;
        }

        public bool AnyWitnessCanPerceive(Vector3 position, float radius)
        {
            for (int i = _witnesses.Count - 1; i >= 0; i--)
            {
                var w = _witnesses[i];
                if (IsDeadWitness(w))
                {
                    _witnesses.RemoveAt(i);
                    continue;
                }
                if (w.CanPerceiveEvent(position, radius)) return true;
            }
            return false;
        }

        public bool AnyWitnessCanSee(Vector3 position, float radius)
        {
            for (int i = _witnesses.Count - 1; i >= 0; i--)
            {
                var w = _witnesses[i];
                if (IsDeadWitness(w))
                {
                    _witnesses.RemoveAt(i);
                    continue;
                }
                if (w.CanSeeEvent(position, radius)) return true;
            }
            return false;
        }

        private static bool IsDeadWitness(IPerceptionWitness witness)
        {
            if (witness == null) return true;
            return witness is UnityEngine.Object unityObj && unityObj == null;
        }

        public void RecoveryClear()
        {
            RecognitionState.ClearOnLegalRelease();
        }
    }

    public class CrimeWitnessSystem : MonoBehaviour
    {
        public CrimeWitnessRouter Router { get; } = new CrimeWitnessRouter();

        private void Start()
        {
            var sensors = FindObjectsByType<PerceptionSensor>();
            for (int i = 0; i < sensors.Length; i++)
            {
                RegisterSensor(sensors[i]);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Subscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
            EventBus.Unsubscribe<EquipmentChangedEvent>(HandleEquipmentChanged);
        }

        public void RegisterSensor(PerceptionSensor sensor)
        {
            Router.RegisterWitness(sensor);
        }

        public void UnregisterSensor(PerceptionSensor sensor)
        {
            Router.UnregisterWitness(sensor);
        }

        private void HandleCrimeCommitted(CrimeCommittedEvent evt)
        {
            Router.EvaluateCrime(evt);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            Router.RecognitionState.DecayOnBlockOrSleep(1);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            Router.RecognitionState.DecayOnBlockOrSleep(1);
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            Router.RecoveryClear();
        }

        private void HandleEquipmentChanged(EquipmentChangedEvent evt)
        {
            if (evt.Slot != Cuidacoches.Core.Types.GearSlot.FaceMask) return;
            bool seen = false;
            var player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                seen = Router.AnyWitnessCanSee(player.transform.position, 6f);
            }
            Router.RecognitionState.OnMaskToggled(evt.Equipped, seen);
        }
    }
}
