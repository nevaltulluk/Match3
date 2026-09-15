using System.Collections.Generic;

namespace Match3.Core
{
    public readonly struct Fall
    {
        public readonly GridPos From;
        public readonly GridPos To;

        public Fall(GridPos from, GridPos to)
        {
            From = from;
            To = to;
        }

        public int Distance => From.Y - To.Y;

        public override string ToString() => $"{From} -> {To}";
    }

    public readonly struct Spawn
    {
        public readonly GridPos Cell;
        public readonly Piece Piece;

        public Spawn(GridPos cell, Piece piece)
        {
            Cell = cell;
            Piece = piece;
        }

        public override string ToString() => $"{Cell} = {Piece}";
    }

    public readonly struct SpecialCreation
    {
        public readonly GridPos Cell;
        public readonly Piece Piece;

        public readonly int ReplacedId;

        public SpecialCreation(GridPos cell, Piece piece, int replacedId)
        {
            Cell = cell;
            Piece = piece;
            ReplacedId = replacedId;
        }

        public PieceType Type => Piece.Type;

        public override string ToString() => $"{Cell} = {Piece} (was {ReplacedId})";
    }

    public sealed class Detonation
    {
        public Detonation(GridPos origin, IReadOnlyList<GridPos> affected)
        {
            Origin = origin;
            Affected = affected;
        }

        public GridPos Origin { get; }

        public IReadOnlyList<GridPos> Affected { get; }
    }

    public sealed class ResolveStep
    {
        public int CascadeIndex;
        public int ScoreDelta;
        public readonly List<GridPos> Cleared = new List<GridPos>();
        public readonly List<SpecialCreation> SpecialsCreated = new List<SpecialCreation>();
        public readonly List<Detonation> Detonations = new List<Detonation>();
        public readonly List<Fall> Falls = new List<Fall>();
        public readonly List<Spawn> Spawns = new List<Spawn>();
        public bool IsShuffle;

        public readonly List<Spawn> ShuffledBoard = new List<Spawn>();
    }
}
