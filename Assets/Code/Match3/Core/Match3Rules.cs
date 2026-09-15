namespace Match3.Core
{
    public sealed class Match3Rules
    {
        public int GridWidth = 8;
        public int GridHeight = 8;

        // Four, because that is how many block sprites ship. TNT is a PieceType, not a colour.
        public int ColorCount = 4;
        public int MinMatch = 3;
        public int SpecialMatchLength = 4;
        public int PointsPerPiece = 10;
        public float CascadeBonus = 0.5f;
        public int LongMatchBonus = 20;
        public int HugeMatchBonus = 50;

        public static Match3Rules Default() => new Match3Rules();
    }
}
