using System;

namespace Match3.Core
{
    public enum PieceType : byte
    {
        Normal = 0,
        Tnt = 1
    }

    public readonly struct Piece : IEquatable<Piece>
    {
        public const byte EmptyColor = 0;
        public const int NoId = 0;

        public static readonly Piece Empty = default;

        public readonly int Id;

        public readonly byte Color;
        public readonly PieceType Type;

        public Piece(byte color, PieceType type = PieceType.Normal)
            : this(NoId, color, type)
        {
        }

        public Piece(int id, byte color, PieceType type = PieceType.Normal)
        {
            Id = id;
            Color = color;
            Type = type;
        }

        public bool IsEmpty => Color == EmptyColor;

        public bool HasId => Id != NoId;

        // Identity is part of equality, because identity is what the shuffle and the input gate are
        // actually checking: two reds in different cells are two different pieces, and a comparison
        // that says otherwise passes while the view and the board disagree.
        public bool Equals(Piece other) => Id == other.Id && Color == other.Color && Type == other.Type;

        // Same colour and kind, regardless of which piece it is. This is the matching question.
        public bool SameKind(Piece other) => Color == other.Color && Type == other.Type;

        public override bool Equals(object obj) => obj is Piece other && Equals(other);

        public override int GetHashCode() => ((Id * 397) ^ Color) * 397 ^ (int)Type;

        public static bool operator ==(Piece left, Piece right) => left.Equals(right);

        public static bool operator !=(Piece left, Piece right) => !left.Equals(right);

        public override string ToString() => IsEmpty ? "-" : $"{Color}{(Type == PieceType.Tnt ? "T" : string.Empty)}";
    }
}
