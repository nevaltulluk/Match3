using NUnit.Framework;

namespace Match3.Core.Tests
{
    public class LevelObjectiveTests
    {
        [Test]
        public void ScoreAttackRunsUntilTheClockExpires()
        {
            LevelObjective objective = LevelObjective.ScoreAttack(60f);

            Assert.AreEqual(LevelOutcome.InProgress, objective.Evaluate(0, 60f, 0));
            Assert.AreEqual(LevelOutcome.InProgress, objective.Evaluate(4520, 0.5f, 0));
        }

        [Test]
        public void ScoreAttackEndsClearedWhateverTheScore()
        {
            LevelObjective objective = LevelObjective.ScoreAttack(60f);

            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(0, 0f, 0), "A score-attack round cannot be lost.");
            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(9000, 0f, 0));
        }

        [Test]
        public void MoveLevelClearsOnReachingTheTarget()
        {
            LevelObjective objective = LevelObjective.TargetInMoves(20, 1000);

            Assert.AreEqual(LevelOutcome.InProgress, objective.Evaluate(999, 0f, 5));
            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(1000, 0f, 5));
            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(1200, 0f, 5), "Overshooting the target still clears.");
        }

        [Test]
        public void MoveLevelFailsWhenTheBudgetRunsOutShort()
        {
            LevelObjective objective = LevelObjective.TargetInMoves(20, 1000);

            Assert.AreEqual(LevelOutcome.Failed, objective.Evaluate(999, 0f, 0));
        }

        [Test]
        public void TargetLandingOnTheLastMoveIsAWin()
        {
            LevelObjective objective = LevelObjective.TargetInMoves(20, 1000);

            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(1000, 0f, 0), "Cleared is checked before failed.");
        }

        [Test]
        public void TargetLandingOnTheLastSecondIsAWin()
        {
            LevelObjective objective = LevelObjective.TargetInTime(60f, 1000);

            Assert.AreEqual(LevelOutcome.Cleared, objective.Evaluate(1000, 0f, 0));
            Assert.AreEqual(LevelOutcome.Failed, objective.Evaluate(999, 0f, 0));
        }

        [Test]
        public void TimedLevelIgnoresMovesAndMoveLevelIgnoresTheClock()
        {
            LevelObjective timed = LevelObjective.TargetInTime(60f, 1000);
            LevelObjective moves = LevelObjective.TargetInMoves(20, 1000);

            Assert.AreEqual(LevelOutcome.InProgress, timed.Evaluate(0, 30f, 0), "A timed level has no move budget to run out.");
            Assert.AreEqual(LevelOutcome.InProgress, moves.Evaluate(0, 0f, 10), "A move level has no clock to run out.");
        }

        [Test]
        public void NegativeAuthoringIsClampedRatherThanTrusted()
        {
            LevelObjective objective = new LevelObjective(LevelLimit.Time, -10f, -5, -100);

            Assert.AreEqual(0f, objective.Seconds);
            Assert.AreEqual(0, objective.Moves);
            Assert.AreEqual(0, objective.TargetScore);
            Assert.IsTrue(objective.IsScoreAttack, "A target that cannot be reached is score attack, not an instant loss.");
        }
    }
}
