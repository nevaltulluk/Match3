using System;
using Code.Files;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.Lives
{
    // Wall-clock lives, not play-time lives: the next-life timestamp is UTC ticks on disk, so
    // closing the app, changing scenes, or sitting in the background still counts. Catch-up on
    // Refresh grants every five minutes that elapsed while away, then the HUD only has to poll.
    public class LivesService : IService
    {
        public const int MaxLives = 5;
        public static readonly TimeSpan RegenPerLife = TimeSpan.FromMinutes(5);

        private readonly UserDataLoader _userData;

        // Injectable so the regeneration and spend rules can be exercised across a simulated gap
        // rather than by waiting five real minutes.
        private readonly Func<DateTime> _utcNow;

        public bool IsReady { get; set; } = true;

        public int Lives { get; private set; }

        public bool IsFull => Lives >= MaxLives;

        public bool HasLife => Lives > 0;

        public TimeSpan TimeUntilNextLife { get; private set; }

        public LivesService(UserDataLoader userData, Func<DateTime> utcNow = null)
        {
            _userData = userData;
            _utcNow = utcNow ?? (() => DateTime.UtcNow);
            Apply(_utcNow(), persistChanges: true);
        }

        public void Refresh() => Apply(_utcNow(), persistChanges: true);

        // A life is spent on a failed level and nowhere else. Returns whether one was actually
        // taken, so a caller can tell "you lost a life" from "you had none to lose".
        public bool TrySpend()
        {
            DateTime utcNow = _utcNow();

            // Catch up first. A life that regenerated while the round was being played is a life
            // the player can see on the HUD, so it is one they are allowed to spend.
            Apply(utcNow, persistChanges: true);

            if (Lives <= 0)
            {
                return false;
            }

            UserData data = _userData.UserData;

            // The countdown only starts on the way down from full. Below full it is already
            // running, and restarting it on each fail would push the next life further away than
            // simply waiting would have.
            if (data.Lives >= MaxLives)
            {
                data.NextLifeUtcTicks = utcNow.Ticks + RegenPerLife.Ticks;
            }

            data.Lives--;

            Apply(utcNow, persistChanges: false);
            _userData.Save();
            return true;
        }

        private void Apply(DateTime utcNow, bool persistChanges)
        {
            UserData data = _userData.UserData;
            bool dirty = false;

            if (!data.LivesInitialized)
            {
                data.Lives = MaxLives;
                data.NextLifeUtcTicks = 0;
                data.LivesInitialized = true;
                dirty = true;
            }

            int clamped = Mathf.Clamp(data.Lives, 0, MaxLives);
            if (clamped != data.Lives)
            {
                data.Lives = clamped;
                dirty = true;
            }

            if (data.Lives >= MaxLives)
            {
                if (data.NextLifeUtcTicks != 0)
                {
                    data.NextLifeUtcTicks = 0;
                    dirty = true;
                }
            }
            else
            {
                long regenTicks = RegenPerLife.Ticks;

                if (data.NextLifeUtcTicks <= 0)
                {
                    data.NextLifeUtcTicks = utcNow.Ticks + regenTicks;
                    dirty = true;
                }

                while (data.Lives < MaxLives && utcNow.Ticks >= data.NextLifeUtcTicks)
                {
                    data.Lives++;
                    data.NextLifeUtcTicks = data.Lives >= MaxLives
                        ? 0
                        : data.NextLifeUtcTicks + regenTicks;
                    dirty = true;
                }
            }

            if (dirty && persistChanges)
            {
                _userData.Save();
            }

            Lives = data.Lives;
            TimeUntilNextLife = data.NextLifeUtcTicks > 0
                ? TimeSpan.FromTicks(Math.Max(0L, data.NextLifeUtcTicks - utcNow.Ticks))
                : TimeSpan.Zero;
        }
    }
}
