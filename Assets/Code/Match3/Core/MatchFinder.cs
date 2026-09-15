using System.Collections.Generic;

namespace Match3.Core
{
    public static class MatchFinder
    {
        public static List<MatchGroup> Find(Board board, int minMatch)
        {
            List<Run> runs = CollectRuns(board, minMatch);
            return MergeRuns(runs);
        }

        public static bool HasAnyMatch(Board board, int minMatch)
        {
            for (int y = 0; y < board.Height; y++)
            {
                if (HasRunFrom(board, minMatch, y, horizontal: true))
                {
                    return true;
                }
            }

            for (int x = 0; x < board.Width; x++)
            {
                if (HasRunFrom(board, minMatch, x, horizontal: false))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool WouldMatchAt(Board board, GridPos pos, byte color, int minMatch)
        {
            if (color == Piece.EmptyColor)
            {
                return false;
            }

            int horizontal = 1 + CountSameColor(board, pos, -1, 0, color) + CountSameColor(board, pos, 1, 0, color);
            int vertical = 1 + CountSameColor(board, pos, 0, -1, color) + CountSameColor(board, pos, 0, 1, color);
            return horizontal >= minMatch || vertical >= minMatch;
        }

        private static int CountSameColor(Board board, GridPos pos, int stepX, int stepY, byte color)
        {
            int count = 0;
            int x = pos.X + stepX;
            int y = pos.Y + stepY;

            while (board.InBounds(x, y) && board[x, y].Color == color)
            {
                count++;
                x += stepX;
                y += stepY;
            }

            return count;
        }

        private static bool HasRunFrom(Board board, int minMatch, int line, bool horizontal)
        {
            int length = horizontal ? board.Width : board.Height;
            int runLength = 0;
            byte runColor = Piece.EmptyColor;

            for (int i = 0; i < length; i++)
            {
                Piece piece = horizontal ? board[i, line] : board[line, i];
                if (!piece.IsEmpty && piece.Color == runColor)
                {
                    runLength++;
                }
                else
                {
                    runColor = piece.Color;
                    runLength = piece.IsEmpty ? 0 : 1;
                }

                if (runLength >= minMatch)
                {
                    return true;
                }
            }

            return false;
        }

        private static List<Run> CollectRuns(Board board, int minMatch)
        {
            List<Run> runs = new List<Run>();

            for (int y = 0; y < board.Height; y++)
            {
                ScanLine(board, minMatch, runs, y, horizontal: true);
            }

            for (int x = 0; x < board.Width; x++)
            {
                ScanLine(board, minMatch, runs, x, horizontal: false);
            }

            return runs;
        }

        private static void ScanLine(Board board, int minMatch, List<Run> runs, int line, bool horizontal)
        {
            int length = horizontal ? board.Width : board.Height;
            int start = 0;
            byte runColor = Piece.EmptyColor;

            for (int i = 0; i <= length; i++)
            {
                Piece piece = i < length
                    ? (horizontal ? board[i, line] : board[line, i])
                    : Piece.Empty;

                if (piece.IsEmpty || piece.Color != runColor)
                {
                    int runLength = i - start;
                    if (runColor != Piece.EmptyColor && runLength >= minMatch)
                    {
                        runs.Add(BuildRun(runColor, start, runLength, line, horizontal));
                    }

                    runColor = piece.Color;
                    start = i;
                }
            }
        }

        private static Run BuildRun(byte color, int start, int length, int line, bool horizontal)
        {
            GridPos[] cells = new GridPos[length];
            for (int i = 0; i < length; i++)
            {
                cells[i] = horizontal ? new GridPos(start + i, line) : new GridPos(line, start + i);
            }

            return new Run(color, cells);
        }

        private static List<MatchGroup> MergeRuns(List<Run> runs)
        {
            List<MatchGroup> groups = new List<MatchGroup>();
            if (runs.Count == 0)
            {
                return groups;
            }

            int[] parent = new int[runs.Count];
            for (int i = 0; i < parent.Length; i++)
            {
                parent[i] = i;
            }

            Dictionary<GridPos, int> owner = new Dictionary<GridPos, int>();
            for (int i = 0; i < runs.Count; i++)
            {
                foreach (GridPos cell in runs[i].Cells)
                {
                    if (owner.TryGetValue(cell, out int other))
                    {
                        Union(parent, i, other);
                    }
                    else
                    {
                        owner[cell] = i;
                    }
                }
            }

            List<int> rootOrder = new List<int>();
            Dictionary<int, List<int>> byRoot = new Dictionary<int, List<int>>();
            for (int i = 0; i < runs.Count; i++)
            {
                int root = Find(parent, i);
                if (!byRoot.TryGetValue(root, out List<int> members))
                {
                    members = new List<int>();
                    byRoot[root] = members;
                    rootOrder.Add(root);
                }

                members.Add(i);
            }

            foreach (int root in rootOrder)
            {
                List<int> memberRuns = byRoot[root];
                List<GridPos> cells = new List<GridPos>();
                HashSet<GridPos> seen = new HashSet<GridPos>();
                int longest = 0;

                foreach (int runIndex in memberRuns)
                {
                    Run run = runs[runIndex];
                    longest = run.Cells.Length > longest ? run.Cells.Length : longest;
                    foreach (GridPos cell in run.Cells)
                    {
                        if (seen.Add(cell))
                        {
                            cells.Add(cell);
                        }
                    }
                }

                groups.Add(new MatchGroup(runs[memberRuns[0]].Color, cells, longest, memberRuns.Count > 1));
            }

            return groups;
        }

        private static int Find(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }

            return i;
        }

        private static void Union(int[] parent, int a, int b)
        {
            int rootA = Find(parent, a);
            int rootB = Find(parent, b);
            if (rootA != rootB)
            {
                parent[rootB] = rootA;
            }
        }

        private readonly struct Run
        {
            public readonly byte Color;
            public readonly GridPos[] Cells;

            public Run(byte color, GridPos[] cells)
            {
                Color = color;
                Cells = cells;
            }
        }
    }
}
