using System;
using System.Collections.Generic;
using Match3.Core;

namespace Match3.Sim
{
    public enum ChainPhase : byte
    {
        Pending = 0,
        Popping = 1,
        Settling = 2,
        Done = 3
    }

    // What the caller has to do about a Tick. One transition per call keeps progress bounded,
    // so an instant solver just ticks more often rather than reentering the tracker.
    public enum ChainTick : byte
    {
        None = 0,
        TierClears = 1,
        TierFalls = 2,
        Completed = 3
    }

    // One accepted move, played back a tier at a time: pops first, then the gravity and refill
    // that follow them. Which tier is on screen and how far through it we are lives here, so
    // the Unity layer never owns cascade timing.
    public sealed class ResolveChain
    {
        private readonly SimTimings _timings;

        public ResolveChain(int id, IReadOnlyList<ResolveStep> steps, SimTimings timings)
        {
            Id = id;
            Steps = steps ?? throw new ArgumentNullException(nameof(steps));
            _timings = timings;
            TierIndex = -1;
            Phase = ChainPhase.Pending;
        }

        public int Id { get; }

        public IReadOnlyList<ResolveStep> Steps { get; }

        public int TierIndex { get; private set; }

        public ChainPhase Phase { get; private set; }

        public float PhaseElapsed { get; private set; }

        // Not the length of the destruction animation - the length of the hold before gravity. The
        // pops carry on playing on their own after this expires.
        public float ClearLead { get; private set; }

        public bool IsComplete => Phase == ChainPhase.Done;

        public ResolveStep CurrentStep => TierIndex >= 0 && TierIndex < Steps.Count ? Steps[TierIndex] : null;

        public int PendingTiers => IsComplete ? 0 : Steps.Count - Math.Max(TierIndex, 0);

        // allArrived comes from the tracker: settling is over when the view has caught up,
        // which is a state predicate rather than a tween callback because retargeting kills
        // tweens constantly and an interrupted one can swallow its own completion signal.
        public ChainTick Tick(float deltaTime, float speed, bool allArrived)
        {
            switch (Phase)
            {
                case ChainPhase.Pending:
                    return EnterTier(0);

                case ChainPhase.Popping:
                    PhaseElapsed += deltaTime * speed;
                    if (PhaseElapsed < ClearLead)
                    {
                        return ChainTick.None;
                    }

                    Phase = ChainPhase.Settling;
                    PhaseElapsed = 0f;
                    return ChainTick.TierFalls;

                case ChainPhase.Settling:
                    PhaseElapsed += deltaTime * speed;
                    return allArrived && PhaseElapsed >= _timings.CascadeSeconds
                        ? EnterTier(TierIndex + 1)
                        : ChainTick.None;

                default:
                    return ChainTick.None;
            }
        }

        public override string ToString() => $"chain {Id} tier {TierIndex}/{Steps.Count} {Phase}";

        private ChainTick EnterTier(int index)
        {
            if (index >= Steps.Count)
            {
                TierIndex = Steps.Count;
                Phase = ChainPhase.Done;
                PhaseElapsed = 0f;
                ClearLead = 0f;
                return ChainTick.Completed;
            }

            TierIndex = index;
            Phase = ChainPhase.Popping;
            PhaseElapsed = 0f;
            ClearLead = _timings.ClearToFallSecondsFor(Steps[index]);
            return ChainTick.TierClears;
        }
    }
}
