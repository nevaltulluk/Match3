using System;
using Code.Containers;
using Code.FileServices;
using Code.ServiceLocator;
using UnityEngine;

namespace Code
{
    // Wall-clock lives, not play-time lives: the next-life timestamp is UTC ticks on disk, so
    // closing the app, changing scenes, or sitting in the background still counts. Catch-up on
    // Refresh grants every five minutes that elapsed while away, then the HUD only has to poll.
    public class LivesService : IService
    {
        public const int MaxLives = 5;
        public static readonly TimeSpan RegenPerLife = TimeSpan.FromMinutes(5);

        private readonly UserDataLoader _userData;

        public bool IsReady { get; set; } = true;

        public int Lives { get; private set; }

        public bool IsFull => Lives >= MaxLives;

        public TimeSpan TimeUntilNextLife { get; private set; }

        public LivesService()
        {
            _userData = MainContainer.Instance.Resolve<UserDataLoader>();
            Apply(DateTime.UtcNow, persistChanges: true);
        }

        public void Refresh() => Apply(DateTime.UtcNow, persistChanges: true);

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
