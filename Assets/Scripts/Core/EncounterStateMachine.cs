using System;

namespace GeoGame.Core
{
    public enum EncounterState
    {
        Overworld,
        EncounterStarting,
        InEncounter,
        Resolving,
        Cooldown
    }

    public sealed class EncounterStateMachine
    {
        public EncounterState CurrentState { get; private set; } = EncounterState.Overworld;
        public string ActiveSpawnId { get; private set; }

        public event Action<EncounterState, EncounterState> OnStateChanged;

        private void TransitionTo(EncounterState newState)
        {
            if (CurrentState == newState)
                return;

            EncounterState previous = CurrentState;
            CurrentState = newState;
            OnStateChanged?.Invoke(previous, newState);
        }

        public bool TryStartEncounter(string spawnId, GeoCoordinate playerPos, GeoCoordinate spawnPos, double maxRangeMeters)
        {
            if (CurrentState != EncounterState.Overworld)
                return false;

            if (string.IsNullOrWhiteSpace(spawnId))
                return false;

            if (!GeoMath.IsWithinRadiusMeters(playerPos, spawnPos, maxRangeMeters))
                return false;

            ActiveSpawnId = spawnId;
            TransitionTo(EncounterState.EncounterStarting);
            return true;
        }

        public bool ConfirmEncounterReady()
        {
            if (CurrentState != EncounterState.EncounterStarting)
                return false;

            TransitionTo(EncounterState.InEncounter);
            return true;
        }

        public bool SubmitAction()
        {
            if (CurrentState != EncounterState.InEncounter)
                return false;

            TransitionTo(EncounterState.Resolving);
            return true;
        }

        public bool CompleteResolution(bool caught)
        {
            if (CurrentState != EncounterState.Resolving)
                return false;

            TransitionTo(EncounterState.Cooldown);
            return true;
        }

        public bool ResetToOverworld()
        {
            if (CurrentState != EncounterState.Cooldown)
                return false;

            ActiveSpawnId = null;
            TransitionTo(EncounterState.Overworld);
            return true;
        }
    }
}
