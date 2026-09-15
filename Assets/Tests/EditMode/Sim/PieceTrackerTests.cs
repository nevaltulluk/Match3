using System.Collections.Generic;
using Match3.Core;
using Match3.Core.Tests;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    public class PieceTrackerTests
    {
        private readonly List<PieceDelta> _deltas = new List<PieceDelta>();
        private PieceTracker _tracker;

        [SetUp]
        public void SetUp()
        {
            _deltas.Clear();
            _tracker = new PieceTracker();
        }

        [Test]
        public void ResetAdoptsTheBoardWithNothingInFlight()
        {
            Board board = BoardBuilder.Build(
                "ABC",
                "BCA",
                "CAB");

            _tracker.Reset(board);

            Assert.AreEqual(9, _tracker.Count);
            Assert.IsTrue(_tracker.AllArrived);
            Assert.IsTrue(_tracker.MatchesBoard(board));
        }

        [Test]
        public void ReconcileReportsAddedForUnknownPieces()
        {
            Board board = Column();

            _tracker.Reconcile(board, _deltas);

            Assert.AreEqual(6, _deltas.Count);
            foreach (PieceDelta delta in _deltas)
            {
                Assert.AreEqual(PieceDeltaKind.Added, delta.Kind);
            }

            Assert.AreEqual(6, _tracker.PendingCount, "a piece the view has never drawn cannot be arrived");
        }

        [Test]
        public void ReconcileReportsMovedWhenAPieceChangesCell()
        {
            Board board = Column();
            _tracker.Reset(board);

            int id = board[0, 0].Id;
            board.Swap(new GridPos(0, 0), new GridPos(1, 0));
            _tracker.Reconcile(board, _deltas);

            Assert.AreEqual(2, _deltas.Count);
            PieceDelta moved = Find(id);
            Assert.AreEqual(PieceDeltaKind.Moved, moved.Kind);
            Assert.AreEqual(new GridPos(0, 0), moved.From);
            Assert.AreEqual(new GridPos(1, 0), moved.To);
        }

        [Test]
        public void ReconcileReportsRemovalsBeforeAnythingClaimsTheirCells()
        {
            Board board = Column();
            _tracker.Reset(board);

            int doomed = board[0, 0].Id;
            int survivor = board[0, 1].Id;

            board[0, 0] = board[0, 1];
            board[0, 1] = board[0, 2];
            board[0, 2] = Piece.Empty;

            _tracker.Reconcile(board, _deltas);

            Assert.AreEqual(PieceDeltaKind.Removed, _deltas[0].Kind);
            Assert.AreEqual(doomed, _deltas[0].Id);
            Assert.AreEqual(PieceDeltaKind.Moved, _deltas[1].Kind);
            Assert.AreEqual(survivor, _deltas[1].Id);
            Assert.IsFalse(_tracker.TryGetTarget(doomed, out _));
        }

        [Test]
        public void RetargetingWhilePendingClearsTheSettledCell()
        {
            Board board = Column();
            _tracker.Reset(board);

            int id = board[0, 1].Id;
            Assert.IsTrue(_tracker.TryGetSettled(id, out GridPos settled));
            Assert.AreEqual(new GridPos(0, 1), settled);

            _tracker.ApplyCleared(new[] { new GridPos(0, 0) }, _deltas);
            _tracker.ApplyFalls(new[] { new Fall(new GridPos(0, 1), new GridPos(0, 0)) }, _deltas);

            Assert.IsTrue(_tracker.IsPending(id));
            Assert.IsFalse(_tracker.TryGetSettled(id, out _), "a moving piece is nowhere in particular");
            Assert.IsFalse(_tracker.TrySettledAt(new GridPos(0, 1), out _), "it left, so that cell shows nothing");
        }

        [Test]
        public void ArrivalPopulatesTheReverseMapTheGateReads()
        {
            Board board = Column();
            _tracker.Reset(board);

            int id = board[0, 1].Id;
            _tracker.ApplyCleared(new[] { new GridPos(0, 0) }, _deltas);
            _tracker.ApplyFalls(new[] { new Fall(new GridPos(0, 1), new GridPos(0, 0)) }, _deltas);

            Assert.IsFalse(_tracker.TrySettledAt(new GridPos(0, 0), out _));

            Assert.IsTrue(_tracker.MarkArrived(id));
            Assert.IsTrue(_tracker.TrySettledAt(new GridPos(0, 0), out int shown));
            Assert.AreEqual(id, shown);
            Assert.IsFalse(_tracker.IsPending(id));
        }

        [Test]
        public void RetargetingOntoAnOccupiedCellDropsTheStaleOccupant()
        {
            Board board = Column();
            _tracker.Reset(board);

            int sitting = board[0, 0].Id;
            int arriving = board[0, 1].Id;

            // Nobody cleared the sitting piece first, which is what a chain replaying tiers
            // against a board that has moved on looks like. Two pieces must never both claim the
            // cell, or the gate would accept a swap against whichever one it happened to read.
            _tracker.ApplyFalls(new[] { new Fall(new GridPos(0, 1), new GridPos(0, 0)) }, _deltas);

            Assert.IsFalse(_tracker.TryGetTarget(sitting, out _), "the displaced piece is gone");
            Assert.AreEqual(PieceDeltaKind.Removed, _deltas[0].Kind, "and the view is told to let it go");
            Assert.AreEqual(sitting, _deltas[0].Id);

            _tracker.MarkArrived(arriving);

            Assert.IsTrue(_tracker.TrySettledAt(new GridPos(0, 0), out int shown));
            Assert.AreEqual(arriving, shown);
        }

        [Test]
        public void NoTwoPiecesEverTargetTheSameCell()
        {
            Board board = Column();
            _tracker.Reset(board);

            // A deliberately impossible pair of falls: both land on the bottom cell.
            _tracker.ApplyFalls(
                new[]
                {
                    new Fall(new GridPos(0, 1), new GridPos(0, 0)),
                    new Fall(new GridPos(0, 2), new GridPos(0, 0))
                },
                _deltas);

            HashSet<GridPos> claimed = new HashSet<GridPos>();
            foreach (KeyValuePair<int, GridPos> entry in _tracker.Targets)
            {
                Assert.IsTrue(claimed.Add(entry.Value), $"{entry.Value} is claimed twice");
            }
        }

        [Test]
        public void SwapTargetsExchangesTwoCells()
        {
            Board board = Column();
            _tracker.Reset(board);

            GridPos left = new GridPos(0, 0);
            GridPos right = new GridPos(1, 0);
            int leftId = board[left].Id;
            int rightId = board[right].Id;

            _tracker.SwapTargets(left, right, _deltas);

            Assert.IsTrue(_tracker.TryGetTarget(leftId, out GridPos leftTarget));
            Assert.IsTrue(_tracker.TryGetTarget(rightId, out GridPos rightTarget));
            Assert.AreEqual(right, leftTarget);
            Assert.AreEqual(left, rightTarget);

            Assert.IsTrue(_tracker.TryTargetAt(right, out int atRight));
            Assert.AreEqual(leftId, atRight);
            Assert.IsTrue(_tracker.TryTargetAt(left, out int atLeft));
            Assert.AreEqual(rightId, atLeft);
            Assert.AreEqual(2, _tracker.PendingCount);
        }

        [Test]
        public void MorphKeepsTheCellButChangesItsPiece()
        {
            Board board = Column();
            _tracker.Reset(board);

            GridPos cell = new GridPos(0, 0);
            int replaced = board[cell].Id;
            Piece tnt = new Piece(999, board[cell].Color, PieceType.Tnt);

            _tracker.ApplySpecials(new[] { new SpecialCreation(cell, tnt, replaced) }, _deltas);

            Assert.AreEqual(1, _deltas.Count);
            Assert.AreEqual(PieceDeltaKind.Morphed, _deltas[0].Kind);
            Assert.AreEqual(replaced, _deltas[0].ReplacedId);
            Assert.IsFalse(_tracker.TryGetTarget(replaced, out _));

            Assert.IsTrue(_tracker.TryTargetAt(cell, out int atCell));
            Assert.AreEqual(999, atCell);
            Assert.IsTrue(_tracker.IsPending(999), "the sprite has to finish morphing before the cell is touchable");
        }

        [Test]
        public void MatchesBoardIsFalseUntilEverythingArrives()
        {
            Board board = Column();
            _tracker.Reset(board);

            GridPos left = new GridPos(0, 0);
            GridPos right = new GridPos(1, 0);
            board.Swap(left, right);
            _tracker.SwapTargets(left, right, _deltas);

            Assert.IsFalse(_tracker.MatchesBoard(board));

            _tracker.MarkAllArrived();

            Assert.IsTrue(_tracker.MatchesBoard(board));
        }

        // Three rows so gravity has somewhere to go, with no match anywhere.
        private static Board Column()
        {
            return BoardBuilder.Build(
                "AB",
                "BA",
                "AB");
        }

        private PieceDelta Find(int id)
        {
            for (int i = 0; i < _deltas.Count; i++)
            {
                if (_deltas[i].Id == id)
                {
                    return _deltas[i];
                }
            }

            Assert.Fail($"No delta for piece {id}.");
            return default;
        }
    }
}
