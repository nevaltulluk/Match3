using System.Collections.Generic;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    public class MatchSimTests
    {
        private const float Step = SimHarness.Step;

        [Test]
        public void AFreshSimOverABoardIsIdleAndAgreesWithIt()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            Assert.IsTrue(sim.IsIdle);
            Assert.IsTrue(sim.AgreesWith(board));
            Assert.AreEqual(0, sim.PendingTiers);
            Assert.AreEqual(1f, sim.Backlog.SpeedMultiplier, 0.0001f);
        }

        [Test]
        public void TheSwapItselfRetargetsBothPiecesBeforeAnyTierPlays()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            int fromId = board[SimBoards.FourMatchFrom].Id;
            int toId = board[SimBoards.FourMatchTo].Id;

            Resolve(board, sim);

            Assert.IsTrue(sim.Pieces.TryGetTarget(fromId, out GridPos fromTarget));
            Assert.IsTrue(sim.Pieces.TryGetTarget(toId, out GridPos toTarget));
            Assert.AreEqual(SimBoards.FourMatchTo, fromTarget);
            Assert.AreEqual(SimBoards.FourMatchFrom, toTarget);
            Assert.IsTrue(sim.Pieces.IsPending(fromId));
            Assert.IsTrue(sim.Pieces.IsPending(toId));
            Assert.IsFalse(sim.IsIdle);
        }

        [Test]
        public void ASimBecomesIdleAndAgreesOnceEverythingArrives()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            Resolve(board, sim);
            Assert.IsFalse(sim.IsIdle);

            SimHarness.Drain(sim);

            Assert.IsTrue(sim.IsIdle);
            Assert.IsTrue(sim.AgreesWith(board), SimHarness.Describe(sim));
            Assert.AreEqual(0, sim.ChainCount);
        }

        [Test]
        public void EverySpecialArrivesAsAMorphRatherThanAPopAndASpawn()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            SwapOutcome outcome = Resolve(board, sim);
            SimHarness.Drain(sim);

            List<int> expected = new List<int>();
            foreach (ResolveStep step in outcome.Steps)
            {
                foreach (SpecialCreation special in step.SpecialsCreated)
                {
                    expected.Add(special.Piece.Id);
                }
            }

            Assert.IsNotEmpty(expected, "this board is meant to mint at least one TNT");

            List<int> morphed = new List<int>();
            foreach (PieceDelta delta in sim.Deltas)
            {
                if (delta.Kind == PieceDeltaKind.Morphed)
                {
                    morphed.Add(delta.Id);
                    Assert.AreEqual(PieceType.Tnt, delta.Piece.Type);
                    Assert.AreNotEqual(Piece.NoId, delta.ReplacedId, "the morph has to name the sprite it reuses");
                    Assert.IsFalse(
                        sim.Pieces.TryGetTarget(delta.ReplacedId, out _),
                        "the replaced piece is consumed, not left in the board");
                }
            }

            CollectionAssert.AreEquivalent(expected, morphed);
        }

        [Test]
        public void EveryCascadeMoveStaysInsideItsColumn()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            Resolve(board, sim);
            int afterSwap = sim.Deltas.Count;
            SimHarness.Drain(sim);

            int falls = 0;

            for (int i = afterSwap; i < sim.Deltas.Count; i++)
            {
                PieceDelta delta = sim.Deltas[i];
                if (delta.Kind != PieceDeltaKind.Moved)
                {
                    continue;
                }

                falls++;
                Assert.IsTrue(delta.IsFall, $"{delta} is not a fall, so the view cannot group it by column");
            }

            Assert.Greater(falls, 0);
        }

        [Test]
        public void AShuffleReconcilesStraightToTheNewBoard()
        {
            Board board = SimBoards.FourMatch();
            Match3Rules rules = SimBoards.Rules(board);
            MatchSim sim = SimHarness.Over(board);

            ResolveStep shuffle = ShuffleResolver.CreateStep(board, rules, new SeededRandom(5), 0);
            sim.BeginChain(new[] { shuffle });
            SimHarness.Drain(sim);

            Assert.IsTrue(sim.AgreesWith(board), SimHarness.Describe(sim));
        }

        [Test]
        public void QueuedTiersRampThePlaybackSpeedUp()
        {
            MatchSim sim = SimHarness.Over(SimBoards.Small());
            sim.BeginChain(new[]
            {
                new ResolveStep(), new ResolveStep(), new ResolveStep(),
                new ResolveStep(), new ResolveStep(), new ResolveStep()
            });

            sim.Tick(Step);
            Assert.AreEqual(6, sim.PendingTiers);
            Assert.Greater(sim.Backlog.TargetMultiplier, 1f);

            float fastest = sim.Backlog.SpeedMultiplier;

            while (!sim.IsIdle)
            {
                sim.Tick(Step);
                sim.Pieces.MarkAllArrived();
                fastest = System.Math.Max(fastest, sim.Backlog.SpeedMultiplier);
            }

            Assert.Greater(fastest, 1f, "the drain should have sped up, not stayed at real time");
            Assert.LessOrEqual(fastest, sim.Timings.MaxPlaybackSpeed);

            Assert.IsTrue(sim.IsIdle);
            Assert.AreEqual(0, sim.PendingTiers, "speeding up must never drop a tier");
        }

        [Test]
        public void ResetForgetsEverythingInFlight()
        {
            Board board = SimBoards.FourMatch();
            MatchSim sim = SimHarness.Over(board);

            Resolve(board, sim);
            Assert.IsFalse(sim.IsIdle);

            Board fresh = SimBoards.FourMatch();
            sim.Reset(fresh);

            Assert.IsTrue(sim.IsIdle);
            Assert.AreEqual(0, sim.ChainCount);
            Assert.IsTrue(sim.AgreesWith(fresh));
        }

        private static SwapOutcome Resolve(Board board, MatchSim sim, int seed = 7)
        {
            Match3Rules rules = SimBoards.Rules(board);

            Assert.IsTrue(
                sim.CanSwap(board, SimBoards.FourMatchFrom, SimBoards.FourMatchTo),
                "the setup move has to be legal to begin with");

            SwapOutcome outcome = SwapResolver.TrySwap(
                board,
                SimBoards.FourMatchFrom,
                SimBoards.FourMatchTo,
                rules,
                new SeededRandom(seed),
                resolveDeadlock: false);

            Assert.IsTrue(outcome.Valid, "the setup move has to match");

            sim.BeginChain(outcome.Steps, SimBoards.FourMatchFrom, SimBoards.FourMatchTo);
            return outcome;
        }
    }
}
