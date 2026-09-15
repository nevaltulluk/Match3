using System.Collections.Generic;
using Match3.Core;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    public class ResolveChainTests
    {
        private const float Step = SimHarness.Step;

        [Test]
        public void TheFirstTickEntersTheFirstTier()
        {
            ResolveChain chain = Chain(Tier(3), Tier(3));

            Assert.AreEqual(ChainPhase.Pending, chain.Phase);
            Assert.AreEqual(ChainTick.TierClears, chain.Tick(Step, 1f, true));
            Assert.AreEqual(0, chain.TierIndex);
            Assert.AreEqual(ChainPhase.Popping, chain.Phase);
        }

        [Test]
        public void TheClearPhaseRunsOnItsOwnDurationNotOnArrivals()
        {
            ResolveChain chain = Chain(Tier(3));
            chain.Tick(Step, 1f, true);

            int ticks = TickUntil(chain, ChainTick.TierFalls);

            Assert.Greater(ticks, 1, "clears hold gravity off for a beat even when nothing has to move");
            Assert.AreEqual(ChainPhase.Settling, chain.Phase);
        }

        [Test]
        public void SettlingWaitsForTheViewToCatchUp()
        {
            ResolveChain chain = Chain(Tier(3));
            chain.Tick(Step, 1f, true);
            TickUntil(chain, ChainTick.TierFalls);

            for (int tick = 0; tick < 600; tick++)
            {
                Assert.AreEqual(ChainTick.None, chain.Tick(Step, 1f, false));
            }

            Assert.AreEqual(ChainPhase.Settling, chain.Phase, "no timeout gets to fake an arrival");
            Assert.AreEqual(ChainTick.Completed, chain.Tick(Step, 1f, true));
        }

        [Test]
        public void ABacklogSpeedShortensTheClearPhase()
        {
            ResolveChain slow = Chain(Tier(3));
            slow.Tick(Step, 1f, true);
            int slowTicks = TickUntil(slow, ChainTick.TierFalls, 1f);

            ResolveChain fast = Chain(Tier(3));
            fast.Tick(Step, 3f, true);
            int fastTicks = TickUntil(fast, ChainTick.TierFalls, 3f);

            Assert.Less(fastTicks, slowTicks);
        }

        [Test]
        public void ABiggerClearGetsALongerStagger()
        {
            SimTimings timings = SimHarness.Timings();

            Assert.Greater(timings.ClearToFallSecondsFor(Tier(12)), timings.ClearToFallSecondsFor(Tier(3)));
            Assert.AreEqual(timings.ClearToFallSeconds, timings.ClearToFallSecondsFor(Tier(1)), 0.0001f);
        }

        [Test]
        public void AShuffleTierHasNoClearPhase()
        {
            ResolveStep shuffle = new ResolveStep { IsShuffle = true };

            Assert.AreEqual(0f, SimHarness.Timings().ClearToFallSecondsFor(shuffle), 0.0001f);

            ResolveChain chain = Chain(shuffle);
            Assert.AreEqual(ChainTick.TierClears, chain.Tick(Step, 1f, true));
            Assert.AreEqual(ChainTick.TierFalls, chain.Tick(Step, 1f, true), "nothing to pop, straight to moving");
        }

        [Test]
        public void EveryTierIsWalkedInOrderAndThenTheChainCompletes()
        {
            ResolveChain chain = Chain(Tier(3), Tier(4), Tier(5));
            List<int> tiersEntered = new List<int>();

            for (int tick = 0; tick < 10000 && !chain.IsComplete; tick++)
            {
                if (chain.Tick(Step, 1f, true) == ChainTick.TierClears)
                {
                    tiersEntered.Add(chain.TierIndex);
                }
            }

            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, tiersEntered);
            Assert.IsTrue(chain.IsComplete);
            Assert.AreEqual(0, chain.PendingTiers);
        }

        [Test]
        public void PendingTiersCountsTheWorkStillQueued()
        {
            ResolveChain chain = Chain(Tier(3), Tier(3), Tier(3));

            Assert.AreEqual(3, chain.PendingTiers);

            chain.Tick(Step, 1f, true);
            Assert.AreEqual(3, chain.PendingTiers, "the tier on screen still counts as work");

            TickUntil(chain, ChainTick.TierFalls);
            chain.Tick(Step, 1f, true);
            Assert.AreEqual(2, chain.PendingTiers);
        }

        private static ResolveChain Chain(params ResolveStep[] steps)
            => new ResolveChain(1, steps, SimHarness.Timings());

        private static ResolveStep Tier(int clearedCount)
        {
            ResolveStep step = new ResolveStep();
            for (int i = 0; i < clearedCount; i++)
            {
                step.Cleared.Add(new GridPos(i, 0));
            }

            return step;
        }

        private static int TickUntil(ResolveChain chain, ChainTick expected, float speed = 1f)
        {
            for (int tick = 1; tick <= 10000; tick++)
            {
                if (chain.Tick(Step, speed, true) == expected)
                {
                    return tick;
                }
            }

            Assert.Fail($"{expected} never happened: {chain}");
            return 0;
        }
    }
}
