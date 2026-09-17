using System.Collections.Generic;
using Match3.Core;

namespace Code.Events
{
    // Carries the whole objective rather than a round length, so the HUD configures itself - clock or
    // move counter, target or best score to beat - from one message instead of four.
    public readonly struct GameStarted
    {
        public readonly int GridWidth;
        public readonly int GridHeight;
        public readonly int LevelNumber;
        public readonly int BestScore;
        public readonly LevelObjective Objective;

        public GameStarted(int gridWidth, int gridHeight, int levelNumber, int bestScore, LevelObjective objective)
        {
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            LevelNumber = levelNumber;
            BestScore = bestScore;
            Objective = objective;
        }
    }

    public readonly struct TimeChanged
    {
        public readonly float Remaining;
        public readonly float Total;

        public TimeChanged(float remaining, float total)
        {
            Remaining = remaining;
            Total = total;
        }

        public float Normalized => Total > 0f ? Remaining / Total : 0f;
    }

    // Only fired on a move-limited level. A timed level publishes TimeChanged instead.
    public readonly struct MovesChanged
    {
        public readonly int Remaining;
        public readonly int Total;

        public MovesChanged(int remaining, int total)
        {
            Remaining = remaining;
            Total = total;
        }

        public float Normalized => Total > 0 ? (float)Remaining / Total : 0f;
    }

    public readonly struct ScoreChanged
    {
        public readonly int Total;
        public readonly int Delta;

        public ScoreChanged(int total, int delta)
        {
            Total = total;
            Delta = delta;
        }
    }

    public readonly struct MatchCleared
    {
        public readonly IReadOnlyList<GridPos> Cells;
        public readonly int Cascade;
        public readonly int ChainId;

        // What this tier was worth. Carried here rather than left to be paired with the ScoreChanged
        // that precedes it, so a listener that wants to float a "+N" over the match does not have to
        // depend on the order two events happen to be fired in.
        public readonly int Points;

        public MatchCleared(IReadOnlyList<GridPos> cells, int cascade, int points, int chainId = 0)
        {
            Cells = cells;
            Cascade = cascade;
            Points = points;
            ChainId = chainId;
        }
    }

    // The board has stopped moving and the round is still running. Carries how deep the chain that
    // just finished got, so a listener can rate the cascade as a whole instead of stitching the
    // MatchCleared tiers back together itself.
    public readonly struct BoardSettled
    {
        public readonly int TopCascade;

        public BoardSettled(int topCascade)
        {
            TopCascade = topCascade;
        }

        // A chain of one tier is x1: the multiplier the player is shown counts tiers, not steps past
        // the first.
        public int Multiplier => TopCascade + 1;
    }

    public readonly struct SpecialCreated
    {
        public readonly GridPos Cell;
        public readonly PieceType Type;

        public SpecialCreated(GridPos cell, PieceType type)
        {
            Cell = cell;
            Type = type;
        }
    }

    // Raised by input, consumed by the game. Input never touches the board itself, so the same
    // request can come from a tap-tap pair, a drag, or a test.
    public readonly struct SwapRequested
    {
        public readonly GridPos From;
        public readonly GridPos To;

        public SwapRequested(GridPos from, GridPos to)
        {
            From = from;
            To = to;
        }
    }

    // Raised by input, consumed by the game. A move that spends a TNT without moving anything: the
    // second tap on one lights it where it stands.
    public readonly struct DetonateRequested
    {
        public readonly GridPos Cell;

        public DetonateRequested(GridPos cell)
        {
            Cell = cell;
        }
    }

    public readonly struct SwapRejected
    {
        public readonly GridPos From;
        public readonly GridPos To;

        public SwapRejected(GridPos from, GridPos to)
        {
            From = from;
            To = to;
        }
    }

    public readonly struct BoardShuffled
    {
        public readonly int PieceCount;

        public BoardShuffled(int pieceCount)
        {
            PieceCount = pieceCount;
        }
    }

    // The outcome and the objective it was judged against. Whether that score is a new best is not
    // here: it is a question about saved data, and the listener that owns the save file answers it.
    public readonly struct GameEnded
    {
        public readonly int Score;
        public readonly int LevelNumber;
        public readonly LevelOutcome Outcome;
        public readonly LevelObjective Objective;

        public GameEnded(int score, int levelNumber, LevelOutcome outcome, LevelObjective objective)
        {
            Score = score;
            LevelNumber = levelNumber;
            Outcome = outcome;
            Objective = objective;
        }

        public bool Cleared => Outcome == LevelOutcome.Cleared;
    }
}
