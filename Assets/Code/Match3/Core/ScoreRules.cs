using System;

namespace Match3.Core
{
    public static class ScoreRules
    {
        public static int Points(int piecesCleared, int cascadeIndex, Match3Rules rules)
        {
            if (piecesCleared <= 0)
            {
                return 0;
            }

            float multiplier = 1f + cascadeIndex * rules.CascadeBonus;
            return (int)Math.Round(piecesCleared * rules.PointsPerPiece * multiplier, MidpointRounding.AwayFromZero);
        }

        public static int LengthBonus(int matchLength, Match3Rules rules)
        {
            int extra = matchLength - rules.MinMatch;
            if (extra <= 0)
            {
                return 0;
            }

            return extra == 1 ? rules.LongMatchBonus : rules.HugeMatchBonus;
        }
    }
}
