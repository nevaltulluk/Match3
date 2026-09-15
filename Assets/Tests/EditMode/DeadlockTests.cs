using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class DeadlockTests
    {
        private static Board DeadlockedBoard()
        {
            return BoardBuilder.Build(
                "ABCDEF",
                "BCDEFA",
                "CDEFAB",
                "DEFABC",
                "EFABCD",
                "FABCDE");
        }

        [Test]
        public void ALatinSquareHasNoLegalMove()
        {
            Board board = DeadlockedBoard();

            Assert.IsFalse(MatchFinder.HasAnyMatch(board, 3));
            Assert.IsFalse(PossibleMoveFinder.HasAnyMove(board, 3));
        }

        [Test]
        public void APlayableBoardReportsItsMoves()
        {
            Board board = BoardBuilder.Build(
                "CBC",
                "BCA",
                "AAB");

            Assert.IsTrue(PossibleMoveFinder.HasAnyMove(board, 3));
            Assert.IsTrue(PossibleMoveFinder.TryFindMove(board, 3, out GridPos a, out GridPos b));
            Assert.IsTrue(Board.IsAdjacent(a, b));
            CollectionAssert.IsNotEmpty(PossibleMoveFinder.FindAllMoves(board, 3));
        }

        [Test]
        public void ShufflingADeadlockedBoardMakesItPlayableAgain()
        {
            Board board = DeadlockedBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 6);

            ShuffleResolver.Shuffle(board, rules, new SeededRandom(17));

            Assert.IsFalse(MatchFinder.HasAnyMatch(board, rules.MinMatch), "A shuffle must not hand out a free match.");
            Assert.IsTrue(PossibleMoveFinder.HasAnyMove(board, rules.MinMatch));
            Assert.IsTrue(BoardBuilder.IsFull(board));
        }

        [Test]
        public void ShufflingKeepsTheSamePieces()
        {
            Board board = DeadlockedBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 6);

            ShuffleResolver.Shuffle(board, rules, new SeededRandom(23));

            for (byte color = 1; color <= 6; color++)
            {
                Assert.AreEqual(6, CountColor(board, color), $"Color {color} should still appear six times.");
            }
        }

        [Test]
        public void SnapshotCoversEveryCell()
        {
            Board board = DeadlockedBoard();
            List<Spawn> snapshot = new List<Spawn>();

            ShuffleResolver.Snapshot(board, snapshot);

            Assert.AreEqual(board.CellCount, snapshot.Count);
            foreach (Spawn spawn in snapshot)
            {
                Assert.AreEqual(board[spawn.Cell], spawn.Piece);
            }
        }

        [Test]
        public void ADeadEndAfterAMoveAppendsAShuffleStep()
        {
            Match3Rules rules = new Match3Rules
            {
                GridWidth = 4,
                GridHeight = 4,
                ColorCount = 5,
                MinMatch = 3,
                SpecialMatchLength = 4,
                PointsPerPiece = 10,
                CascadeBonus = 0.5f
            };

            Board board = BoardFiller.CreateInitialBoard(rules, new SeededRandom(1));
            Assert.IsTrue(PossibleMoveFinder.TryFindMove(board, rules.MinMatch, out GridPos a, out GridPos b));

            SwapOutcome outcome = SwapResolver.TrySwap(board, a, b, rules, new SeededRandom(38));

            ResolveStep shuffleStep = outcome.Steps.SingleOrDefault(step => step.IsShuffle);

            Assert.IsNotNull(shuffleStep, "This seed pair is supposed to dead-end and trigger a shuffle.");
            Assert.AreSame(outcome.Steps.Last(), shuffleStep, "The shuffle belongs at the end of the move.");
            Assert.AreEqual(board.CellCount, shuffleStep.ShuffledBoard.Count, "The step carries the whole new layout.");
            Assert.IsEmpty(shuffleStep.Cleared, "A shuffle clears nothing.");
            Assert.AreEqual(0, shuffleStep.ScoreDelta, "A shuffle is not worth points.");
            Assert.IsTrue(
                PossibleMoveFinder.HasAnyMove(board, rules.MinMatch),
                "The board must be playable again once the shuffle step is emitted.");

            foreach (Spawn spawn in shuffleStep.ShuffledBoard)
            {
                Assert.AreEqual(board[spawn.Cell], spawn.Piece);
            }
        }

        [Test]
        public void ResolveDeadlockFalseLeavesADeadBoardUnshuffled()
        {
            Match3Rules rules = new Match3Rules
            {
                GridWidth = 4,
                GridHeight = 4,
                ColorCount = 5,
                MinMatch = 3,
                SpecialMatchLength = 4,
                PointsPerPiece = 10,
                CascadeBonus = 0.5f
            };

            Board board = BoardFiller.CreateInitialBoard(rules, new SeededRandom(1));
            Assert.IsTrue(PossibleMoveFinder.TryFindMove(board, rules.MinMatch, out GridPos a, out GridPos b));

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                a,
                b,
                rules,
                new SeededRandom(38),
                resolveDeadlock: false);

            Assert.IsTrue(outcome.Valid);
            Assert.IsFalse(outcome.Steps.Any(step => step.IsShuffle));
            Assert.IsFalse(
                PossibleMoveFinder.HasAnyMove(board, rules.MinMatch),
                "This seed pair must still be dead when the resolver is told not to shuffle.");
        }

        [Test]
        public void CreateStepShufflesADeadBoardOnItsOwn()
        {
            Board board = DeadlockedBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 6);

            ResolveStep step = ShuffleResolver.CreateStep(board, rules, SeededRandom.ForShuffle(17), cascadeIndex: 3);

            Assert.IsTrue(step.IsShuffle);
            Assert.AreEqual(3, step.CascadeIndex);
            Assert.AreEqual(board.CellCount, step.ShuffledBoard.Count);
            Assert.IsTrue(PossibleMoveFinder.HasAnyMove(board, rules.MinMatch));
            foreach (Spawn spawn in step.ShuffledBoard)
            {
                Assert.AreEqual(board[spawn.Cell], spawn.Piece);
            }
        }

        [Test]
        public void ForShuffleDerivesADifferentStreamFromTheMasterSeed()
        {
            SeededRandom refill = new SeededRandom(9);
            SeededRandom shuffle = SeededRandom.ForShuffle(9);

            Assert.AreNotEqual(refill.Next(1000), shuffle.Next(1000));
        }

        private static int CountColor(Board board, byte color)
        {
            int count = 0;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (board[x, y].Color == color)
                    {
                        count++;
                    }
                }
            }

            return count;
        }
    }
}
