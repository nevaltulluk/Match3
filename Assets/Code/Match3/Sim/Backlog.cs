using System;

namespace Match3.Sim
{
    // Turns the queued animation pool into a playback speed. A large pool is allowed to finish
    // faster, but only by making each presented animation a little quicker than the last - never
    // by jumping the tween already on screen to double speed the moment work piles up.
    public sealed class Backlog
    {
        // How much faster the next pop or fall is allowed to run vs the one on screen now.
        private const float SpeedStep = 0.1f;

        // How fast the multiplier eases back to real time once the pool is a single tier.
        private const float SmoothDownRate = 4f;

        private float _maxSpeed = 2f;

        public Backlog(float maxSpeed = 2f)
        {
            MaxSpeed = maxSpeed;
        }

        public float MaxSpeed
        {
            get => _maxSpeed;
            set => _maxSpeed = Math.Max(1f, value);
        }

        public int PendingTiers { get; private set; }

        public float SpeedMultiplier { get; private set; } = 1f;

        public float TargetMultiplier => TargetFor(PendingTiers);

        // One tier in flight is the normal case, not a backlog, so the ramp starts at two.
        // Linear in pool size so a long cascade can reach the cap, but only after many steps.
        public float TargetFor(int pendingTiers)
        {
            int queued = pendingTiers - 1;
            if (queued <= 0)
            {
                return 1f;
            }

            return Math.Min(_maxSpeed, 1f + SpeedStep * queued);
        }

        public void Tick(float deltaTime, int pendingTiers)
        {
            PendingTiers = Math.Max(0, pendingTiers);

            if (deltaTime <= 0f)
            {
                return;
            }

            if (PendingTiers > 1)
            {
                return;
            }

            float blend = 1f - (float)Math.Exp(-SmoothDownRate * deltaTime);
            SpeedMultiplier += (1f - SpeedMultiplier) * blend;

            if (SpeedMultiplier < 1.01f)
            {
                SpeedMultiplier = 1f;
            }
        }

        // Call when a pop or fall actually starts. The pool size only decides whether we are
        // allowed to step; it does not set the multiplier by itself.
        public void Advance()
        {
            if (PendingTiers <= 1)
            {
                return;
            }

            SpeedMultiplier = Math.Min(_maxSpeed, SpeedMultiplier + SpeedStep);
        }

        public void Reset()
        {
            PendingTiers = 0;
            SpeedMultiplier = 1f;
        }
    }
}
