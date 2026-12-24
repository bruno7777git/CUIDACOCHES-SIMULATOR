using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class NpcMovementTests
    {
        private static GameObject CreatePedestrian()
        {
            var go = new GameObject("PedestrianTest");
            go.AddComponent<NpcBrain>();
            go.AddComponent<Damageable>();
            go.AddComponent<PedestrianAI>();
            return go;
        }

        [Test]
        public void PedestrianAI_WithoutPatrolPoints_GeneratesFallbackAndMoves()
        {
            var go = CreatePedestrian();
            try
            {
                var brain = go.GetComponent<NpcBrain>();
                var pedestrian = go.GetComponent<PedestrianAI>();
                Vector3 start = go.transform.position;

                for (int i = 0; i < 20; i++)
                {
                    pedestrian.TickRoutine(0.1f);
                }

                Assert.Greater(Vector3.Distance(start, go.transform.position), 0.5f);
                Assert.AreEqual(NpcBrainState.Patrol, brain.CurrentState);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void CuidacochesAI_IdleNonCombat_PatrolsAndAlternatesWorkState()
        {
            var go = new GameObject("CuidacochesTest");
            go.AddComponent<NpcBrain>();
            go.AddComponent<Damageable>();
            try
            {
                var brain = go.GetComponent<NpcBrain>();
                var ai = go.AddComponent<CuidacochesAI>();
                Vector3 start = go.transform.position;
                bool sawWorkState = false;

                for (int i = 0; i < 120; i++)
                {
                    ai.TickIdleWorkPatrol(0.1f);
                    if (brain.CurrentState == NpcBrainState.WorkStreet || brain.CurrentState == NpcBrainState.Hangout)
                    {
                        sawWorkState = true;
                    }
                }

                Assert.Greater(Vector3.Distance(start, go.transform.position), 0.5f);
                Assert.IsTrue(sawWorkState, "El cuidacoches debe alternar WorkStreet/Hangout en las pausas");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void PedestrianAI_OnDamaged_TransitionsToFleeOrCombat()
        {
            var go = CreatePedestrian();
            try
            {
                var brain = go.GetComponent<NpcBrain>();
                var damageable = go.GetComponent<Damageable>();
                var pedestrian = go.GetComponent<PedestrianAI>();

                pedestrian.TickRoutine(0.1f);
                Assert.AreEqual(NpcBrainState.Patrol, brain.CurrentState);

                damageable.TakeDamage(5f, "Player", Vector3.forward, 0f, 0f);
                pedestrian.TickRoutine(0.1f);

                Assert.That(brain.CurrentState == NpcBrainState.Flee || brain.CurrentState == NpcBrainState.Combat);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
