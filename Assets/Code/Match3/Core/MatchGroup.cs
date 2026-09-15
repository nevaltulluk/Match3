using System.Collections.Generic;

namespace Match3.Core
{
    public sealed class MatchGroup
    {
        public MatchGroup(byte color, IReadOnlyList<GridPos> cells, int length, bool isIntersection)
        {
            Color = color;
            Cells = cells;
            Length = length;
            IsIntersection = isIntersection;
        }

        public byte Color { get; }

        public IReadOnlyList<GridPos> Cells { get; }

        public int Length { get; }

        public bool IsIntersection { get; }

        public bool Contains(GridPos pos)
        {
            for (int i = 0; i < Cells.Count; i++)
            {
                if (Cells[i] == pos)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
