using System.Collections.Generic;
using Match3.Core;

namespace Code
{
    public readonly struct GameStarted
    {
        public readonly int GridWidth;
        public readonly int GridHeight;
        public readonly float RoundSeconds;

        public GameStarted(int gridWidth, int gridHeight, float roundSeconds)
        {
            GridWidth = gridWidth;
            GridHeight = gridHeight;
            RoundSeconds = roundSeconds;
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

        public MatchCleared(IReadOnlyList<GridPos> cells, int cascade, int chainId = 0)
        {
            Cells = cells;
            Cascade = cascade;
            ChainId = chainId;
        }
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

    public readonly struct GameEnded
    {
        public readonly int Score;
        public readonly bool IsNewBest;

        public GameEnded(int score, bool isNewBest)
        {
            Score = score;
            IsNewBest = isNewBest;
        }
    }
}
