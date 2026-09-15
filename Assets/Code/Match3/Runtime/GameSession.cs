using Code.ServiceLocator;
using UnityEngine;

namespace Code.Gameplay
{
    // The round: a countdown and two score totals.
    //
    // Resolved is core truth and moves the instant SwapResolver returns. Displayed trails it,
    // advancing as each tier's pops actually play. The HUD reads Displayed so the number climbs
    // with what the player is watching, while the end-of-round score and high score read Resolved
    // so nothing is lost to an animation that was still draining when the timer expired.
    public sealed class GameSession : IService
    {
        public GameSession(float roundSeconds)
        {
            Total = Mathf.Max(1f, roundSeconds);
            Remaining = Total;
            IsReady = true;
        }

        public bool IsReady { get; set; }

        public float Total { get; }

        public float Remaining { get; private set; }

        public float NormalizedRemaining => Total > 0f ? Mathf.Clamp01(Remaining / Total) : 0f;

        public bool Running { get; private set; }

        public bool Ended { get; private set; }

        public int Resolved { get; private set; }

        public int Displayed { get; private set; }

        public bool HasScoreToShow => Displayed < Resolved;

        public void Start()
        {
            Running = true;
            Ended = false;
            Remaining = Total;
            Resolved = 0;
            Displayed = 0;
        }

        // Returns true on the frame the timer runs out, so the caller can start draining rather
        // than cutting the board off mid-cascade.
        public bool Tick(float deltaTime)
        {
            if (!Running)
            {
                return false;
            }

            Remaining -= deltaTime;

            if (Remaining > 0f)
            {
                return false;
            }

            Remaining = 0f;
            Running = false;
            return true;
        }

        public void AddResolved(int points) => Resolved += points;

        // Called as a tier is presented. Clamped to Resolved because Displayed must never
        // overshoot the truth, however the tiers happen to be paced.
        public int Advance(int points)
        {
            int room = Resolved - Displayed;
            int granted = Mathf.Clamp(points, 0, room);
            Displayed += granted;
            return granted;
        }

        // Nothing may be left owing once the board has drained.
        public int Settle()
        {
            int owed = Resolved - Displayed;
            Displayed = Resolved;
            return owed;
        }

        public void End()
        {
            Running = false;
            Ended = true;
            Remaining = 0f;
            Settle();
        }
    }
}
