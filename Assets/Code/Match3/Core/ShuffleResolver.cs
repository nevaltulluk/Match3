using System.Collections.Generic;

namespace Match3.Core
{
    public static class ShuffleResolver
    {
        private const int MaxShuffleAttempts = 50;

        public static void Shuffle(Board board, Match3Rules rules, IRandomSource random)
        {
            List<GridPos> cells = new List<GridPos>();
            List<Piece> pieces = new List<Piece>();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (board[x, y].IsEmpty)
                    {
                        continue;
                    }

                    cells.Add(new GridPos(x, y));
                    pieces.Add(board[x, y]);
                }
            }

            for (int attempt = 0; attempt < MaxShuffleAttempts; attempt++)
            {
                FisherYates(pieces, random);

                for (int i = 0; i < cells.Count; i++)
                {
                    board[cells[i]] = pieces[i];
                }

                if (!MatchFinder.HasAnyMatch(board, rules.MinMatch)
                    && PossibleMoveFinder.HasAnyMove(board, rules.MinMatch))
                {
                    return;
                }
            }

            CopyFrom(board, BoardFiller.CreateInitialBoard(rules, random));
        }

        public static ResolveStep CreateStep(Board board, Match3Rules rules, IRandomSource random, int cascadeIndex)
        {
            Shuffle(board, rules, random);

            ResolveStep step = new ResolveStep
            {
                CascadeIndex = cascadeIndex,
                IsShuffle = true
            };

            Snapshot(board, step.ShuffledBoard);
            return step;
        }

        public static void Snapshot(Board board, List<Spawn> into)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    into.Add(new Spawn(new GridPos(x, y), board[x, y]));
                }
            }
        }

        private static void FisherYates(List<Piece> pieces, IRandomSource random)
        {
            for (int i = pieces.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (pieces[i], pieces[j]) = (pieces[j], pieces[i]);
            }
        }

        private static void CopyFrom(Board board, Board source)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = source[x, y];
                    board[x, y] = piece.IsEmpty
                        ? Piece.Empty
                        : new Piece(board.NextPieceId(), piece.Color, piece.Type);
                }
            }
        }
    }
}
