using System;
using NUnit.Framework;

namespace Match3.Sim.Tests
{
    public class BacklogTests
    {
        private const float Step = SimHarness.Step;

        [Test]
        public void OneTierInFlightIsNotABacklog()
        {
            Backlog backlog = new Backlog();

            Assert.AreEqual(1f, backlog.TargetFor(0), 0.0001f);
            Assert.AreEqual(1f, backlog.TargetFor(1), 0.0001f);
            Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.0001f);
        }

        [Test]
        public void TargetGrowsWithEveryQueuedTierUntilTheCap()
        {
            Backlog backlog = new Backlog();
            float previous = backlog.TargetFor(1);

            for (int pending = 2; pending <= 20; pending++)
            {
                float target = backlog.TargetFor(pending);
                Assert.GreaterOrEqual(target, previous, $"{pending} queued tiers should not be slower than {pending - 1}");
                if (target < backlog.MaxSpeed)
                {
                    Assert.Greater(target, previous, $"{pending} queued tiers should be faster than {pending - 1}");
                }

                previous = target;
            }
        }

        [Test]
        public void TargetIsCappedSoPiecesNeverTeleport()
        {
            Backlog backlog = new Backlog(3f);

            for (int pending = 0; pending <= 500; pending++)
            {
                Assert.LessOrEqual(backlog.TargetFor(pending), 3f);
            }
        }

        [Test]
        public void MaxSpeedNeverDropsBelowRealTime()
        {
            Backlog backlog = new Backlog(0.25f);

            Assert.AreEqual(1f, backlog.MaxSpeed, 0.0001f);
        }

        [Test]
        public void ALargePoolDoesNotSpeedUpUntilAnAnimationStarts()
        {
            Backlog backlog = new Backlog();

            for (int tick = 0; tick < 240; tick++)
            {
                backlog.Tick(Step, 40);
                Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.0001f);
            }
        }

        [Test]
        public void EachPresentedAnimationIsOnlySlightlyFasterThanTheLast()
        {
            Backlog backlog = new Backlog();
            backlog.Tick(0f, 40);

            float previous = backlog.SpeedMultiplier;

            for (int i = 0; i < 25; i++)
            {
                backlog.Advance();

                if (previous >= backlog.MaxSpeed)
                {
                    Assert.AreEqual(backlog.MaxSpeed, backlog.SpeedMultiplier, 0.0001f);
                }
                else
                {
                    float step = backlog.SpeedMultiplier - previous;
                    Assert.Greater(step, 0f, $"animation {i} did not speed up");
                    Assert.Less(step, 0.15f, $"animation {i} jumped by {step}");
                }

                previous = backlog.SpeedMultiplier;
            }

            Assert.AreEqual(backlog.MaxSpeed, backlog.SpeedMultiplier, 0.0001f);
        }

        [Test]
        public void TheRampEasesBackDownWhenTheBacklogClears()
        {
            Backlog backlog = new Backlog();
            backlog.Tick(0f, 40);

            for (int i = 0; i < 25; i++)
            {
                backlog.Advance();
            }

            Assert.AreEqual(backlog.MaxSpeed, backlog.SpeedMultiplier, 0.0001f);

            for (int tick = 0; tick < 240; tick++)
            {
                backlog.Tick(Step, 0);
            }

            Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.01f);
        }

        [Test]
        public void ResetReturnsToRealTime()
        {
            Backlog backlog = new Backlog();
            backlog.Tick(0f, 12);
            backlog.Advance();

            backlog.Reset();

            Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.0001f);
            Assert.AreEqual(0, backlog.PendingTiers);
        }

        [Test]
        public void AZeroLengthTickChangesNothing()
        {
            Backlog backlog = new Backlog();
            backlog.Tick(0f, 40);

            Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.0001f);
            Assert.AreEqual(40, backlog.PendingTiers);
        }

        [Test]
        public void AdvanceDoesNothingWhileOnlyOneTierIsInFlight()
        {
            Backlog backlog = new Backlog();
            backlog.Tick(0f, 1);
            backlog.Advance();

            Assert.AreEqual(1f, backlog.SpeedMultiplier, 0.0001f);
        }
    }
}
