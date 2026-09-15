using System.Collections.Generic;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    // The point of keeping the timing model pure: a solver can play the real game headlessly at
    // whatever step size it likes, so the invariant that matters - the view and the board agree
    // whenever the board drains - is checked over thousands of moves instead of by eye.
    public class SimSoakTests
    {
        private const int Moves = 120;

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(99)]
        [TestCase(20260912)]
        public void ASeededRunKeepsTheViewAndTheBoardInAgreement(int seed)
        {
            Run(seed, SimHarness.Step, slowView: false);
        }

        [TestCase(1f / 60f)]
        [TestCase(1f / 20f)]
        [TestCase(1f / 240f)]
        public void TheStepSizeDoesNotChangeTheOutcome(float step)
        {
            Run(4242, step, slowView: false);
        }

        [Test]
        public void ASlowViewStillDrainsEveryTier()
        {
            Run(31337, SimHarness.Step, slowView: true);
        }

        // Raising MaxActiveChains is a cap change rather than a rewrite, but it is not free: once
        // two chains overlap, the older one's remaining tiers describe a board that no longer
        // exists, so tier replay alone drifts and the gate would slowly lock the player out. The
        // board itself is the tie-breaker, which is the whole reason Reconcile exists.
        [Test]
        public void RaisingTheChainCapKeepsTheBoardAndTheViewInAgreement()
        {
            const int target = 40;

            Match3Rules rules = Rules();
            SeededRandom random = new SeededRandom(555);
            SeededRandom shuffleRandom = SeededRandom.ForShuffle(555);
            Board board = BoardFiller.CreateInitialBoard(rules, random);

            MatchSim sim = SimHarness.Create();
            sim.Reset(board);
            sim.MaxActiveChains = 4;

            int accepted = 0;
            int overlapped = 0;
            int ticks = 0;

            while (accepted < target)
            {
                Assert.Less(++ticks, 20000, $"the run stalled after {accepted} moves: {SimHarness.Describe(sim)}");

                if (!TryFindLegalMove(sim, board, rules, out GridPos a, out GridPos b))
                {
                    if (!sim.IsIdle)
                    {
                        // Nothing the player could touch yet, so let the view catch up and retry.
                        Advance(sim, 1);
                        continue;
                    }

                    // Drained, and still nothing legal. Ticking cannot help: with nothing pending,
                    // no piece will ever be marked settled again, so an overlapped chain that left
                    // the tracker holding cells the board has moved on from stays that way forever.
                    // The board is the tie-breaker, which is the whole reason Reconcile exists - and
                    // if the board itself is dead, the game shuffles, so the run does too.
                    if (PossibleMoveFinder.HasAnyMove(board, rules.MinMatch))
                    {
                        sim.Reconcile(board);
                    }
                    else
                    {
                        sim.BeginChain(new[] { ShuffleResolver.CreateStep(board, rules, shuffleRandom, 0) });
                    }

                    SimHarness.Drain(sim);
                    continue;
                }

                bool midCascade = sim.ChainCount > 0;
                SwapOutcome outcome = SwapResolver.TrySwap(board, a, b, rules, random, resolveDeadlock: false);
                Assert.IsTrue(outcome.Valid);

                sim.BeginChain(outcome.Steps, a, b);
                accepted++;

                if (midCascade)
                {
                    overlapped++;
                    sim.Reconcile(board);
                }

                // Deliberately leave the chain mid-flight, so the next move lands on top of it.
                Advance(sim, 2);
            }

            Assert.Greater(overlapped, 0, "raising the cap should have let moves land mid-cascade");

            SimHarness.Drain(sim);
            sim.Reconcile(board);
            SimHarness.Drain(sim);

            Assert.IsTrue(sim.AgreesWith(board), SimHarness.Describe(sim));
        }

        private static void Run(int seed, float step, bool slowView)
        {
            Match3Rules rules = Rules();
            SeededRandom random = new SeededRandom(seed);
            SeededRandom shuffleRandom = SeededRandom.ForShuffle(seed);
            Board board = BoardFiller.CreateInitialBoard(rules, random);

            MatchSim sim = SimHarness.Create();
            sim.Reset(board);

            Assert.IsTrue(sim.AgreesWith(board), "the opening board should already agree");

            int accepted = 0;
            int shuffles = 0;

            for (int move = 0; move < Moves; move++)
            {
                Assert.IsTrue(
                    PossibleMoveFinder.TryFindMove(board, rules.MinMatch, out GridPos a, out GridPos b),
                    $"move {move}: a drained board should never be dead, shuffles handle that");

                Assert.IsTrue(sim.CanSwap(board, a, b), $"move {move} on a drained board must be legal");

                SwapOutcome outcome = SwapResolver.TrySwap(board, a, b, rules, random, resolveDeadlock: false);
                Assert.IsTrue(outcome.Valid, $"move {move} was reported as a match but did not resolve");

                sim.BeginChain(outcome.Steps, a, b);
                accepted++;

                if (slowView)
                {
                    SimHarness.DrainSlowly(sim, step);
                }
                else
                {
                    SimHarness.Drain(sim, step);
                }

                Assert.IsTrue(sim.IsIdle, $"move {move} never drained: {SimHarness.Describe(sim)}");
                Assert.IsTrue(
                    sim.AgreesWith(board),
                    $"move {move} left the view and the board disagreeing: {SimHarness.Describe(sim)}");
                Assert.GreaterOrEqual(sim.Backlog.SpeedMultiplier, 1f, "playback never runs slower than real time");
                Assert.LessOrEqual(sim.Backlog.SpeedMultiplier, sim.Timings.MaxPlaybackSpeed);

                // Deadlock is resolved on drain rather than inside TrySwap, because with
                // overlapping chains one move's end-of-cascade board is not the final board.
                if (!PossibleMoveFinder.HasAnyMove(board, rules.MinMatch))
                {
                    ResolveStep shuffle = ShuffleResolver.CreateStep(board, rules, shuffleRandom, outcome.Steps.Count);
                    sim.BeginChain(new[] { shuffle });
                    SimHarness.Drain(sim, step);
                    shuffles++;

                    Assert.IsTrue(sim.AgreesWith(board), $"shuffle {shuffles} desynced the view");
                }
            }

            Assert.AreEqual(Moves, accepted);
            Assert.IsTrue(NoDuplicateCells(sim), "two pieces must never claim the same cell");
        }

        private static Match3Rules Rules()
        {
            return new Match3Rules
            {
                GridWidth = 8,
                GridHeight = 8,
                ColorCount = 4,
                MinMatch = 3,
                SpecialMatchLength = 4
            };
        }

        private static bool TryFindLegalMove(MatchSim sim, Board board, Match3Rules rules, out GridPos a, out GridPos b)
        {
            List<GridPos[]> moves = PossibleMoveFinder.FindAllMoves(board, rules.MinMatch);

            for (int i = 0; i < moves.Count; i++)
            {
                if (sim.CanSwap(board, moves[i][0], moves[i][1]))
                {
                    a = moves[i][0];
                    b = moves[i][1];
                    return true;
                }
            }

            a = default;
            b = default;
            return false;
        }

        private static void Advance(MatchSim sim, int ticks)
        {
            for (int tick = 0; tick < ticks && !sim.IsIdle; tick++)
            {
                sim.Tick(SimHarness.Step);
                sim.Pieces.MarkAllArrived();
            }
        }

        private static bool NoDuplicateCells(MatchSim sim)
        {
            HashSet<GridPos> cells = new HashSet<GridPos>();

            foreach (KeyValuePair<int, GridPos> entry in sim.Pieces.Targets)
            {
                if (!cells.Add(entry.Value))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
