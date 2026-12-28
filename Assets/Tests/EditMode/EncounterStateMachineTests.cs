using System;
using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class EncounterStateMachineTests
    {
        private static readonly GeoCoordinate Spawn = new GeoCoordinate(37.774929, -122.419416, DateTime.UtcNow);
        private static readonly GeoCoordinate Nearby = new GeoCoordinate(37.774900, -122.419400, DateTime.UtcNow);
        private static readonly GeoCoordinate FarAway = new GeoCoordinate(37.784929, -122.419416, DateTime.UtcNow);

        [Test]
        public void TryStartEncounter_OutsideRadius_StaysInOverworld()
        {
            var machine = new EncounterStateMachine();
            Assert.IsFalse(machine.TryStartEncounter("spawn", FarAway, Spawn, 30.0));
            Assert.AreEqual(EncounterState.Overworld, machine.CurrentState);
        }

        [Test]
        public void EncounterFlow_ValidTransitions_ReachOverworldAgain()
        {
            var machine = new EncounterStateMachine();
            Assert.IsTrue(machine.TryStartEncounter("spawn", Nearby, Spawn, 30.0));
            Assert.AreEqual(EncounterState.EncounterStarting, machine.CurrentState);
            Assert.IsTrue(machine.ConfirmEncounterReady());
            Assert.AreEqual(EncounterState.InEncounter, machine.CurrentState);
            Assert.IsTrue(machine.SubmitAction());
            Assert.AreEqual(EncounterState.Resolving, machine.CurrentState);
            Assert.IsTrue(machine.CompleteResolution(true));
            Assert.AreEqual(EncounterState.Cooldown, machine.CurrentState);
            Assert.IsTrue(machine.ResetToOverworld());
            Assert.AreEqual(EncounterState.Overworld, machine.CurrentState);
            Assert.IsNull(machine.ActiveSpawnId);
        }

        [Test]
        public void InvalidTransitions_AreRejected()
        {
            var machine = new EncounterStateMachine();
            Assert.IsFalse(machine.ConfirmEncounterReady());
            Assert.IsFalse(machine.SubmitAction());
            Assert.IsFalse(machine.CompleteResolution(false));
            Assert.IsFalse(machine.ResetToOverworld());
            Assert.AreEqual(EncounterState.Overworld, machine.CurrentState);

            Assert.IsTrue(machine.TryStartEncounter("spawn", Nearby, Spawn, 30.0));
            Assert.IsFalse(machine.TryStartEncounter("other", Nearby, Spawn, 30.0));
            Assert.IsFalse(machine.SubmitAction());
            Assert.AreEqual(EncounterState.EncounterStarting, machine.CurrentState);
        }
    }
}
