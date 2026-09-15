using System;
using System.Collections.Generic;
using Match3.Core;

namespace Match3.Sim.Tests
{
    // A fixed step stands in for Time.deltaTime, which is the point of ISimClock: the solver
    // and the game run the identical timing model.
    public sealed class FixedStepClock : ISimClock
    {
        public FixedStepClock(float deltaTime = SimHarness.Step)
        {
            DeltaTime = deltaTime;
        }

        public float DeltaTime { get; set; }
    }

    public static class SimHarness
    {
        public const float Step = 1f / 60f;

        private const int TickBudget = 100000;

        public static SimTimings Timings()
        {
            SimTimings timings = SimTimings.Default();
            timings.ClearToFallSeconds = 0.06f;
            timings.ClearStaggerSeconds = 0.005f;
            return timings;
        }

        public static MatchSim Create() => new MatchSim(Timings());

        public static MatchSim Over(Board board)
        {
            MatchSim sim = Create();
            sim.Reset(board);
            return sim;
        }

        // The infinitely fast view: everything lands the instant it is asked to move. Proves the
        // state machine progresses on its own rather than on tween callbacks.
        public static int Drain(MatchSim sim, float step = Step)
        {
            int ticks = 0;

            while (!sim.IsIdle)
            {
                if (++ticks > TickBudget)
                {
                    throw new TimeoutException($"Sim never drained: {Describe(sim)}");
                }

                sim.Tick(step);
                sim.Pieces.MarkAllArrived();
            }

            return ticks;
        }

        // A deliberately slow view: one arrival per tick, so the backlog ramp has something to
        // react to and nothing is allowed to quietly drop work.
        public static int DrainSlowly(MatchSim sim, float step = Step)
        {
            int ticks = 0;
            List<int> pending = new List<int>();

            while (!sim.IsIdle)
            {
                if (++ticks > TickBudget)
                {
                    throw new TimeoutException($"Sim never drained: {Describe(sim)}");
                }

                sim.Tick(step);

                pending.Clear();
                foreach (KeyValuePair<int, GridPos> entry in sim.Pieces.Targets)
                {
                    if (sim.Pieces.IsPending(entry.Key))
                    {
                        pending.Add(entry.Key);
                    }
                }

                if (pending.Count > 0)
                {
                    sim.MarkArrived(pending[0]);
                }
            }

            return ticks;
        }

        public static void TickUntil(MatchSim sim, Func<bool> until, float step = Step)
        {
            int ticks = 0;

            while (!until())
            {
                if (++ticks > TickBudget)
                {
                    throw new TimeoutException($"Condition never held: {Describe(sim)}");
                }

                sim.Tick(step);
            }
        }

        public static List<int> PendingIds(MatchSim sim)
        {
            List<int> pending = new List<int>();

            foreach (KeyValuePair<int, GridPos> entry in sim.Pieces.Targets)
            {
                if (sim.Pieces.IsPending(entry.Key))
                {
                    pending.Add(entry.Key);
                }
            }

            return pending;
        }

        public static string Describe(MatchSim sim)
        {
            return $"chains: {sim.ChainCount}, pending pieces: {sim.Pieces.PendingCount}, " +
                   $"pending tiers: {sim.PendingTiers}, speed: {sim.Backlog.SpeedMultiplier:0.00}";
        }
    }
}
