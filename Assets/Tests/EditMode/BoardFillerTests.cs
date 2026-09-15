using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class BoardFillerTests
    {
        private static Match3Rules Rules()
        {
            return new Match3Rules { GridWidth = 8, GridHeight = 8, ColorCount = 5, MinMatch = 3 };
        }

        [Test]
        public void InitialBoardIsCompletelyFilledWithValidColors()
        {
            Match3Rules rules = Rules();
            Board board = BoardFiller.CreateInitialBoard(rules, new SeededRandom(12));

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = board[x, y];
                    Assert.IsFalse(piece.IsEmpty);
                    Assert.AreEqual(PieceType.Normal, piece.Type, "A round starts without power-ups on the board.");
                    Assert.LessOrEqual(piece.Color, rules.ColorCount);
                }
            }
        }

        [Test]
        public void InitialBoardStartsSettledAndPlayable()
        {
            Match3Rules rules = Rules();

            for (int seed = 1; seed <= 30; seed++)
            {
                Board board = BoardFiller.CreateInitialBoard(rules, new SeededRandom(seed));

                Assert.IsFalse(
                    MatchFinder.HasAnyMatch(board, rules.MinMatch),
                    $"Seed {seed} started with a match already on the board.");
                Assert.IsTrue(
                    PossibleMoveFinder.HasAnyMove(board, rules.MinMatch),
                    $"Seed {seed} started with no legal move.");
            }
        }

        [Test]
        public void SameSeedProducesTheSameBoard()
        {
            Match3Rules rules = Rules();

            Board first = BoardFiller.CreateInitialBoard(rules, new SeededRandom(2024));
            Board second = BoardFiller.CreateInitialBoard(rules, new SeededRandom(2024));

            for (int y = 0; y < first.Height; y++)
            {
                for (int x = 0; x < first.Width; x++)
                {
                    Assert.AreEqual(first[x, y], second[x, y], $"Cell ({x}, {y}) differs between two identical seeds.");
                    Assert.AreEqual(first[x, y].Id, second[x, y].Id, $"Id at ({x}, {y}) should also be reproducible from the seed.");
                }
            }
        }
    }
}
