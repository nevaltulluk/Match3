using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class CollapseResolverTests
    {
        [Test]
        public void PiecesFallIntoTheHolesBelowThem()
        {
            Board board = BoardBuilder.Build(
                "ABC",
                "B.C",
                "C.A",
                "ABC");
            Match3Rules rules = BoardBuilder.RulesFor(board);

            List<Fall> falls = new List<Fall>();
            List<Spawn> spawns = new List<Spawn>();
            CollapseResolver.Collapse(board, rules, new SeededRandom(1), falls, spawns);

            Assert.AreEqual(1, falls.Count);
            Assert.AreEqual(new GridPos(1, 3), falls[0].From);
            Assert.AreEqual(new GridPos(1, 1), falls[0].To);
            Assert.AreEqual(2, falls[0].Distance);
        }

        [Test]
        public void EachColumnRefillsExactlyItsHoles()
        {
            Board board = BoardBuilder.Build(
                "ABCD",
                "B.CD",
                "C.A.",
                "ABCD");
            Match3Rules rules = BoardBuilder.RulesFor(board);

            List<Fall> falls = new List<Fall>();
            List<Spawn> spawns = new List<Spawn>();
            CollapseResolver.Collapse(board, rules, new SeededRandom(7), falls, spawns);

            Assert.AreEqual(3, spawns.Count, "Three holes means three new pieces.");
            Assert.AreEqual(2, spawns.Count(spawn => spawn.Cell.X == 1));
            Assert.AreEqual(1, spawns.Count(spawn => spawn.Cell.X == 3));
            Assert.AreEqual(3, falls.Count);
            Assert.AreEqual(1, falls.Count(fall => fall.From.X == 1));
            Assert.AreEqual(2, falls.Count(fall => fall.From.X == 3));
            Assert.IsTrue(BoardBuilder.IsFull(board), "The board must be full once the collapse finishes.");
        }

        [Test]
        public void SpawnsLandOnTopOfTheirColumn()
        {
            Board board = BoardBuilder.Build(
                "...",
                "...",
                "ABC",
                "BCA");
            Match3Rules rules = BoardBuilder.RulesFor(board);

            List<Fall> falls = new List<Fall>();
            List<Spawn> spawns = new List<Spawn>();
            CollapseResolver.Collapse(board, rules, new SeededRandom(3), falls, spawns);

            Assert.IsEmpty(falls, "Nothing was floating, so nothing should fall.");
            Assert.AreEqual(6, spawns.Count);
            Assert.IsTrue(spawns.All(spawn => spawn.Cell.Y >= 2));
        }

        [Test]
        public void RefillNeverLandsAlreadyMatched()
        {
            Match3Rules rules = new Match3Rules { GridWidth = 8, GridHeight = 8, ColorCount = 5, MinMatch = 3 };

            for (int seed = 1; seed <= 25; seed++)
            {
                Board board = new Board(rules.GridWidth, rules.GridHeight);
                CollapseResolver.Collapse(board, rules, new SeededRandom(seed), new List<Fall>(), new List<Spawn>());

                Assert.IsFalse(
                    MatchFinder.HasAnyMatch(board, rules.MinMatch),
                    $"Seed {seed} refilled straight into a match, which would hand out a free cascade.");
            }
        }
    }
}
