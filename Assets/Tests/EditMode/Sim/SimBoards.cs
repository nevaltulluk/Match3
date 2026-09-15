using Match3.Core;
using Match3.Core.Tests;

namespace Match3.Sim.Tests
{
    public static class SimBoards
    {
        public static readonly GridPos FourMatchFrom = new GridPos(0, 2);
        public static readonly GridPos FourMatchTo = new GridPos(1, 2);

        // Two colours short of a match anywhere. Wide enough for adjacency, tall enough that
        // gravity has somewhere to go.
        public static Board Small()
        {
            return BoardBuilder.Build(
                "AB",
                "BA",
                "AB");
        }

        // No match on the board as authored. Swapping FourMatchFrom with FourMatchTo lines up a
        // vertical four in column 0, which is exactly SpecialMatchLength, so the move both
        // clears and mints a TNT.
        public static Board FourMatch()
        {
            return BoardBuilder.Build(
                "DCDCDC",
                "CDCDCD",
                "ACDCDC",
                "BACDCD",
                "ABDCDC",
                "ACCDCD");
        }

        public static Match3Rules Rules(Board board) => BoardBuilder.RulesFor(board, colorCount: 4);
    }
}
