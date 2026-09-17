using Match3.Core;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    // The three cases that motivate the id compare all involve no motion whatsoever, which is
    // why "is this piece moving?" is the wrong question to ask.
    public class InputGateTests
    {
        [Test]
        public void SettledAdjacentCellsAreSwappable()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);

            Assert.IsTrue(sim.CanSwap(board, new GridPos(0, 0), new GridPos(1, 0)));
            Assert.IsTrue(sim.CanSwap(board, new GridPos(0, 0), new GridPos(0, 1)));
        }

        [Test]
        public void NonAdjacentCellsAreRejected()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);

            Assert.IsFalse(sim.CanSwap(board, new GridPos(0, 0), new GridPos(1, 1)), "diagonal");
            Assert.IsFalse(sim.CanSwap(board, new GridPos(0, 0), new GridPos(0, 2)), "two apart");
            Assert.IsFalse(sim.CanSwap(board, new GridPos(0, 0), new GridPos(0, 0)), "itself");
        }

        [Test]
        public void OutOfBoundsIsRejected()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);

            Assert.IsFalse(sim.CanSwap(board, new GridPos(0, 0), new GridPos(-1, 0)));
            Assert.IsFalse(sim.CanSwap(board, new GridPos(1, 2), new GridPos(2, 2)));
        }

        [Test]
        public void EmptyCellIsRejected()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);

            board[0, 0] = Piece.Empty;

            Assert.IsFalse(sim.CanSwap(board, new GridPos(0, 0), new GridPos(1, 0)));
        }

        [Test]
        public void ACellGravityAlreadyRefilledIsRejectedThoughNothingMoved()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);
            sim.MaxActiveChains = 2;

            // Same colour, same cell, no tween anywhere: only the id gives away that the board
            // has moved on and the view is still showing the piece that used to live here.
            GridPos cell = new GridPos(0, 0);
            board[cell] = new Piece(999, board[cell].Color);

            Assert.IsFalse(sim.Gate.IsCellStable(board, cell));
            Assert.IsTrue(sim.Gate.IsCellStable(board, new GridPos(1, 0)), "untouched cells stay playable");
            Assert.IsFalse(sim.CanSwap(board, cell, new GridPos(1, 0)));
        }

        [Test]
        public void ARefillStillOffBoardIsRejectedUntilItArrives()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);
            sim.MaxActiveChains = 2;

            GridPos cell = new GridPos(0, 2);
            Piece spawned = new Piece(999, 3);

            sim.Pieces.ApplyCleared(new[] { cell }, null);
            board[cell] = spawned;
            sim.Pieces.ApplySpawns(new[] { new Spawn(cell, spawned) }, null);

            Assert.IsFalse(sim.Gate.IsCellStable(board, cell), "its sprite is still above the mask");

            sim.MarkArrived(spawned.Id);

            Assert.IsTrue(sim.Gate.IsCellStable(board, cell));
        }

        [Test]
        public void AFreshTntIsRejectedUntilItsMorphFinishes()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);
            sim.MaxActiveChains = 2;

            GridPos cell = new GridPos(0, 0);
            int replaced = board[cell].Id;
            Piece tnt = new Piece(999, board[cell].Color, PieceType.Tnt);

            board[cell] = tnt;
            sim.Pieces.ApplySpecials(new[] { new SpecialCreation(cell, tnt, replaced) }, null);

            Assert.IsFalse(sim.Gate.IsCellStable(board, cell), "it never moves, it only changes appearance");

            sim.MarkArrived(tnt.Id);

            Assert.IsTrue(sim.Gate.IsCellStable(board, cell));
        }

        [Test]
        public void ACellBecomesPlayableTheMomentItsPieceLands()
        {
            Board board = SimBoards.Small();
            MatchSim sim = SimHarness.Over(board);
            sim.MaxActiveChains = 2;

            GridPos top = new GridPos(0, 1);
            GridPos bottom = new GridPos(0, 0);
            int falling = board[top].Id;

            sim.Pieces.ApplyCleared(new[] { bottom }, null);
            board[bottom] = board[top];
            board[top] = Piece.Empty;
            sim.Pieces.ApplyFalls(new[] { new Fall(top, bottom) }, null);

            Assert.IsFalse(sim.Gate.IsCellStable(board, bottom));

            sim.MarkArrived(falling);

            Assert.IsTrue(sim.Gate.IsCellStable(board, bottom));
        }

        [Test]
        public void OneChainCapMakesDrainingRejectEverything()
        {
            Board board = SimBoards.FourMatch();
            Match3Rules rules = SimBoards.Rules(board);
            MatchSim sim = SimHarness.Over(board);

            Assert.AreEqual(1, sim.MaxActiveChains, "the shipped cap");
            Assert.IsTrue(sim.CanSwap(board, SimBoards.FourMatchFrom, SimBoards.FourMatchTo));

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                SimBoards.FourMatchFrom,
                SimBoards.FourMatchTo,
                rules,
                new SeededRandom(7),
                resolveDeadlock: false);

            Assert.IsTrue(outcome.Valid);
            sim.BeginChain(outcome.Steps, SimBoards.FourMatchFrom, SimBoards.FourMatchTo);

            Assert.IsFalse(sim.IsIdle);
            Assert.IsFalse(
                sim.CanSwap(board, new GridPos(3, 0), new GridPos(4, 0)),
                "a chain is running, so nothing is legal at all");

            SimHarness.Drain(sim);

            Assert.IsTrue(sim.IsIdle);
            Assert.IsTrue(sim.AgreesWith(board), SimHarness.Describe(sim));
            Assert.IsTrue(sim.CanSwap(board, new GridPos(3, 0), new GridPos(4, 0)));
        }

        // Match3Game no longer short-circuits on State.Idle, so the refusal during a cascade has to
        // come from the gate rather than from the state machine. The distinction matters: a cell
        // that has settled is refused only because the cap is met, and raising the cap is then the
        // single switch that turns concurrent input on.
        [Test]
        public void DrainingIsRefusedByTheCapRatherThanByTheCellsBeingUnstable()
        {
            Board board = SimBoards.FourMatch();
            Match3Rules rules = SimBoards.Rules(board);
            MatchSim sim = SimHarness.Over(board);

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                SimBoards.FourMatchFrom,
                SimBoards.FourMatchTo,
                rules,
                new SeededRandom(7),
                resolveDeadlock: false);

            Assert.IsTrue(outcome.Valid);
            sim.BeginChain(outcome.Steps, SimBoards.FourMatchFrom, SimBoards.FourMatchTo);

            GridPos a = new GridPos(3, 0);
            GridPos b = new GridPos(4, 0);

            Assert.AreEqual(1, sim.ChainCount, "one cascade in flight");
            Assert.IsTrue(sim.Gate.IsCellStable(board, a), "the cells themselves have not moved");
            Assert.IsTrue(sim.Gate.IsCellStable(board, b));
            Assert.IsFalse(sim.CanSwap(board, a, b), "so the cap is the only thing refusing it");
            Assert.IsTrue(sim.Gate.CanSwap(board, a, b, 0), "and with no chain in flight it would pass");
        }

        [Test]
        public void RaisingTheCapIsTheOnlySwitchConcurrentInputNeeds()
        {
            Board board = SimBoards.FourMatch();
            Match3Rules rules = SimBoards.Rules(board);
            MatchSim sim = SimHarness.Over(board);

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                SimBoards.FourMatchFrom,
                SimBoards.FourMatchTo,
                rules,
                new SeededRandom(7),
                resolveDeadlock: false);

            sim.BeginChain(outcome.Steps, SimBoards.FourMatchFrom, SimBoards.FourMatchTo);

            GridPos a = new GridPos(3, 0);
            GridPos b = new GridPos(4, 0);

            Assert.IsFalse(sim.CanSwap(board, a, b));

            sim.MaxActiveChains = 2;

            Assert.IsTrue(sim.CanSwap(board, a, b), "a second move lands mid-cascade");
        }
    }
}
