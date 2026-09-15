using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class SwapResolverTests
    {
        [Test]
        public void NonAdjacentSwapIsRejected()
        {
            Board board = SettledBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 4);
            Piece before = board[2, 0];

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(0, 0), new GridPos(2, 0), rules, new SeededRandom(1));

            Assert.IsFalse(outcome.Valid);
            Assert.IsEmpty(outcome.Steps);
            Assert.AreEqual(before, board[2, 0], "A rejected swap must leave the board untouched.");
        }

        [Test]
        public void DiagonalSwapIsRejected()
        {
            Board board = SettledBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 4);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(0, 0), new GridPos(1, 1), rules, new SeededRandom(1));

            Assert.IsFalse(outcome.Valid);
        }

        [Test]
        public void SwapThatMatchesNothingIsRejectedAndRolledBack()
        {
            Board board = SettledBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board, colorCount: 4);
            Piece a = board[0, 0];
            Piece b = board[1, 0];

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(0, 0), new GridPos(1, 0), rules, new SeededRandom(1));

            Assert.IsFalse(outcome.Valid);
            Assert.AreEqual(0, outcome.TotalScore);
            Assert.AreEqual(a, board[0, 0]);
            Assert.AreEqual(b, board[1, 0]);
        }

        [Test]
        public void ValidSwapClearsTheMatchAndLeavesTheBoardFull()
        {
            Board board = CascadeBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(3, 2), rules, new SeededRandom(11));

            Assert.IsTrue(outcome.Valid);
            Assert.IsTrue(BoardBuilder.IsFull(board));
            Assert.IsFalse(MatchFinder.HasAnyMatch(board, rules.MinMatch), "The cascade must run until the board settles.");
        }

        [Test]
        public void CascadeStepsAreOrderedAndScoredByTier()
        {
            Board board = CascadeBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(3, 2), rules, new SeededRandom(11));

            List<ResolveStep> tiers = outcome.Steps.Where(step => !step.IsShuffle).ToList();

            Assert.AreEqual(2, tiers.Count, "The vertical match should knock a horizontal one into place.");
            Assert.AreEqual(0, tiers[0].CascadeIndex);
            Assert.AreEqual(1, tiers[1].CascadeIndex);

            CollectionAssert.AreEquivalent(
                new[] { new GridPos(2, 0), new GridPos(2, 1), new GridPos(2, 2) },
                tiers[0].Cleared);
            CollectionAssert.AreEquivalent(
                new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(3, 0) },
                tiers[1].Cleared);

            Assert.AreEqual(30, tiers[0].ScoreDelta, "3 pieces at 10 points, no multiplier on the player's own tier.");
            Assert.AreEqual(45, tiers[1].ScoreDelta, "The same 3 pieces one tier deeper carry a 1.5x multiplier.");
            Assert.AreEqual(75, outcome.TotalScore);
        }

        [Test]
        public void ClearedColumnFallsAndRefillsInTheSameStep()
        {
            Board board = CascadeBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(3, 2), rules, new SeededRandom(11));
            ResolveStep first = outcome.Steps[0];

            Assert.AreEqual(3, first.Falls.Count, "The three pieces above the cleared column drop down.");
            Assert.IsTrue(first.Falls.All(fall => fall.From.X == 2));
            Assert.AreEqual(3, first.Spawns.Count);
            Assert.IsTrue(first.Spawns.All(spawn => spawn.Cell.X == 2 && spawn.Cell.Y >= 3));
        }

        [Test]
        public void StepsAreEmittedInCascadeOrder()
        {
            Board board = BoardFiller.CreateInitialBoard(
                new Match3Rules { GridWidth = 8, GridHeight = 8, ColorCount = 5, MinMatch = 3 },
                new SeededRandom(99));
            Match3Rules rules = BoardBuilder.RulesFor(board);

            Assert.IsTrue(PossibleMoveFinder.TryFindMove(board, rules.MinMatch, out GridPos a, out GridPos b));
            SwapOutcome outcome = SwapResolver.TrySwap(board, a, b, rules, new SeededRandom(5));

            Assert.IsTrue(outcome.Valid);

            int expected = 0;
            foreach (ResolveStep step in outcome.Steps)
            {
                Assert.AreEqual(expected, step.CascadeIndex);
                expected++;
            }

            Assert.AreEqual(outcome.Steps.Sum(step => step.ScoreDelta), outcome.TotalScore);
        }

        private static Board SettledBoard()
        {
            return BoardBuilder.Build(
                "ABCD",
                "BCDA",
                "CDAB",
                "DABC");
        }

        private static Board CascadeBoard()
        {
            return BoardBuilder.Build(
                "ABCDE",
                "CDAEB",
                "ABECD",
                "DADCB",
                "ABCAD",
                "BECED");
        }
    }
}
