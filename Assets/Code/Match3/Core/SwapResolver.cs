using System.Collections.Generic;

namespace Match3.Core
{
    public static class SwapResolver
    {
        public static SwapOutcome TrySwap(
            Board board,
            GridPos a,
            GridPos b,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock = true,
            IRandomSource shuffleRandom = null)
        {
            if (!board.InBounds(a) || !board.InBounds(b) || !Board.IsAdjacent(a, b))
            {
                return SwapOutcome.Rejected;
            }

            board.Swap(a, b);

            List<MatchGroup> groups = MatchFinder.Find(board, rules.MinMatch);
            bool detonateSwappedTnts = board[a].Type == PieceType.Tnt || board[b].Type == PieceType.Tnt;

            // A TNT is its own match: swapping it onto any neighbour is enough to light the fuse.
            if (groups.Count == 0 && !detonateSwappedTnts)
            {
                board.Swap(a, b);
                return SwapOutcome.Rejected;
            }

            return TierResolver.RunCascade(
                board,
                groups,
                a,
                b,
                detonateSwappedTnts,
                rules,
                random,
                resolveDeadlock,
                shuffleRandom);
        }
    }
}
