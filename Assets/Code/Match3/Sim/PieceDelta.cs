using Match3.Core;

namespace Match3.Sim
{
    public enum PieceDeltaKind : byte
    {
        Added = 0,
        Moved = 1,
        Removed = 2,
        Morphed = 3
    }

    // One change to a piece's target cell. The view consumes a stream of these instead of
    // reading Fall/Spawn as movement instructions, so a retarget mid-flight looks the same
    // as a first assignment.
    public readonly struct PieceDelta
    {
        public readonly int Id;
        public readonly PieceDeltaKind Kind;
        public readonly GridPos From;
        public readonly GridPos To;
        public readonly Piece Piece;

        // Only set on Morphed: the piece this one replaced in place, so the view can
        // reuse that sprite rather than popping it and spawning a new one.
        public readonly int ReplacedId;

        private PieceDelta(int id, PieceDeltaKind kind, GridPos from, GridPos to, Piece piece, int replacedId)
        {
            Id = id;
            Kind = kind;
            From = from;
            To = to;
            Piece = piece;
            ReplacedId = replacedId;
        }

        public static PieceDelta Added(int id, GridPos cell, Piece piece)
            => new PieceDelta(id, PieceDeltaKind.Added, cell, cell, piece, Core.Piece.NoId);

        public static PieceDelta Moved(int id, GridPos from, GridPos to, Piece piece)
            => new PieceDelta(id, PieceDeltaKind.Moved, from, to, piece, Core.Piece.NoId);

        public static PieceDelta Removed(int id, GridPos cell, Piece piece)
            => new PieceDelta(id, PieceDeltaKind.Removed, cell, cell, piece, Core.Piece.NoId);

        public static PieceDelta Morphed(int id, GridPos cell, Piece piece, int replacedId)
            => new PieceDelta(id, PieceDeltaKind.Morphed, cell, cell, piece, replacedId);

        // CollapseResolver only ever moves pieces inside a column, so every downward
        // move is a fall and the view can group them by column.
        public bool IsFall => Kind == PieceDeltaKind.Moved && From.X == To.X && To.Y < From.Y;

        public int FallDistance => From.Y - To.Y;

        public override string ToString() => Kind == PieceDeltaKind.Moved
            ? $"{Kind} {Id}: {From} -> {To}"
            : $"{Kind} {Id} @ {To}";
    }
}
