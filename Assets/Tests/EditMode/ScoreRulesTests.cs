using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class ScoreRulesTests
    {
        private static Match3Rules Rules()
        {
            return new Match3Rules
            {
                MinMatch = 3,
                PointsPerPiece = 10,
                CascadeBonus = 0.5f,
                LongMatchBonus = 20,
                HugeMatchBonus = 50
            };
        }

        [Test]
        public void FirstTierHasNoMultiplier()
        {
            Assert.AreEqual(30, ScoreRules.Points(3, 0, Rules()));
        }

        [Test]
        public void EachCascadeTierAddsTheBonusFraction()
        {
            Match3Rules rules = Rules();

            Assert.AreEqual(45, ScoreRules.Points(3, 1, rules), "1.5x on the first cascade.");
            Assert.AreEqual(60, ScoreRules.Points(3, 2, rules), "2x on the second.");
            Assert.AreEqual(125, ScoreRules.Points(5, 3, rules), "2.5x on the third.");
        }

        [Test]
        public void ClearingNothingScoresNothing()
        {
            Assert.AreEqual(0, ScoreRules.Points(0, 4, Rules()));
        }

        [Test]
        public void MinimumLengthMatchEarnsNoLengthBonus()
        {
            Assert.AreEqual(0, ScoreRules.LengthBonus(3, Rules()));
        }

        [Test]
        public void LongerMatchesEarnFlatBonuses()
        {
            Match3Rules rules = Rules();

            Assert.AreEqual(20, ScoreRules.LengthBonus(4, rules));
            Assert.AreEqual(50, ScoreRules.LengthBonus(5, rules));
            Assert.AreEqual(50, ScoreRules.LengthBonus(6, rules), "Anything past five stays at the top bonus.");
        }
    }
}
