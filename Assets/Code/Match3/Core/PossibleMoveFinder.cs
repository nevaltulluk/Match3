using System.Collections.Generic;

namespace Match3.Core
{
    public static class PossibleMoveFinder
    {
        public static bool HasAnyMove(Board board, int minMatch) => TryFindMove(board, minMatch, out _, out _);

        public static bool TryFindMove(Board board, int minMatch, out GridPos a, out GridPos b)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GridPos from = new GridPos(x, y);

                    if (x + 1 < board.Width && CreatesMatch(board, minMatch, from, new GridPos(x + 1, y)))
                    {
                        a = from;
                        b = new GridPos(x + 1, y);
                        return true;
                    }

                    if (y + 1 < board.Height && CreatesMatch(board, minMatch, from, new GridPos(x, y + 1)))
                    {
                        a = from;
                        b = new GridPos(x, y + 1);
                        return true;
                    }
                }
            }

            a = default;
            b = default;
            return false;
        }

        public static List<GridPos[]> FindAllMoves(Board board, int minMatch)
        {
            List<GridPos[]> moves = new List<GridPos[]>();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GridPos from = new GridPos(x, y);

                    if (x + 1 < board.Width && CreatesMatch(board, minMatch, from, new GridPos(x + 1, y)))
                    {
                        moves.Add(new[] { from, new GridPos(x + 1, y) });
                    }

                    if (y + 1 < board.Height && CreatesMatch(board, minMatch, from, new GridPos(x, y + 1)))
                    {
                        moves.Add(new[] { from, new GridPos(x, y + 1) });
                    }
                }
            }

            return moves;
        }

        private static bool CreatesMatch(Board board, int minMatch, GridPos a, GridPos b)
        {
            if (board[a].IsEmpty || board[b].IsEmpty)
            {
                return false;
            }

            // Lighting a TNT does not need a colour line. Any neighbour is a legal fuse.
            if (board[a].Type == PieceType.Tnt || board[b].Type == PieceType.Tnt)
            {
                return true;
            }

            if (board[a].Color == board[b].Color)
            {
                return false;
            }

            board.Swap(a, b);
            bool matched = MatchFinder.HasAnyMatch(board, minMatch);
            board.Swap(a, b);
            return matched;
        }
    }
}
