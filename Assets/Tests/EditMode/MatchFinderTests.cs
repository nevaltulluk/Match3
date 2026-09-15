using System.Collections.Generic;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class MatchFinderTests
    {
        [Test]
        public void FindsHorizontalRun()
        {
            Board board = BoardBuilder.Build(
                "BCDE",
                "CDEB",
                "AAAB",
                "BCDE");

            List<MatchGroup> groups = MatchFinder.Find(board, 3);

            Assert.AreEqual(1, groups.Count);
            Assert.AreEqual(3, groups[0].Length);
            Assert.IsFalse(groups[0].IsIntersection);
            CollectionAssert.AreEquivalent(
                new[] { new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1) },
                groups[0].Cells);
        }

        [Test]
        public void FindsVerticalRun()
        {
            Board board = BoardBuilder.Build(
                "BCDE",
                "CADB",
                "DABC",
                "EACD");

            List<MatchGroup> groups = MatchFinder.Find(board, 3);

            Assert.AreEqual(1, groups.Count);
            Assert.AreEqual(3, groups[0].Length);
            CollectionAssert.AreEquivalent(
                new[] { new GridPos(1, 0), new GridPos(1, 1), new GridPos(1, 2) },
                groups[0].Cells);
        }

        [Test]
        public void MergesCrossingRunsIntoOneLShapedGroup()
        {
            Board board = BoardBuilder.Build(
                "ABCD",
                "ABCD",
                "AAAB",
                "BCDC");

            List<MatchGroup> groups = MatchFinder.Find(board, 3);

            Assert.AreEqual(1, groups.Count, "The crossing runs should merge into a single group.");
            Assert.IsTrue(groups[0].IsIntersection);
            Assert.AreEqual(3, groups[0].Length);
            Assert.AreEqual(5, groups[0].Cells.Count, "The shared corner must not be counted twice.");
            CollectionAssert.AreEquivalent(
                new[]
                {
                    new GridPos(0, 1), new GridPos(1, 1), new GridPos(2, 1),
                    new GridPos(0, 2), new GridPos(0, 3)
                },
                groups[0].Cells);
        }

        [Test]
        public void IgnoresRunsShorterThanMinMatch()
        {
            Board board = BoardBuilder.Build(
                "ABCD",
                "AABC",
                "BCDA",
                "CDAB");

            Assert.IsEmpty(MatchFinder.Find(board, 3));
            Assert.IsFalse(MatchFinder.HasAnyMatch(board, 3));
        }

        [Test]
        public void EmptyCellsNeverMatch()
        {
            Board board = BoardBuilder.Build(
                "....",
                "....",
                "....",
                "ABCD");

            Assert.IsEmpty(MatchFinder.Find(board, 3));
        }

        [Test]
        public void FindsSeparateGroupsSeparately()
        {
            Board board = BoardBuilder.Build(
                "AAAB",
                "CDEB",
                "BBBC",
                "CDEA");

            List<MatchGroup> groups = MatchFinder.Find(board, 3);

            Assert.AreEqual(2, groups.Count);
        }

        [Test]
        public void WouldMatchAtDetectsASplitRun()
        {
            Board board = BoardBuilder.Build(
                "BCDE",
                "CDEB",
                "ABAC",
                "BCDE");

            Assert.IsTrue(MatchFinder.WouldMatchAt(board, new GridPos(1, 1), 1, 3), "A fills the A_A gap.");
            Assert.IsFalse(MatchFinder.WouldMatchAt(board, new GridPos(1, 1), 4, 3));
        }
    }
}
