using System.Collections.Generic;

namespace Match3.Core
{
    public sealed class SwapOutcome
    {
        private static readonly IReadOnlyList<ResolveStep> NoSteps = new ResolveStep[0];

        public static readonly SwapOutcome Rejected = new SwapOutcome(false, NoSteps, 0);

        public SwapOutcome(bool valid, IReadOnlyList<ResolveStep> steps, int totalScore)
        {
            Valid = valid;
            Steps = steps;
            TotalScore = totalScore;
        }

        public bool Valid { get; }

        public IReadOnlyList<ResolveStep> Steps { get; }

        public int TotalScore { get; }
    }
}
