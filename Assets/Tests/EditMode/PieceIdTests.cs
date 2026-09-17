using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class PieceIdTests
    {
        [Test]
        public void EqualityIncludesId()
        {
            Piece left = new Piece(1, 3);
            Piece right = new Piece(99, 3);

            Assert.AreNotEqual(left, right, "Two reds in two cells are two different pieces.");
            Assert.IsTrue(left != right);
            Assert.AreEqual(left, new Piece(1, 3));
            Assert.AreEqual(left.GetHashCode(), new Piece(1, 3).GetHashCode());
            Assert.AreNotEqual(new Piece(1, 3, PieceType.Tnt), new Piece(1, 3));
        }

        [Test]
        public void SameKindComparesColourAndTypeOnly()
        {
            Piece left = new Piece(1, 3);
            Piece right = new Piece(99, 3);

            Assert.IsTrue(left.SameKind(right), "Matching is a question about colour, not identity.");
            Assert.IsFalse(left.SameKind(new Piece(1, 3, PieceType.Tnt)));
            Assert.IsFalse(left.SameKind(new Piece(1, 4)));
        }

        [Test]
        public void FilledBoardAssignsUniqueIds()
        {
            Board board = BoardFiller.CreateInitialBoard(
                new Match3Rules { GridWidth = 8, GridHeight = 8, ColorCount = 5, MinMatch = 3 },
                new SeededRandom(12));

            HashSet<int> ids = BoardBuilder.OccupiedIds(board);

            Assert.AreEqual(board.CellCount, ids.Count);
            Assert.IsFalse(ids.Contains(Piece.NoId));
        }

        [Test]
        public void BuiltBoardAssignsUniqueIds()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");

            HashSet<int> ids = BoardBuilder.OccupiedIds(board);

            Assert.AreEqual(4, ids.Count);
            Assert.IsTrue(board[0, 0].HasId);
        }

        [Test]
        public void CloneCarriesTheIdAllocator()
        {
            Board board = BoardBuilder.Build("AB");
            Board clone = board.Clone();

            int nextOnOriginal = board.NextPieceId();
            int nextOnClone = clone.NextPieceId();

            Assert.AreEqual(nextOnOriginal, nextOnClone);
        }

        [Test]
        public void SwapKeepsIdsWithThePieces()
        {
            Board board = BoardBuilder.Build(
                "AB",
                "CD");
            int bottomLeft = board[0, 0].Id;
            int bottomRight = board[1, 0].Id;

            board.Swap(new GridPos(0, 0), new GridPos(1, 0));

            Assert.AreEqual(bottomRight, board[0, 0].Id);
            Assert.AreEqual(bottomLeft, board[1, 0].Id);
        }

        [Test]
        public void GravityKeepsIdsWithTheFallingPieces()
        {
            Board board = BoardBuilder.Build(
                "ABC",
                "B.C",
                "C.A",
                "ABC");
            int fallingId = board[1, 3].Id;

            CollapseResolver.Collapse(
                board,
                BoardBuilder.RulesFor(board),
                new SeededRandom(1),
                new List<Fall>(),
                new List<Spawn>());

            Assert.AreEqual(fallingId, board[1, 1].Id);
        }

        [Test]
        public void RefillMintsNewIds()
        {
            Board board = BoardBuilder.Build(
                "ABC",
                "B.C",
                "C.A",
                "ABC");
            HashSet<int> before = BoardBuilder.OccupiedIds(board);
            List<Spawn> spawns = new List<Spawn>();

            CollapseResolver.Collapse(
                board,
                BoardBuilder.RulesFor(board),
                new SeededRandom(1),
                new List<Fall>(),
                spawns);

            Assert.IsNotEmpty(spawns);
            foreach (Spawn spawn in spawns)
            {
                Assert.IsTrue(spawn.Piece.HasId);
                Assert.IsFalse(before.Contains(spawn.Piece.Id), "A refill must not reuse an id that is still on the board.");
                Assert.AreEqual(spawn.Piece.Id, board[spawn.Cell].Id);
            }

            Assert.AreEqual(board.CellCount, BoardBuilder.OccupiedIds(board).Count);
        }

        [Test]
        public void ShuffleKeepsIdsWithThePieces()
        {
            Board board = BoardBuilder.Build(
                "ABCDEF",
                "BCDEFA",
                "CDEFAB",
                "DEFABC",
                "EFABCD",
                "FABCDE");
            HashSet<int> before = BoardBuilder.OccupiedIds(board);

            ShuffleResolver.Shuffle(board, BoardBuilder.RulesFor(board, colorCount: 6), new SeededRandom(17));

            CollectionAssert.AreEquivalent(before, BoardBuilder.OccupiedIds(board));
        }

        [Test]
        public void CreatingATntMintsANewIdAndReportsTheReplacedOne()
        {
            Board board = BoardBuilder.Build(
                "CDECD",
                "DECDE",
                "ECDEB",
                "CBADC",
                "AABAC");
            int replacedId = board[2, 1].Id;

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                new GridPos(2, 0),
                new GridPos(2, 1),
                BoardBuilder.RulesFor(board),
                new SeededRandom(4));

            SpecialCreation special = outcome.Steps[0].SpecialsCreated.Single();

            Assert.AreEqual(replacedId, special.ReplacedId);
            Assert.AreNotEqual(replacedId, special.Piece.Id);
            Assert.IsTrue(special.Piece.HasId);
            Assert.AreEqual(special.Piece.Id, board[2, 0].Id);
            Assert.AreEqual(PieceType.Tnt, board[2, 0].Type);
        }
    }
}
