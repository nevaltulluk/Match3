using Match3.Core;

namespace Code.UI
{
    // Everything a result screen shows, assembled once by LevelEndController. The popups take this
    // rather than reading GameSession or UserDataLoader themselves: whether a score is a new best is a
    // question about saved data, and a view that answers it for itself is a view that can disagree
    // with the file.
    public readonly struct LevelEndSummary
    {
        public LevelEndSummary(int levelNumber, int score, int bestScore, bool isNewBest, LevelObjective objective)
        {
            LevelNumber = levelNumber;
            Score = score;
            BestScore = bestScore;
            IsNewBest = isNewBest;
            Objective = objective;
        }

        public readonly int LevelNumber;
        public readonly int Score;

        // The best on record including this round, so a new best shows the score that just set it.
        public readonly int BestScore;

        public readonly bool IsNewBest;
        public readonly LevelObjective Objective;

        public bool IsScoreAttack => Objective.IsScoreAttack;

        public bool IsTimed => Objective.IsTimed;
    }
}
