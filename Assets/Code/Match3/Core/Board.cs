using System;

namespace Match3.Core
{
    public sealed class Board
    {
        private readonly Piece[] _cells;
        private int _nextPieceId = 1;

        public Board(int width, int height)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "Board dimensions must be positive.");
            }

            Width = width;
            Height = height;
            _cells = new Piece[width * height];
        }

        public int Width { get; }
        public int Height { get; }
        public int CellCount => _cells.Length;

        public Piece this[int x, int y]
        {
            get => _cells[Index(x, y)];
            set => _cells[Index(x, y)] = value;
        }

        public Piece this[GridPos pos]
        {
            get => _cells[Index(pos.X, pos.Y)];
            set => _cells[Index(pos.X, pos.Y)] = value;
        }

        public int NextPieceId() => _nextPieceId++;

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        public bool InBounds(GridPos pos) => InBounds(pos.X, pos.Y);

        public void Swap(GridPos a, GridPos b)
        {
            Piece temp = this[a];
            this[a] = this[b];
            this[b] = temp;
        }

        public static bool IsAdjacent(GridPos a, GridPos b)
        {
            int dx = Math.Abs(a.X - b.X);
            int dy = Math.Abs(a.Y - b.Y);
            return dx + dy == 1;
        }

        public Board Clone()
        {
            Board clone = new Board(Width, Height);
            Array.Copy(_cells, clone._cells, _cells.Length);
            clone._nextPieceId = _nextPieceId;
            return clone;
        }

        private int Index(int x, int y)
        {
            if (!InBounds(x, y))
            {
                throw new IndexOutOfRangeException($"({x}, {y}) is outside a {Width}x{Height} board.");
            }

            return y * Width + x;
        }
    }
}
