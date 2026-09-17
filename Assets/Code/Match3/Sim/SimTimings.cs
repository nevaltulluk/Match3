using System;
using Match3.Core;

namespace Match3.Sim
{
    // The timings gameplay depends on: how long the board waits before it will accept the next
    // thing. Split from BoardFeel on exactly that test - does changing this change what the player
    // can do, or only what they see. Purely cosmetic values live in BoardFeel instead.
    public struct SimTimings
    {
        // Past this many cleared cells the stagger stops growing. A twelve-piece TNT clear must not
        // hold up its own gravity longer than a three-match does.
        private const int MaxStaggeredClears = 6;

        public float SwapSeconds;

        // How early the cascade is allowed to start relative to the swap landing. Small, but it is
        // the difference between "the board answers me" and "the board thinks about it first".
        public float SwapLeadSeconds;

        public float FallSecondsPerCell;

        // Ceiling on a single fall, so a refill from above the board still lands inside a beat.
        public float MaxFallSeconds;

        // How long a tier holds after its clears before gravity starts. Deliberately far shorter
        // than the destruction animation: the crumbs keep playing while the pieces above are
        // already on their way down, which is what makes a cascade read as continuous.
        public float ClearToFallSeconds;

        public float ClearStaggerSeconds;

        // Breath between a settled tier and the next tier's clears. Ships at zero - the last piece
        // landing is already the pause - but it is here to be dialled up if a cascade reads as rushed.
        public float CascadeSeconds;

        public float MaxPlaybackSpeed;

        public static SimTimings Default()
        {
            return new SimTimings
            {
                SwapSeconds = 0.169f,
                SwapLeadSeconds = 0.048f,
                FallSecondsPerCell = 0.157f,
                MaxFallSeconds = 0.363f,
                ClearToFallSeconds = 0.085f,
                ClearStaggerSeconds = 0.01f,
                CascadeSeconds = 0f,
                MaxPlaybackSpeed = 2f
            };
        }

        // Sub-linear rather than per-cell linear: a single-cell hop still takes long enough to read,
        // while a drop down the whole board does not turn into a slow descent. Capped on top of that,
        // because the fall is what the next tier is waiting for.
        public float FallSeconds(int distance)
        {
            float seconds = FallSecondsPerCell * (float)Math.Sqrt(Math.Max(1, distance));
            return MaxFallSeconds > 0f ? Math.Min(seconds, MaxFallSeconds) : seconds;
        }

        // A tier's clear phase covers part of its stagger, so a big TNT chain reads as a ripple
        // rather than every sprite vanishing on the same frame - without the whole board waiting
        // on the ripple to finish.
        public float ClearToFallSecondsFor(ResolveStep step)
        {
            if (step == null || step.IsShuffle)
            {
                return 0f;
            }

            int staggered = Math.Min(Math.Max(0, step.Cleared.Count - 1), MaxStaggeredClears);
            return ClearToFallSeconds + ClearStaggerSeconds * staggered;
        }
    }
}
