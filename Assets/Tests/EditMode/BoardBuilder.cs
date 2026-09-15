using System;
using System.Collections.Generic;
using Match3.Core;

namespace Match3.Core.Tests
{
    public static class BoardBuilder
    {
        public static Board Build(params string[] rows)
        {
            if (rows == null || rows.Length == 0)
            {
                throw new ArgumentException("A board needs at least one row.", nameof(rows));
            }

            int height = rows.Length;
            int width = rows[0].Length;
            Board board = new Board(width, height);

            for (int row = 0; row < height; row++)
            {
                if (rows[row].Length != width)
                {
                    throw new ArgumentException($"Row {row} is {rows[row].Length} wide, expected {width}.", nameof(rows));
                }

                int y = height - 1 - row;
                for (int x = 0; x < width; x++)
                {
                    board[x, y] = Parse(rows[row][x], board);
                }
            }

            return board;
        }

        public static Match3Rules RulesFor(
            Board board,
            int colorCount = 5,
            int minMatch = 3,
            int specialMatchLength = 4)
        {
            return new Match3Rules
            {
                GridWidth = board.Width,
                GridHeight = board.Height,
                ColorCount = colorCount,
                MinMatch = minMatch,
                SpecialMatchLength = specialMatchLength,
                PointsPerPiece = 10,
                CascadeBonus = 0.5f,
                LongMatchBonus = 20,
                HugeMatchBonus = 50
            };
        }

        public static bool IsFull(Board board)
        {
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    if (board[x, y].IsEmpty)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static HashSet<int> OccupiedIds(Board board)
        {
            HashSet<int> ids = new HashSet<int>();
            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = board[x, y];
                    if (!piece.IsEmpty)
                    {
                        ids.Add(piece.Id);
                    }
                }
            }

            return ids;
        }

        private static Piece Parse(char symbol, Board board)
        {
            if (symbol == '.')
            {
                return Piece.Empty;
            }

            if (symbol >= 'a' && symbol <= 'z')
            {
                return new Piece(board.NextPieceId(), (byte)(symbol - 'a' + 1), PieceType.Tnt);
            }

            if (symbol >= 'A' && symbol <= 'Z')
            {
                return new Piece(board.NextPieceId(), (byte)(symbol - 'A' + 1));
            }

            throw new ArgumentException($"'{symbol}' is not a valid cell symbol.", nameof(symbol));
        }
    }
}
