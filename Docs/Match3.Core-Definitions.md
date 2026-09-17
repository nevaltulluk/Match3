# Match3.Core definitions

Public types and functions. Implementations live in `Assets/Code/Match3/Core/`.

BoardBuilder test grids: `A`–`Z` are colors 1–26, lowercase is that color as TNT, `.` is empty, first string is the top row.

```csharp
namespace Match3.Core
{
    public readonly struct GridPos
    {
        public readonly int X;
        public readonly int Y;
        public GridPos(int x, int y);
    }

    public enum PieceType : byte { Normal = 0, Tnt = 1 }

    public readonly struct Piece
    {
        public const byte EmptyColor = 0;
        public const int NoId = 0;
        public static readonly Piece Empty;
        public readonly int Id;
        public readonly byte Color;
        public readonly PieceType Type;
        public Piece(byte color, PieceType type = PieceType.Normal);
        public Piece(int id, byte color, PieceType type = PieceType.Normal);
        public bool IsEmpty { get; }
        public bool HasId { get; }
    }

    public sealed class Board
    {
        public Board(int width, int height);
        public int Width { get; }
        public int Height { get; }
        public int CellCount { get; }
        public Piece this[int x, int y] { get; set; }
        public Piece this[GridPos pos] { get; set; }
        public int NextPieceId();
        public bool InBounds(int x, int y);
        public bool InBounds(GridPos pos);
        public void Swap(GridPos a, GridPos b);
        public static bool IsAdjacent(GridPos a, GridPos b);
        public Board Clone();
    }

    public interface IRandomSource
    {
        int Next(int maxExclusive);
    }

    public sealed class SeededRandom : IRandomSource
    {
        public const int ShuffleSeedXor;
        public SeededRandom(int seed);
        public static SeededRandom ForShuffle(int masterSeed);
        public int Next(int maxExclusive);
    }

    public sealed class Match3Rules
    {
        public int GridWidth;
        public int GridHeight;
        public int ColorCount;
        public int MinMatch;
        public int SpecialMatchLength;
        public int PointsPerPiece;
        public float CascadeBonus;
        public int LongMatchBonus;
        public int HugeMatchBonus;
        public static Match3Rules Default();
    }

    public sealed class MatchGroup
    {
        public MatchGroup(byte color, IReadOnlyList<GridPos> cells, int length, bool isIntersection);
        public byte Color { get; }
        public IReadOnlyList<GridPos> Cells { get; }
        public int Length { get; }
        public bool IsIntersection { get; }
        public bool Contains(GridPos pos);
    }

    public readonly struct Fall
    {
        public readonly GridPos From;
        public readonly GridPos To;
        public Fall(GridPos from, GridPos to);
        public int Distance { get; }
    }

    public readonly struct Spawn
    {
        public readonly GridPos Cell;
        public readonly Piece Piece;
        public Spawn(GridPos cell, Piece piece);
    }

    public readonly struct SpecialCreation
    {
        public readonly GridPos Cell;
        public readonly Piece Piece;
        public readonly int ReplacedId;
        public SpecialCreation(GridPos cell, Piece piece, int replacedId);
        public PieceType Type { get; }
    }

    public sealed class Detonation
    {
        public Detonation(GridPos origin, IReadOnlyList<GridPos> affected);
        public GridPos Origin { get; }
        public IReadOnlyList<GridPos> Affected { get; }
    }

    public sealed class ResolveStep
    {
        public int CascadeIndex;
        public int ScoreDelta;
        public readonly List<GridPos> Cleared;
        public readonly List<SpecialCreation> SpecialsCreated;
        public readonly List<Detonation> Detonations;
        public readonly List<Fall> Falls;
        public readonly List<Spawn> Spawns;
        public bool IsShuffle;
        public readonly List<Spawn> ShuffledBoard;
    }

    public sealed class SwapOutcome
    {
        public static readonly SwapOutcome Rejected;
        public SwapOutcome(bool valid, IReadOnlyList<ResolveStep> steps, int totalScore);
        public bool Valid { get; }
        public IReadOnlyList<ResolveStep> Steps { get; }
        public int TotalScore { get; }
    }

    public static class MatchFinder
    {
        public static List<MatchGroup> Find(Board board, int minMatch);
        public static bool HasAnyMatch(Board board, int minMatch);
        public static bool WouldMatchAt(Board board, GridPos pos, byte color, int minMatch);
    }

    public static class ColorPicker
    {
        public static byte PickNonMatching(Board board, GridPos pos, Match3Rules rules, IRandomSource random);
    }

    public static class CollapseResolver
    {
        public static void Collapse(Board board, Match3Rules rules, IRandomSource random, List<Fall> falls, List<Spawn> spawns);
    }

    public static class BoardFiller
    {
        public static Board CreateInitialBoard(Match3Rules rules, IRandomSource random);
        public static Board FillWithoutMatches(Match3Rules rules, IRandomSource random);
    }

    public static class PossibleMoveFinder
    {
        public static bool HasAnyMove(Board board, int minMatch);
        public static bool TryFindMove(Board board, int minMatch, out GridPos a, out GridPos b);
        public static List<GridPos[]> FindAllMoves(Board board, int minMatch);
    }

    public static class ShuffleResolver
    {
        public static void Shuffle(Board board, Match3Rules rules, IRandomSource random);
        public static ResolveStep CreateStep(Board board, Match3Rules rules, IRandomSource random, int cascadeIndex);
        public static void Snapshot(Board board, List<Spawn> into);
    }

    public static class SwapResolver
    {
        public static SwapOutcome TrySwap(
            Board board,
            GridPos a,
            GridPos b,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock = true,
            IRandomSource shuffleRandom = null);
    }

    public static class DetonationResolver
    {
        public static SwapOutcome TryDetonate(
            Board board,
            GridPos cell,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock = true,
            IRandomSource shuffleRandom = null);
    }

    public static class ScoreRules
    {
        public static int Points(int piecesCleared, int cascadeIndex, Match3Rules rules);
        public static int LengthBonus(int matchLength, Match3Rules rules);
    }
}
```

```csharp
namespace Code
{
    public readonly struct GameStarted
    {
        public readonly int GridWidth;
        public readonly int GridHeight;
        public readonly float RoundSeconds;
        public GameStarted(int gridWidth, int gridHeight, float roundSeconds);
    }

    public readonly struct TimeChanged
    {
        public readonly float Remaining;
        public readonly float Total;
        public TimeChanged(float remaining, float total);
        public float Normalized { get; }
    }

    public readonly struct ScoreChanged
    {
        public readonly int Total;
        public readonly int Delta;
        public ScoreChanged(int total, int delta);
    }

    public readonly struct MatchCleared
    {
        public readonly IReadOnlyList<GridPos> Cells;
        public readonly int Cascade;
        public readonly int ChainId;
        public MatchCleared(IReadOnlyList<GridPos> cells, int cascade, int chainId = 0);
    }

    public readonly struct SpecialCreated
    {
        public readonly GridPos Cell;
        public readonly PieceType Type;
        public SpecialCreated(GridPos cell, PieceType type);
    }

    public readonly struct SwapRejected
    {
        public readonly GridPos From;
        public readonly GridPos To;
        public SwapRejected(GridPos from, GridPos to);
    }

    public readonly struct BoardShuffled
    {
        public readonly int PieceCount;
        public BoardShuffled(int pieceCount);
    }

    public readonly struct GameEnded
    {
        public readonly int Score;
        public readonly bool IsNewBest;
        public GameEnded(int score, bool isNewBest);
    }
}
```
