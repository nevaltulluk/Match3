using System;
using Code.Files;
using Code.Lives;
using NUnit.Framework;

namespace Code.Services.Tests
{
    // Lives regenerate on wall-clock time, so every rule here is about what a gap between two
    // readings does. The clock is injected and the save file is a field in memory, which is what
    // makes a five-minute rule testable in a millisecond.
    public class LivesServiceTests
    {
        private sealed class FakeStore : IUserDataStore
        {
            public UserData UserData { get; } = new UserData();

            public int Saves { get; private set; }

            public bool Save()
            {
                Saves++;
                return true;
            }
        }

        private DateTime _now;
        private FakeStore _store;

        [SetUp]
        public void SetUp()
        {
            _now = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            _store = new FakeStore();
        }

        private LivesService NewService() => new LivesService(_store, () => _now);

        private static TimeSpan Regen => LivesService.RegenPerLife;

        // A save written before the feature existed has Lives = 0 and LivesInitialized = false, which
        // is indistinguishable from a spent tank unless the flag is consulted. It is, so the player
        // does not get punished for having played the earlier build.
        [Test]
        public void ASaveThatPredatesLivesOpensOnAFullTank()
        {
            LivesService lives = NewService();

            Assert.AreEqual(LivesService.MaxLives, lives.Lives);
            Assert.IsTrue(lives.IsFull);
            Assert.AreEqual(TimeSpan.Zero, lives.TimeUntilNextLife, "A full tank has nothing to count down to.");
            Assert.IsTrue(_store.UserData.LivesInitialized);
        }

        [Test]
        public void SpendingFromFullStartsTheCountdown()
        {
            LivesService lives = NewService();

            Assert.IsTrue(lives.TrySpend());
            Assert.AreEqual(LivesService.MaxLives - 1, lives.Lives);
            Assert.AreEqual(Regen, lives.TimeUntilNextLife);
        }

        // The rule that is easy to get wrong: below full the clock is already running, so a second
        // spend must leave the deadline alone. Restarting it would make failing twice in a row push
        // the next life further away than failing once and waiting.
        [Test]
        public void ASecondSpendDoesNotPushTheNextLifeFurtherAway()
        {
            LivesService lives = NewService();
            lives.TrySpend();

            _now += TimeSpan.FromMinutes(2);
            lives.TrySpend();

            Assert.AreEqual(LivesService.MaxLives - 2, lives.Lives);
            Assert.AreEqual(Regen - TimeSpan.FromMinutes(2), lives.TimeUntilNextLife);
        }

        [Test]
        public void SpendingAtZeroIsRefused()
        {
            LivesService lives = NewService();

            for (int i = 0; i < LivesService.MaxLives; i++)
            {
                Assert.IsTrue(lives.TrySpend(), $"Spend {i + 1} should have been allowed.");
            }

            Assert.IsFalse(lives.HasLife);
            Assert.IsFalse(lives.TrySpend());
            Assert.AreEqual(0, lives.Lives);
        }

        [Test]
        public void WaitingGrantsOneLifePerInterval()
        {
            LivesService lives = NewService();
            lives.TrySpend();
            lives.TrySpend();
            lives.TrySpend();

            _now += Regen + Regen + TimeSpan.FromMinutes(1);
            lives.Refresh();

            Assert.AreEqual(LivesService.MaxLives - 1, lives.Lives);

            // The minute past the second interval is carried, not discarded: the third life is due
            // a minute sooner than a fresh countdown would make it.
            Assert.AreEqual(Regen - TimeSpan.FromMinutes(1), lives.TimeUntilNextLife);
        }

        [Test]
        public void CatchUpStopsAtFullAndClearsTheCountdown()
        {
            LivesService lives = NewService();
            lives.TrySpend();
            lives.TrySpend();

            _now += TimeSpan.FromDays(10);
            lives.Refresh();

            Assert.AreEqual(LivesService.MaxLives, lives.Lives);
            Assert.AreEqual(TimeSpan.Zero, lives.TimeUntilNextLife);
            Assert.AreEqual(0L, _store.UserData.NextLifeUtcTicks, "A full tank leaves no deadline on disk.");
        }

        // TrySpend catches up before it decides, so a life that came back while the round was being
        // played is one the player can see on the HUD and therefore one they can spend.
        [Test]
        public void ALifeThatRegeneratedWhileAwayCanBeSpent()
        {
            LivesService lives = NewService();

            for (int i = 0; i < LivesService.MaxLives; i++)
            {
                lives.TrySpend();
            }

            _now += Regen;

            Assert.IsTrue(lives.TrySpend());
            Assert.AreEqual(0, lives.Lives);
        }

        [Test]
        public void TheTankSurvivesAReload()
        {
            LivesService lives = NewService();
            lives.TrySpend();
            _now += TimeSpan.FromMinutes(2);

            // Same save file, new service: what a restart of the app looks like from here.
            LivesService reloaded = NewService();

            Assert.AreEqual(lives.Lives, reloaded.Lives);
            Assert.AreEqual(Regen - TimeSpan.FromMinutes(2), reloaded.TimeUntilNextLife);
        }

        [Test]
        public void SpendingIsWrittenToDisk()
        {
            LivesService lives = NewService();
            int before = _store.Saves;

            lives.TrySpend();

            Assert.Greater(_store.Saves, before, "A spent life that is not persisted comes back on restart.");
        }

        [Test]
        public void ARefusedSpendChangesNothing()
        {
            LivesService lives = NewService();

            for (int i = 0; i < LivesService.MaxLives; i++)
            {
                lives.TrySpend();
            }

            long deadline = _store.UserData.NextLifeUtcTicks;
            lives.TrySpend();

            Assert.AreEqual(0, lives.Lives);
            Assert.AreEqual(deadline, _store.UserData.NextLifeUtcTicks, "A refused spend must not move the countdown.");
        }
    }
}
