using System;

namespace Code.UI
{
    // The countdown to the next life is shown in two places - the menu chip and the fail popup - and
    // they have to agree, so the format lives in one place rather than being written out twice.
    public static class LivesText
    {
        public const string Full = "Full";

        public static string Countdown(TimeSpan remaining)
        {
            int totalSeconds = Math.Max(0, (int)Math.Ceiling(remaining.TotalSeconds));
            return $"{totalSeconds / 60}:{totalSeconds % 60:D2}";
        }
    }
}
