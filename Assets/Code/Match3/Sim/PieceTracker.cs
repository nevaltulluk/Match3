using System.Collections.Generic;
using Match3.Core;

namespace Match3.Sim
{
    // Every piece has two positions: the cell the board says it belongs in (target) and the cell
    // its view actually rests at (settled, absent while it is moving). Keeping both is what makes
    // a desync detectable without asking whether anything is animating.
    // See Docs/ARCHITECTURE.md and Docs/ADR/0005-per-cell-input-gate.md.
    public sealed class PieceTracker
    {
        private readonly Dictionary<int, GridPos> _targets = new Dictionary<int, GridPos>();
        private readonly Dictionary<GridPos, int> _targetAt = new Dictionary<GridPos, int>();
        private readonly Dictionary<int, Piece> _pieces = new Dictionary<int, Piece>();
        private readonly Dictionary<int, GridPos> _settled = new Dictionary<int, GridPos>();
        private readonly Dictionary<GridPos, int> _settledAt = new Dictionary<GridPos, int>();
        private readonly HashSet<int> _pending = new HashSet<int>();

        private readonly List<Spawn> _source = new List<Spawn>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private readonly List<int> _departed = new List<int>();

        public int Count => _targets.Count;

        public int PendingCount => _pending.Count;

        public bool AllArrived => _pending.Count == 0;

        public IReadOnlyDictionary<int, GridPos> Targets => _targets;

        // Adopts the board wholesale with every piece already settled. Used for the opening
        // board, where the view is authored in place rather than animated into it.
        public void Reset(Board board)
        {
            _targets.Clear();
            _targetAt.Clear();
            _pieces.Clear();
            _settled.Clear();
            _settledAt.Clear();
            _pending.Clear();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = board[x, y];
                    if (piece.IsEmpty || !piece.HasId)
                    {
                        continue;
                    }

                    GridPos cell = new GridPos(x, y);
                    _targets[piece.Id] = cell;
                    _targetAt[cell] = piece.Id;
                    _pieces[piece.Id] = piece;
                    _settled[piece.Id] = cell;
                    _settledAt[cell] = piece.Id;
                }
            }
        }

        public bool TryGetTarget(int id, out GridPos cell) => _targets.TryGetValue(id, out cell);

        public bool TryGetSettled(int id, out GridPos cell) => _settled.TryGetValue(id, out cell);

        public bool TryGetPiece(int id, out Piece piece) => _pieces.TryGetValue(id, out piece);

        public bool TryTargetAt(GridPos cell, out int id) => _targetAt.TryGetValue(cell, out id);

        // The gate's whole question: which piece id is the view currently showing at this cell?
        public bool TrySettledAt(GridPos cell, out int id) => _settledAt.TryGetValue(cell, out id);

        public bool IsArrived(int id) => !_pending.Contains(id) && _settled.ContainsKey(id);

        public bool IsPending(int id) => _pending.Contains(id);

        // Called by the view when a piece's tween finishes, which is the only thing that can
        // make a cell legal to touch again.
        public bool MarkArrived(int id)
        {
            if (!_targets.TryGetValue(id, out GridPos target))
            {
                return false;
            }

            Settle(id, target);
            _pending.Remove(id);
            return true;
        }

        public void MarkAllArrived()
        {
            _departed.Clear();
            _departed.AddRange(_pending);

            for (int i = 0; i < _departed.Count; i++)
            {
                MarkArrived(_departed[i]);
            }
        }

        // ---- Choreography: advance targets one resolve tier at a time -------------------
        //
        // SwapResolver mutates the board to its final state in one call, so reconciling straight
        // against it would collapse a whole cascade into a single frame. These replay exactly the
        // mutations ResolveTier made, so the tracker equals the board again at the last tier.

        public void SwapTargets(GridPos a, GridPos b, List<PieceDelta> deltas)
        {
            bool hasA = _targetAt.TryGetValue(a, out int idA);
            bool hasB = _targetAt.TryGetValue(b, out int idB);

            // Both cells are released before either is claimed. A swap is a two-cycle, so doing it
            // one piece at a time would look like each landing on the other's occupied cell.
            if (hasA)
            {
                _targetAt.Remove(a);
            }

            if (hasB)
            {
                _targetAt.Remove(b);
            }

            if (hasA)
            {
                Retarget(idA, b, deltas);
            }

            if (hasB)
            {
                Retarget(idB, a, deltas);
            }
        }

        public void ApplySpecials(IReadOnlyList<SpecialCreation> specials, List<PieceDelta> deltas)
        {
            for (int i = 0; i < specials.Count; i++)
            {
                SpecialCreation special = specials[i];
                Forget(special.ReplacedId);
                Introduce(special.Cell, special.Piece, deltas);
                deltas?.Add(PieceDelta.Morphed(special.Piece.Id, special.Cell, special.Piece, special.ReplacedId));
            }
        }

        public void ApplyCleared(IReadOnlyList<GridPos> cleared, List<PieceDelta> deltas)
        {
            for (int i = 0; i < cleared.Count; i++)
            {
                GridPos cell = cleared[i];
                if (!_targetAt.TryGetValue(cell, out int id))
                {
                    continue;
                }

                _pieces.TryGetValue(id, out Piece piece);
                Forget(id);
                deltas?.Add(PieceDelta.Removed(id, cell, piece));
            }
        }

        public void ApplyFalls(IReadOnlyList<Fall> falls, List<PieceDelta> deltas)
        {
            for (int i = 0; i < falls.Count; i++)
            {
                Fall fall = falls[i];
                if (!_targetAt.TryGetValue(fall.From, out int id))
                {
                    continue;
                }

                Retarget(id, fall.To, deltas);
            }
        }

        public void ApplySpawns(IReadOnlyList<Spawn> spawns, List<PieceDelta> deltas)
        {
            for (int i = 0; i < spawns.Count; i++)
            {
                Spawn spawn = spawns[i];
                if (spawn.Piece.IsEmpty || !spawn.Piece.HasId)
                {
                    continue;
                }

                Introduce(spawn.Cell, spawn.Piece, deltas);
                deltas?.Add(PieceDelta.Added(spawn.Piece.Id, spawn.Cell, spawn.Piece));
            }
        }

        // ---- Authoritative sync --------------------------------------------------------
        //
        // The fallback path: diff against the board itself. Needed after a shuffle, and it is
        // what more than one concurrent chain would run on, since overlapping step lists can
        // no longer be replayed in order.

        public void Reconcile(Board board, List<PieceDelta> deltas)
        {
            _source.Clear();

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    Piece piece = board[x, y];
                    if (piece.IsEmpty || !piece.HasId)
                    {
                        continue;
                    }

                    _source.Add(new Spawn(new GridPos(x, y), piece));
                }
            }

            ReconcileSource(deltas);
        }

        public void ReconcileSnapshot(IReadOnlyList<Spawn> snapshot, List<PieceDelta> deltas)
        {
            _source.Clear();

            for (int i = 0; i < snapshot.Count; i++)
            {
                if (snapshot[i].Piece.IsEmpty || !snapshot[i].Piece.HasId)
                {
                    continue;
                }

                _source.Add(snapshot[i]);
            }

            ReconcileSource(deltas);
        }

        // True when the view and the board agree completely: same pieces, same cells, nothing
        // in flight. Doubles as the editor assertion and the headless test oracle.
        public bool MatchesBoard(Board board)
        {
            int occupied = 0;

            for (int y = 0; y < board.Height; y++)
            {
                for (int x = 0; x < board.Width; x++)
                {
                    GridPos cell = new GridPos(x, y);
                    Piece piece = board[cell];

                    if (piece.IsEmpty)
                    {
                        if (_targetAt.ContainsKey(cell) || _settledAt.ContainsKey(cell))
                        {
                            return false;
                        }

                        continue;
                    }

                    occupied++;

                    if (!_targetAt.TryGetValue(cell, out int targetId) || targetId != piece.Id)
                    {
                        return false;
                    }

                    if (!_settledAt.TryGetValue(cell, out int settledId) || settledId != piece.Id)
                    {
                        return false;
                    }
                }
            }

            return occupied == _targets.Count && _pending.Count == 0;
        }

        private void ReconcileSource(List<PieceDelta> deltas)
        {
            _seen.Clear();
            for (int i = 0; i < _source.Count; i++)
            {
                _seen.Add(_source[i].Piece.Id);
            }

            // Removals first, so a cell is free before whatever moves into it claims it.
            _departed.Clear();
            foreach (KeyValuePair<int, GridPos> entry in _targets)
            {
                if (!_seen.Contains(entry.Key))
                {
                    _departed.Add(entry.Key);
                }
            }

            for (int i = 0; i < _departed.Count; i++)
            {
                int id = _departed[i];
                GridPos cell = _targets[id];
                _pieces.TryGetValue(id, out Piece piece);
                Forget(id);
                deltas?.Add(PieceDelta.Removed(id, cell, piece));
            }

            // Every mover lets go of its old cell before anything claims a new one. A shuffle is a
            // permutation, so without this pass the pieces in a cycle would evict each other.
            for (int i = 0; i < _source.Count; i++)
            {
                int id = _source[i].Piece.Id;
                if (_targets.TryGetValue(id, out GridPos current) && current != _source[i].Cell)
                {
                    ReleaseTargetCell(id);
                }
            }

            for (int i = 0; i < _source.Count; i++)
            {
                Spawn entry = _source[i];
                int id = entry.Piece.Id;

                if (!_targets.TryGetValue(id, out GridPos current))
                {
                    Introduce(entry.Cell, entry.Piece, deltas);
                    deltas?.Add(PieceDelta.Added(id, entry.Cell, entry.Piece));
                    continue;
                }

                _pieces[id] = entry.Piece;

                if (current == entry.Cell)
                {
                    continue;
                }

                Retarget(id, entry.Cell, deltas);
            }
        }

        private void Introduce(GridPos cell, Piece piece, List<PieceDelta> deltas)
        {
            Evict(cell, piece.Id, deltas);
            _pieces[piece.Id] = piece;
            _targets[piece.Id] = cell;
            _targetAt[cell] = piece.Id;
            Unsettle(piece.Id);
            _pending.Add(piece.Id);
        }

        private void Retarget(int id, GridPos cell, List<PieceDelta> deltas)
        {
            GridPos from = _targets.TryGetValue(id, out GridPos previous) ? previous : cell;

            ReleaseTargetCell(id);
            Evict(cell, id, deltas);

            _targets[id] = cell;
            _targetAt[cell] = id;
            Unsettle(id);
            _pending.Add(id);

            _pieces.TryGetValue(id, out Piece piece);
            deltas?.Add(PieceDelta.Moved(id, from, cell, piece));
        }

        // Exactly one piece may target a cell. That invariant is what stops two views from both
        // claiming to be drawn there, and it is only ever threatened by a chain whose remaining
        // tiers describe a board that has since moved on - in which case the piece already
        // sitting in the destination is the stale one and the board will restore it on the next
        // Reconcile if it really is still there.
        private void Evict(GridPos cell, int claimant, List<PieceDelta> deltas)
        {
            if (!_targetAt.TryGetValue(cell, out int occupant) || occupant == claimant)
            {
                return;
            }

            _pieces.TryGetValue(occupant, out Piece piece);
            Forget(occupant);
            deltas?.Add(PieceDelta.Removed(occupant, cell, piece));
        }

        private void ReleaseTargetCell(int id)
        {
            if (_targets.TryGetValue(id, out GridPos cell)
                && _targetAt.TryGetValue(cell, out int occupant)
                && occupant == id)
            {
                _targetAt.Remove(cell);
            }
        }

        private void Forget(int id)
        {
            ReleaseTargetCell(id);
            Unsettle(id);
            _targets.Remove(id);
            _pieces.Remove(id);
            _pending.Remove(id);
        }

        private void Settle(int id, GridPos cell)
        {
            // Whoever was showing at this cell is no longer there. Leaving the stale entry would
            // hand the gate a lie. It is deliberately not marked pending again: two pieces
            // wanting the same cell would trade the slot back and forth forever, and a hung
            // board is a far worse failure than one frame of an over-permissive gate.
            if (_settledAt.TryGetValue(cell, out int previousOccupant) && previousOccupant != id)
            {
                _settled.Remove(previousOccupant);
            }

            Unsettle(id);
            _settled[id] = cell;
            _settledAt[cell] = id;
        }

        private void Unsettle(int id)
        {
            if (!_settled.TryGetValue(id, out GridPos cell))
            {
                return;
            }

            _settled.Remove(id);

            if (_settledAt.TryGetValue(cell, out int occupant) && occupant == id)
            {
                _settledAt.Remove(cell);
            }
        }
    }
}
