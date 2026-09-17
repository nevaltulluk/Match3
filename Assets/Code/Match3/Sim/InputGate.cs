using Match3.Core;

namespace Match3.Sim
{
    // Decides whether a swap is legal right now. The whole test is "does the piece the view is
    // showing at this cell still match the board", which is strictly stronger than asking
    // whether anything is moving: a cell mid-pop that gravity has already refilled, a spawn
    // still sliding down from off-board, and a freshly morphed TNT are all motionless desyncs
    // that the id compare catches. It is also self-maintaining, so the bottom of the board -
    // which settles first - becomes playable soonest with no in-flight set to shrink.
    public sealed class InputGate
    {
        private readonly PieceTracker _tracker;

        public InputGate(PieceTracker tracker)
        {
            _tracker = tracker;
        }

        // Ships at 1, which makes Draining reject every input and reproduces the classic
        // single-chain state machine exactly. Raising it is all concurrent input needs.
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
