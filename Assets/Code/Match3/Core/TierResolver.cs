using System.Collections.Generic;

namespace Match3.Core
{
    // The cascade, shared by every way a player can start one. A move only decides what the first
    // tier begins with - a swap hands over the two cells it moved, a tap hands over the TNT it lit -
    // and from there the work is identical either way: resolve a tier, collapse, look at what the
    // collapse produced, resolve that too. Keeping one loop is what stops the two entry points
    // drifting apart on scoring, chained detonations or where a new TNT lands.
    internal static class TierResolver
    {
        private const int MaxCascades = 100;

        // touchedA and touchedB are the cells the player's own move involved, and they only matter
        // for the first tier: a TNT the move earns prefers to appear under the finger rather than in
        // the middle of the line. lightTouchedTnts is the fuse - a TNT already standing on one of
        // those cells goes off whether or not it is part of a colour match, which is what makes both
        // "swap a TNT with a neighbour" and "tap a TNT twice" legal moves with no match involved.
        //
        // groups is the caller's own match scan, passed in because a swap has to look at it before
        // it can decide whether the move was legal at all.
        public static SwapOutcome RunCascade(
            Board board,
            List<MatchGroup> groups,
            GridPos? touchedA,
            GridPos? touchedB,
            bool lightTouchedTnts,
            Match3Rules rules,
            IRandomSource random,
            bool resolveDeadlock,
            IRandomSource shuffleRandom)
        {
            List<ResolveStep> steps = new List<ResolveStep>();
            int totalScore = 0;
            int cascade = 0;

            while ((groups.Count > 0 || lightTouchedTnts) && cascade < MaxCascades)
            {
                bool isPlayerTier = cascade == 0;
                ResolveStep step = ResolveTier(
                    board,
                    groups,
                    cascade,
                    isPlayerTier ? touchedA : null,
                    isPlayerTier ? touchedB : null,
                    lightTouchedTnts,
                    rules,
                    random);

                lightTouchedTnts = false;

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
            GridPos? touchedA,
            GridPos? touchedB,
            bool lightTouchedTnts,
            Match3Rules rules,
            IRandomSource random)
        {
            ResolveStep step = new ResolveStep { CascadeIndex = cascade };

            HashSet<GridPos> cleared = new HashSet<GridPos>();
            HashSet<GridPos> survivors = new HashSet<GridPos>();
            int lengthBonus = 0;

            if (lightTouchedTnts)
            {
                PrimeTnt(board, touchedA, cleared);
                PrimeTnt(board, touchedB, cleared);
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

                GridPos specialCell = ChooseSpecialCell(board, group, touchedA, touchedB);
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

        private static void PrimeTnt(Board board, GridPos? cell, HashSet<GridPos> cleared)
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

        private static GridPos ChooseSpecialCell(Board board, MatchGroup group, GridPos? touchedA, GridPos? touchedB)
        {
            if (touchedA.HasValue && group.Contains(touchedA.Value) && board[touchedA.Value].Type == PieceType.Normal)
            {
                return touchedA.Value;
            }

            if (touchedB.HasValue && group.Contains(touchedB.Value) && board[touchedB.Value].Type == PieceType.Normal)
            {
                return touchedB.Value;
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
