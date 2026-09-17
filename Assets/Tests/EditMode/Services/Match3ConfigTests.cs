using Code.Files;
using Match3.Core;
using Match3.Sim;
using NUnit.Framework;

namespace Code.Services.Tests
{
    // Match3Config is the JSON shape; Match3Rules and SimTimings are what the game actually reads.
    // Every field that fails to make that crossing is a value a designer can edit with no effect,
    // which is how the two length bonuses stayed hardcoded.
    public class Match3ConfigTests
    {
        // Deliberately unlike Default(), so a mapping that returns a constant fails instead of
        // coincidentally matching.
        private static Match3Config Distinctive()
        {
            return new Match3Config
            {
                GridWidth = 7,
                GridHeight = 9,
                ColorCount = 6,
                MinMatch = 4,
                RoundSeconds = 45f,
                PointsPerPiece = 13,
                CascadeBonus = 0.75f,
                LongMatchBonus = 37,
                HugeMatchBonus = 91,
                SpecialMatchLength = 5,
                SwapSeconds = 0.2f,
                SwapLeadSeconds = 0.05f,
                FallSecondsPerCell = 0.11f,
                MaxFallSeconds = 0.4f,
                ClearToFallSeconds = 0.08f,
                ClearStaggerSeconds = 0.012f,
                CascadeSeconds = 0.03f,
                MaxPlaybackSpeed = 3f
            };
        }

        [Test]
        public void EveryScoringValueReachesTheRules()
        {
            Match3Rules rules = Distinctive().ToRules();

            Assert.AreEqual(7, rules.GridWidth);
            Assert.AreEqual(9, rules.GridHeight);
            Assert.AreEqual(6, rules.ColorCount);
            Assert.AreEqual(4, rules.MinMatch);
            Assert.AreEqual(5, rules.SpecialMatchLength);
            Assert.AreEqual(13, rules.PointsPerPiece);
            Assert.AreEqual(0.75f, rules.CascadeBonus);
            Assert.AreEqual(37, rules.LongMatchBonus, "The 4-match bonus used to be hardcoded.");
            Assert.AreEqual(91, rules.HugeMatchBonus, "The 5+-match bonus used to be hardcoded.");
        }

        [Test]
        public void EveryTimingReachesTheSim()
        {
            SimTimings timings = Distinctive().ToTimings();

            Assert.AreEqual(0.2f, timings.SwapSeconds);
            Assert.AreEqual(0.05f, timings.SwapLeadSeconds);
            Assert.AreEqual(0.11f, timings.FallSecondsPerCell);
            Assert.AreEqual(0.4f, timings.MaxFallSeconds);
            Assert.AreEqual(0.08f, timings.ClearToFallSeconds);
            Assert.AreEqual(0.012f, timings.ClearStaggerSeconds);
            Assert.AreEqual(0.03f, timings.CascadeSeconds);
            Assert.AreEqual(3f, timings.MaxPlaybackSpeed);
        }

        // The fallback the loader drops to when the JSON is missing or rejected, so it has to pass
        // the same check the JSON does.
        [Test]
        public void TheBuiltInDefaultIsValid()
        {
            Assert.IsTrue(Match3Config.Default().IsValid());
        }

        [Test]
        public void ZeroedLengthBonusesAreStillValid()
        {
            Match3Config config = Distinctive();
            config.LongMatchBonus = 0;
            config.HugeMatchBonus = 0;

            Assert.IsTrue(config.IsValid(), "Turning the length bonuses off is a tuning choice, not a broken file.");
        }

        [Test]
        public void NegativeLengthBonusesAreRejected()
        {
            Match3Config longBonus = Distinctive();
            longBonus.LongMatchBonus = -1;

            Match3Config hugeBonus = Distinctive();
            hugeBonus.HugeMatchBonus = -1;

            Assert.IsFalse(longBonus.IsValid());
            Assert.IsFalse(hugeBonus.IsValid());
        }
    }
}
