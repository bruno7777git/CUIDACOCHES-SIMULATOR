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
            RecognitionState.RegisterCrime(evt);
            int notified = 0;
            for (int i = 0; i < _witnesses.Count; i++)
            {
                var w = _witnesses[i];
                if (w != null && w.CanPerceiveEvent(evt.Position, evt.VisibilityRadius))
                {
                    w.OnCrimeWitnessed(evt);
                    notified++;
                }
            }
            return notified;
        }
    }

    public class CrimeWitnessSystem : MonoBehaviour
    {
        public CrimeWitnessRouter Router { get; } = new CrimeWitnessRouter();

        private void Start()
        {
            var sensors = FindObjectsByType<PerceptionSensor>(FindObjectsSortMode.None);
            for (int i = 0; i < sensors.Length; i++)
            {
                RegisterSensor(sensors[i]);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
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
    }
}
