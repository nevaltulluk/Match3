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

        public bool Equals(Piece other) => Color == other.Color && Type == other.Type;

        public override bool Equals(object obj) => obj is Piece other && Equals(other);

        public override int GetHashCode() => (Color * 397) ^ (int)Type;

        public override string ToString() => IsEmpty ? "-" : $"{Color}{(Type == PieceType.Tnt ? "T" : string.Empty)}";
    }
}
