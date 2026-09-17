namespace Match3.Core
{
    // Lighting a TNT where it stands. Swapping one onto a neighbour already sets it off, but that
    // costs the player a neighbour they may want and needs a legal cell to swap into, so a TNT in a
    // corner can end up unspendable. A deliberate second tap is a move in its own right: nothing
    // changes places, the fuse is simply lit, and the cascade that follows is the swap's cascade.
    public static class DetonationResolver
    {
        public static SwapOutcome TryDetonate(
            Board board,
            GridPos cell,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock = true,
            IRandomSource shuffleRandom = null)
        {
            if (!board.InBounds(cell) || board[cell].Type != PieceType.Tnt)
            {
                return SwapOutcome.Rejected;
            }

            // The cell is handed over as the touched one so the fuse has something to light. It can
            // never claim a TNT the tier creates - that only ever lands on a normal piece.
            return TierResolver.RunCascade(
                board,
                MatchFinder.Find(board, rules.MinMatch),
                cell,
                null,
                lightTouchedTnts: true,
                rules,
                random,
                resolveDeadlock,
                shuffleRandom);
        }
    }
}
