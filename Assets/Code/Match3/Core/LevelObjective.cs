using System;

namespace Match3.Core
{
    // What limits the round. The limit picks the mode: a timed round is score attack, a move-limited
    // round is cleared by reaching a target.
    public enum LevelLimit
    {
        Time = 0,
        Moves = 1
    }

    public enum LevelOutcome
    {
        InProgress = 0,
        Cleared = 1,
        Failed = 2
    }

    // The win condition, as a rule rather than as session state - the same kind of thing as
    // Match3Rules and ScoreRules, and testable for the same reason.
    //
    // A target of zero means score attack: there is nothing to reach, so the round cannot be lost and
    // the score itself is the result. That is the one flag separating the two modes, which keeps the
    // limit and the goal from having to agree about anything.
    public readonly struct LevelObjective
    {
        public LevelObjective(LevelLimit limit, float seconds, int moves, int targetScore)
        {
            Limit = limit;
            Seconds = Math.Max(0f, seconds);
            Moves = Math.Max(0, moves);
            TargetScore = Math.Max(0, targetScore);
        }

        public LevelLimit Limit { get; }

        // Read when Limit is Time.
        public float Seconds { get; }

        // Read when Limit is Moves.
        public int Moves { get; }

        // Zero for score attack.
        public int TargetScore { get; }

        public bool IsTimed => Limit == LevelLimit.Time;

        public bool IsScoreAttack => TargetScore <= 0;

        // Chase the highest score before the clock runs out. No target, so no way to lose.
        public static LevelObjective ScoreAttack(float seconds)
        {
            return new LevelObjective(LevelLimit.Time, seconds, 0, 0);
        }

        // Reach the target within a move budget.
        public static LevelObjective TargetInMoves(int moves, int targetScore)
        {
            return new LevelObjective(LevelLimit.Moves, 0f, moves, targetScore);
        }

        // Reach the target before the clock runs out.
        public static LevelObjective TargetInTime(float seconds, int targetScore)
        {
            return new LevelObjective(LevelLimit.Time, seconds, 0, targetScore);
        }

        // Only ever asked once the board has drained, so it never judges a score that is still
        // animating. Cleared is checked before failed, so a cascade that lands the target on the last
        // move or the last second is a win rather than a loss.
        public LevelOutcome Evaluate(int score, float secondsRemaining, int movesRemaining)
        {
            bool limitReached = IsTimed ? secondsRemaining <= 0f : movesRemaining <= 0;

            if (IsScoreAttack)
            {
                return limitReached ? LevelOutcome.Cleared : LevelOutcome.InProgress;
            }

            if (score >= TargetScore)
            {
                return LevelOutcome.Cleared;
            }

            return limitReached ? LevelOutcome.Failed : LevelOutcome.InProgress;
        }

        public override string ToString()
        {
            string limit = IsTimed ? $"{Seconds:0.#}s" : $"{Moves} moves";
            return IsScoreAttack ? $"Score attack in {limit}" : $"{TargetScore} points in {limit}";
        }
    }
}
