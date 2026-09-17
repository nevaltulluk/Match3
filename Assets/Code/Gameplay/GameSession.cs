using Code.ServiceLocator;
using Match3.Core;
using UnityEngine;

namespace Code.Gameplay
{
    // The round: the level's objective, the counters it is judged against, and two score totals.
    //
    // Resolved is core truth and moves the instant SwapResolver returns. Displayed trails it,
    // advancing as each tier's pops actually play. The HUD reads Displayed so the number climbs
    // with what the player is watching, while the outcome and the best score read Resolved so
    // nothing is lost to an animation that was still draining when the limit ran out.
    public sealed class GameSession : IService
    {
        public GameSession(LevelObjective objective, int levelNumber, int bestScore, int seed = 0)
        {
            Objective = objective;
            LevelNumber = Mathf.Max(1, levelNumber);
            BestScore = Mathf.Max(0, bestScore);
            Seed = seed;

            Total = objective.IsTimed ? Mathf.Max(1f, objective.Seconds) : 0f;
            Remaining = Total;
            MovesTotal = objective.IsTimed ? 0 : objective.Moves;
            MovesRemaining = MovesTotal;
            IsReady = true;
        }

        public bool IsReady { get; set; }

        public LevelObjective Objective { get; }

        public int LevelNumber { get; }

        // The board this level is authored to deal, or zero to let the round draw one. Carried here
        // rather than read off the level in the scene because the round is the thing that has already
        // resolved which level is being played.
        public int Seed { get; }

        // The best from previous rounds, read once at construction. It stays put while the round runs
        // so the HUD can show the number to beat rather than a target that moves under the player.
        public int BestScore { get; }

        public float Total { get; }

        public float Remaining { get; private set; }

        public float NormalizedRemaining => Total > 0f ? Mathf.Clamp01(Remaining / Total) : 0f;

        public int MovesTotal { get; }

        public int MovesRemaining { get; private set; }

        public bool Running { get; private set; }

        public bool Ended { get; private set; }

        public int Resolved { get; private set; }

        public int Displayed { get; private set; }

        public bool HasScoreToShow => Displayed < Resolved;

        // Time up or moves gone, whichever this level is limited by.
        public bool LimitReached => Objective.IsTimed ? Remaining <= 0f : MovesRemaining <= 0;

        // Judged on Resolved, so a cascade still draining when the limit ran out counts.
        public LevelOutcome Outcome => Objective.Evaluate(Resolved, Remaining, MovesRemaining);

        public bool Cleared => Outcome == LevelOutcome.Cleared;

        public void Start()
        {
            Running = true;
            Ended = false;
            Remaining = Total;
            MovesRemaining = MovesTotal;
            Resolved = 0;
            Displayed = 0;
        }

        // Returns true on the frame the timer runs out, so the caller can start draining rather
        // than cutting the board off mid-cascade. A move-limited level has no clock to run down.
        public bool Tick(float deltaTime)
        {
            if (!Running || !Objective.IsTimed)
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

        // Spent by accepted swaps only - never by a rejected swap or by the shuffle that follows a
        // deadlock, both of which are the game's fault rather than the player's. Returns true on the
        // move that empties the budget, mirroring Tick.
        public bool ConsumeMove()
        {
            if (!Running || Objective.IsTimed || MovesRemaining <= 0)
            {
                return false;
            }

            MovesRemaining--;

            if (MovesRemaining > 0)
            {
                return false;
            }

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
            Settle();
        }
    }
}
