namespace Match3.Core
{
    public static class BoardFiller
    {
        private const int MaxFillAttempts = 50;

        public static Board CreateInitialBoard(Match3Rules rules, IRandomSource random)
        {
            Board board = null;

            for (int attempt = 0; attempt < MaxFillAttempts; attempt++)
            {
                board = FillWithoutMatches(rules, random);

                if (PossibleMoveFinder.HasAnyMove(board, rules.MinMatch) || TryUnlock(board, rules))
                {
                    return board;
                }
            }

            return board;
        }

        public static Board FillWithoutMatches(Match3Rules rules, IRandomSource random)
        {
            Board board = new Board(rules.GridWidth, rules.GridHeight);

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GridPos cell = new GridPos(x, y);
                    board[cell] = new Piece(board.NextPieceId(), ColorPicker.PickNonMatching(board, cell, rules, random));
                }
            }

            return board;
        }

        private static bool TryUnlock(Board board, Match3Rules rules)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece original = board[x, y];

                    for (byte color = 1; color <= rules.ColorCount; color++)
                    {
                        if (color == original.Color)
                        {
                            continue;
                        }

                        board[x, y] = new Piece(board.NextPieceId(), color);

                        if (!MatchFinder.HasAnyMatch(board, rules.MinMatch)
                            && PossibleMoveFinder.HasAnyMove(board, rules.MinMatch))
                        {
                            return true;
                        }
                    }

                    board[x, y] = original;
                }
            }

            return false;
        }
    }
}
