using System.Linq;
using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class TntTests
    {
        [Test]
        public void FourInARowCreatesATntOnTheSwappedCell()
        {
            Board board = FourMatchBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 0), new GridPos(2, 1), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.IsTrue(outcome.Valid);
            Assert.AreEqual(1, first.SpecialsCreated.Count);
            Assert.AreEqual(new GridPos(2, 0), first.SpecialsCreated[0].Cell);
            Assert.AreEqual(PieceType.Tnt, first.SpecialsCreated[0].Type);
            Assert.AreEqual(1, first.SpecialsCreated[0].Piece.Color, "The TNT keeps the color of the match it came from.");
            Assert.AreNotEqual(Piece.NoId, first.SpecialsCreated[0].Piece.Id);
            Assert.AreNotEqual(first.SpecialsCreated[0].ReplacedId, first.SpecialsCreated[0].Piece.Id);

            CollectionAssert.DoesNotContain(first.Cleared, new GridPos(2, 0), "The cell that becomes a TNT survives.");
            Assert.AreEqual(3, first.Cleared.Count);
            Assert.AreEqual(PieceType.Tnt, board[2, 0].Type, "The TNT stays on the board for later.");
        }

        [Test]
        public void FourInARowScoresTheLengthBonus()
        {
            Board board = FourMatchBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 0), new GridPos(2, 1), rules, new SeededRandom(4));

            Assert.AreEqual(3 * 10 + rules.LongMatchBonus, outcome.Steps[0].ScoreDelta);
        }

        [Test]
        public void ThreeInARowCreatesNoSpecial()
        {
            Board board = TntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(2, 3), rules, new SeededRandom(4));

            Assert.IsEmpty(outcome.Steps[0].SpecialsCreated);
        }

        [Test]
        public void SwappingATntWithAnyNeighbourDetonatesIt()
        {
            Board board = IsolatedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 3), new GridPos(1, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.IsTrue(outcome.Valid, "A TNT does not need a colour line to go off.");
            Assert.AreEqual(1, first.Detonations.Count);
            Assert.AreEqual(new GridPos(1, 3), first.Detonations[0].Origin, "The fuse is the TNT's cell after the swap.");
            Assert.AreEqual(8, first.Detonations[0].Affected.Count);
            CollectionAssert.Contains(first.Cleared, new GridPos(1, 3));
            CollectionAssert.Contains(first.Cleared, new GridPos(2, 3), "The piece it swapped with sits in the blast.");
        }

        [Test]
        public void TappingATntDetonatesItWhereItStands()
        {
            Board board = IsolatedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = DetonationResolver.TryDetonate(board, new GridPos(2, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.IsTrue(outcome.Valid, "A TNT can be spent without moving anything.");
            Assert.AreEqual(1, first.Detonations.Count);
            Assert.AreEqual(new GridPos(2, 3), first.Detonations[0].Origin, "The fuse is the tapped cell itself.");
            Assert.AreEqual(8, first.Detonations[0].Affected.Count);
            CollectionAssert.Contains(first.Cleared, new GridPos(2, 3), "The TNT goes with its own blast.");
            Assert.AreEqual(9, first.Cleared.Count, "The TNT plus the eight cells around it.");
            Assert.IsEmpty(first.SpecialsCreated, "Lighting a TNT is not a match, so it earns no new one.");
        }

        [Test]
        public void TappingATntScoresEveryCellItTakesOut()
        {
            Board board = IsolatedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = DetonationResolver.TryDetonate(board, new GridPos(2, 3), rules, new SeededRandom(4));

            Assert.AreEqual(9 * 10, outcome.Steps[0].ScoreDelta);
        }

        [Test]
        public void TappingATntChainsIntoTheNextOneJustLikeAMatchDoes()
        {
            Board board = ChainedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = DetonationResolver.TryDetonate(board, new GridPos(2, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.AreEqual(2, first.Detonations.Count, "The second TNT goes off inside the same step.");
            Assert.AreEqual(new GridPos(2, 3), first.Detonations[0].Origin);
            Assert.AreEqual(new GridPos(3, 3), first.Detonations[1].Origin);
            Assert.AreEqual(12, first.Cleared.Count);
        }

        [Test]
        public void TappingAnythingButATntChangesNothing()
        {
            Board board = IsolatedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);
            int untouched = board[0, 0].Id;

            SwapOutcome outcome = DetonationResolver.TryDetonate(board, new GridPos(0, 0), rules, new SeededRandom(4));

            Assert.IsFalse(outcome.Valid);
            Assert.IsEmpty(outcome.Steps);
            Assert.AreEqual(untouched, board[0, 0].Id, "A rejected move leaves the board exactly as it was.");
            Assert.AreEqual(PieceType.Tnt, board[2, 3].Type);
        }

        [Test]
        public void ABoardWhoseOnlyMoveIsATntSwapIsNotDeadlocked()
        {
            Board board = IsolatedTntOnLatinSquare();

            Assert.IsFalse(MatchFinder.HasAnyMatch(board, 3));
            Assert.IsTrue(PossibleMoveFinder.HasAnyMove(board, 3), "Any neighbour of a TNT is a legal swap.");
            Assert.IsTrue(PossibleMoveFinder.TryFindMove(board, 3, out GridPos a, out GridPos b));
            Assert.IsTrue(board[a].Type == PieceType.Tnt || board[b].Type == PieceType.Tnt);
        }

        [Test]
        public void MatchingATntDetonatesTheThreeByThreeAroundIt()
        {
            Board board = TntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(2, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.AreEqual(1, first.Detonations.Count);
            Assert.AreEqual(new GridPos(2, 2), first.Detonations[0].Origin);
            Assert.AreEqual(8, first.Detonations[0].Affected.Count, "Eight neighbours, the origin excluded.");
            CollectionAssert.DoesNotContain(first.Detonations[0].Affected, new GridPos(2, 2));

            Assert.AreEqual(10, first.Cleared.Count, "Three matched cells plus seven more from the blast.");
            CollectionAssert.IsSubsetOf(
                new[] { new GridPos(1, 1), new GridPos(3, 1), new GridPos(3, 3), new GridPos(2, 3) },
                first.Cleared);
        }

        [Test]
        public void DetonationScoresEveryCellItTakesOut()
        {
            Board board = TntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(2, 3), rules, new SeededRandom(4));

            Assert.AreEqual(10 * 10, outcome.Steps[0].ScoreDelta);
        }

        [Test]
        public void ABlastThatHitsAnotherTntChainsInTheSameStep()
        {
            Board board = ChainedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(2, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            Assert.AreEqual(2, first.Detonations.Count, "The second TNT goes off inside the same step.");
            Assert.AreEqual(new GridPos(2, 2), first.Detonations[0].Origin);
            Assert.AreEqual(new GridPos(3, 3), first.Detonations[1].Origin);
            Assert.AreEqual(15, first.Cleared.Count);
            CollectionAssert.IsSubsetOf(
                new[] { new GridPos(4, 4), new GridPos(2, 4), new GridPos(4, 2) },
                first.Cleared);
        }

        [Test]
        public void EveryDetonatedCellIsAlsoReportedAsCleared()
        {
            Board board = ChainedTntBoard();
            Match3Rules rules = BoardBuilder.RulesFor(board);

            SwapOutcome outcome = SwapResolver.TrySwap(board, new GridPos(2, 2), new GridPos(2, 3), rules, new SeededRandom(4));
            ResolveStep first = outcome.Steps[0];

            foreach (Detonation detonation in first.Detonations)
            {
                CollectionAssert.IsSubsetOf(detonation.Affected.ToArray(), first.Cleared);
            }
        }

        private static Board FourMatchBoard()
        {
            return BoardBuilder.Build(
                "CDECD",
                "DECDE",
                "ECDEB",
                "CBADC",
                "AABAC");
        }

        private static Board IsolatedTntBoard()
        {
            return BoardBuilder.Build(
                "CDECD",
                "DEaDE",
                "CBBEC",
                "CBDBC",
                "DCECD");
        }

        private static Board IsolatedTntOnLatinSquare()
        {
            return BoardBuilder.Build(
                "ABCDE",
                "BCDEA",
                "CDEaB",
                "DEABC",
                "EABCD");
        }

        private static Board TntBoard()
        {
            return BoardBuilder.Build(
                "CDECD",
                "DEaDE",
                "AABEC",
                "CBDBC",
                "DCECD");
        }

        private static Board ChainedTntBoard()
        {
            return BoardBuilder.Build(
                "CDECD",
                "DEadE",
                "AABEC",
                "CBDBC",
                "DCECD");
        }
    }
}
