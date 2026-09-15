namespace Match3.Core
{
    public static class ColorPicker
    {
        public static byte PickNonMatching(Board board, GridPos pos, Match3Rules rules, IRandomSource random)
        {
            int offset = random.Next(rules.ColorCount);

            for (int i = 0; i < rules.ColorCount; i++)
            {
                byte color = (byte)((offset + i) % rules.ColorCount + 1);
                if (!MatchFinder.WouldMatchAt(board, pos, color, rules.MinMatch))
                {
                    return color;
                }
            }

            return (byte)(offset + 1);
        }
    }
}
