using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class BoardTests
    {
        [Test]
        public void RowZeroIsTheBottomRow()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");

            Assert.AreEqual(3, board[0, 0].Color, "C is bottom left.");
            Assert.AreEqual(1, board[0, 1].Color, "A is top left.");
        }

        [Test]
        public void SwapExchangesTwoCells()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");

            board.Swap(new GridPos(0, 0), new GridPos(1, 0));

            Assert.AreEqual(4, board[0, 0].Color);
            Assert.AreEqual(3, board[1, 0].Color);
        }

        [Test]
        public void OnlyOrthogonalNeighboursAreAdjacent()
        {
            Assert.IsTrue(Board.IsAdjacent(new GridPos(1, 1), new GridPos(1, 2)));
            Assert.IsTrue(Board.IsAdjacent(new GridPos(1, 1), new GridPos(0, 1)));
            Assert.IsFalse(Board.IsAdjacent(new GridPos(1, 1), new GridPos(2, 2)), "Diagonals are not adjacent.");
            Assert.IsFalse(Board.IsAdjacent(new GridPos(1, 1), new GridPos(1, 3)));
            Assert.IsFalse(Board.IsAdjacent(new GridPos(1, 1), new GridPos(1, 1)));
        }

        [Test]
        public void CloneDoesNotShareStorage()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");
            Board clone = board.Clone();

            clone[0, 0] = new Piece(5);

            Assert.AreEqual(3, board[0, 0].Color);
            Assert.AreEqual(5, clone[0, 0].Color);
        }

        [Test]
        public void TntPiecesParseWithTheirColor()
        {
            Board board = BoardBuilder.Build("aB");

            Assert.AreEqual(1, board[0, 0].Color);
            Assert.AreEqual(PieceType.Tnt, board[0, 0].Type);
            Assert.AreEqual(PieceType.Normal, board[1, 0].Type);
        }

        [Test]
        public void CloneCarriesTheNextPieceId()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");
            Board clone = board.Clone();

            Assert.AreEqual(board.NextPieceId(), clone.NextPieceId());
        }

        [Test]
        public void SeededRandomIsRepeatableAndInRange()
        {
            SeededRandom first = new SeededRandom(5);
            SeededRandom second = new SeededRandom(5);

            for (int i = 0; i < 100; i++)
            {
                int value = first.Next(5);
                Assert.AreEqual(value, second.Next(5));
                Assert.GreaterOrEqual(value, 0);
                Assert.Less(value, 5);
            }
        }
    }
}
