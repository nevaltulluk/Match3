using System.Collections.Generic;

namespace Match3.Core
{
    public static class SwapResolver
    {
        private const int MaxCascades = 100;

        public static SwapOutcome TrySwap(
            Board board,
            GridPos a,
            GridPos b,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock = true,
            IRandomSource shuffleRandom = null)
        {
            if (!board.InBounds(a) || !board.InBounds(b) || !Board.IsAdjacent(a, b))
            {
                return SwapOutcome.Rejected;
            }

            board.Swap(a, b);

            List<MatchGroup> groups = MatchFinder.Find(board, rules.MinMatch);
            bool detonateSwappedTnts = board[a].Type == PieceType.Tnt || board[b].Type == PieceType.Tnt;

            // A TNT is its own match: swapping it onto any neighbour is enough to light the fuse.
            if (groups.Count == 0 && !detonateSwappedTnts)
            {
                board.Swap(a, b);
                return SwapOutcome.Rejected;
            }

            List<ResolveStep> steps = new List<ResolveStep>();
            int totalScore = 0;
            int cascade = 0;

            while ((groups.Count > 0 || detonateSwappedTnts) && cascade < MaxCascades)
            {
                bool isPlayerTier = cascade == 0;
                ResolveStep step = ResolveTier(
                    board,
                    groups,
                    cascade,
                    isPlayerTier ? a : (GridPos?)null,
                    isPlayerTier ? b : (GridPos?)null,
                    detonateSwappedTnts,
                    rules,
                    random);

                detonateSwappedTnts = false;

                steps.Add(step);
                totalScore += step.ScoreDelta;
                cascade++;

                groups = MatchFinder.Find(board, rules.MinMatch);
            }

            if (resolveDeadlock && !PossibleMoveFinder.HasAnyMove(board, rules.MinMatch))
            {
                steps.Add(ShuffleResolver.CreateStep(board, rules, shuffleRandom ?? random, cascade));
            }

            return new SwapOutcome(true, steps, totalScore);
        }

        private static ResolveStep ResolveTier(
            Board board,
            List<MatchGroup> groups,
            int cascade,
            GridPos? swappedA,
            GridPos? swappedB,
            bool detonateSwappedTnts,
            Match3Rules rules,
            IRandomSource random)
        {
            ResolveStep step = new ResolveStep { CascadeIndex = cascade };

            HashSet<GridPos> cleared = new HashSet<GridPos>();
            HashSet<GridPos> survivors = new HashSet<GridPos>();
            int lengthBonus = 0;

            if (detonateSwappedTnts)
            {
                PrimeSwappedTnt(board, swappedA, cleared);
                PrimeSwappedTnt(board, swappedB, cleared);
            }

            foreach (MatchGroup group in groups)
            {
                lengthBonus += ScoreRules.LengthBonus(group.Length, rules);

                foreach (GridPos cell in group.Cells)
                {
                    cleared.Add(cell);
                }

                if (group.Length < rules.SpecialMatchLength && !group.IsIntersection)
                {
                    continue;
                }

                GridPos specialCell = ChooseSpecialCell(board, group, swappedA, swappedB);
                survivors.Add(specialCell);
                Piece replaced = board[specialCell];
                Piece tnt = new Piece(board.NextPieceId(), group.Color, PieceType.Tnt);
                step.SpecialsCreated.Add(new SpecialCreation(specialCell, tnt, replaced.Id));
            }

            foreach (GridPos survivor in survivors)
            {
                cleared.Remove(survivor);
            }

            Detonate(board, cleared, survivors, step);

            foreach (SpecialCreation special in step.SpecialsCreated)
            {
                board[special.Cell] = special.Piece;
            }

            step.Cleared.AddRange(Ordered(cleared));
            foreach (GridPos cell in step.Cleared)
            {
                board[cell] = Piece.Empty;
            }

            step.ScoreDelta = ScoreRules.Points(step.Cleared.Count, cascade, rules) + lengthBonus;

            CollapseResolver.Collapse(board, rules, random, step.Falls, step.Spawns);

            return step;
        }

        private static void PrimeSwappedTnt(Board board, GridPos? cell, HashSet<GridPos> cleared)
        {
            if (cell.HasValue && board[cell.Value].Type == PieceType.Tnt)
            {
                cleared.Add(cell.Value);
            }
        }

        private static void Detonate(Board board, HashSet<GridPos> cleared, HashSet<GridPos> survivors, ResolveStep step)
        {
            Queue<GridPos> pending = new Queue<GridPos>();
            HashSet<GridPos> detonated = new HashSet<GridPos>();

            foreach (GridPos cell in Ordered(cleared))
            {
                if (board[cell].Type == PieceType.Tnt && detonated.Add(cell))
                {
                    pending.Enqueue(cell);
                }
            }

            while (pending.Count > 0)
            {
                GridPos origin = pending.Dequeue();
                List<GridPos> affected = new List<GridPos>();

                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0)
                        {
                            continue;
                        }

                        GridPos cell = new GridPos(origin.X + dx, origin.Y + dy);
                        if (!board.InBounds(cell) || board[cell].IsEmpty || survivors.Contains(cell))
                        {
                            continue;
                        }

                        affected.Add(cell);
                        cleared.Add(cell);

                        if (board[cell].Type == PieceType.Tnt && detonated.Add(cell))
                        {
                            pending.Enqueue(cell);
                        }
                    }
                }

                step.Detonations.Add(new Detonation(origin, affected));
            }
        }

        private static GridPos ChooseSpecialCell(Board board, MatchGroup group, GridPos? swappedA, GridPos? swappedB)
        {
            if (swappedA.HasValue && group.Contains(swappedA.Value) && board[swappedA.Value].Type == PieceType.Normal)
            {
                return swappedA.Value;
            }

            if (swappedB.HasValue && group.Contains(swappedB.Value) && board[swappedB.Value].Type == PieceType.Normal)
            {
                return swappedB.Value;
            }

            GridPos middle = group.Cells[group.Cells.Count / 2];
            if (board[middle].Type == PieceType.Normal)
            {
                return middle;
            }

            foreach (GridPos cell in group.Cells)
            {
                if (board[cell].Type == PieceType.Normal)
                {
                    return cell;
                }
            }

            return middle;
        }

        private static List<GridPos> Ordered(HashSet<GridPos> cells)
        {
            List<GridPos> ordered = new List<GridPos>(cells);
            ordered.Sort((left, right) => left.Y != right.Y ? left.Y - right.Y : left.X - right.X);
            return ordered;
        }
    }
}
