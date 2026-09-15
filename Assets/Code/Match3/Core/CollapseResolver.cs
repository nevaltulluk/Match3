using System.Collections.Generic;

namespace Match3.Core
{
    public static class CollapseResolver
    {
        public static void Collapse(
            Board board,
            Match3Rules rules,
            IRandomSource random,
            List<Fall> falls,
            List<Spawn> spawns)
        {
            for (int x = 0; x < board.Width; x++)
            {
                CollapseColumn(board, x, falls);
                RefillColumn(board, x, rules, random, spawns);
            }
        }

        private static void CollapseColumn(Board board, int x, List<Fall> falls)
        {
            int writeY = 0;

            for (int y = 0; y < board.Height; y++)
            {
                Piece piece = board[x, y];
                if (piece.IsEmpty)
                {
                    continue;
                }

                if (writeY != y)
                {
                    board[x, writeY] = piece;
                    board[x, y] = Piece.Empty;
                    falls.Add(new Fall(new GridPos(x, y), new GridPos(x, writeY)));
                }

                writeY++;
            }
        }

        private static void RefillColumn(
            Board board,
            int x,
            Match3Rules rules,
            IRandomSource random,
            List<Spawn> spawns)
        {
            for (int y = 0; y < board.Height; y++)
            {
                if (!board[x, y].IsEmpty)
                {
                    continue;
                }

                GridPos cell = new GridPos(x, y);
                Piece piece = new Piece(board.NextPieceId(), ColorPicker.PickNonMatching(board, cell, rules, random));
                board[cell] = piece;
                spawns.Add(new Spawn(cell, piece));
            }
        }
    }
}
