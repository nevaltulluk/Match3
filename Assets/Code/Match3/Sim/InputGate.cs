using Match3.Core;

namespace Match3.Sim
{
    // Decides whether a swap is legal right now, one cell at a time rather than one board at a
    // time. See Docs/ADR/0005-per-cell-input-gate.md.
    public sealed class InputGate
    {
        private readonly PieceTracker _tracker;

        public InputGate(PieceTracker tracker)
        {
            _tracker = tracker;
        }

        // At 1, one cascade in flight refuses every cell - the classic single-chain state machine.
        // At 2 or more this clause stops vetoing and the per-cell checks below become the answer,
        // which is what lets a settled pair be swapped while something else is still falling.
        public int MaxActiveChains { get; set; } = 1;

        public bool IsCellStable(Board board, GridPos cell)
        {
            return board.InBounds(cell)
                   && !board[cell].IsEmpty
                   && _tracker.TrySettledAt(cell, out int shownId)
                   && board[cell].Id == shownId;
        }

        public bool CanSwap(Board board, GridPos a, GridPos b, int activeChains)
        {
            return activeChains < MaxActiveChains
                   && Board.IsAdjacent(a, b)
                   && IsCellStable(board, a)
                   && IsCellStable(board, b);
        }

        // Lighting a TNT in place is the same question minus the neighbour: one cell, showing what
        // the board says it is showing.
        public bool CanDetonate(Board board, GridPos cell, int activeChains)
        {
            return activeChains < MaxActiveChains && IsCellStable(board, cell);
        }
    }
}
