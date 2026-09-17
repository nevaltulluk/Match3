using System.Collections.Generic;
using Match3.Core;

namespace Match3.Sim
{
    // The single object the Unity layer holds: everything that depends on animation timing, with
    // no UnityEngine reference, which is what lets the soak tests drive thousands of moves through
    // this exact model in a couple of seconds.
    public sealed class MatchSim
    {
        private readonly List<ResolveChain> _chains = new List<ResolveChain>();
        private readonly List<PieceDelta> _deltas = new List<PieceDelta>();
        private readonly List<TierPresented> _tiers = new List<TierPresented>();
        private readonly Backlog _backlog;
        private SimTimings _timings;
        private int _nextChainId = 1;

        public MatchSim(SimTimings timings)
        {
            _timings = timings;
            _backlog = new Backlog(timings.MaxPlaybackSpeed);
            Pieces = new PieceTracker();
            Gate = new InputGate(Pieces);
        }

        public PieceTracker Pieces { get; }

        public InputGate Gate { get; }

        public Backlog Backlog => _backlog;

        public SimTimings Timings => _timings;

        public IReadOnlyList<ResolveChain> ActiveChains => _chains;

        public int ChainCount => _chains.Count;

        // The whole concurrency switch. At 1 a draining board accepts no input, which is exactly
        // the classic Idle gate; above 1 the gate falls through to its per-cell checks.
        public int MaxActiveChains
        {
            get => Gate.MaxActiveChains;
            set => Gate.MaxActiveChains = value;
        }

        // Accumulated since the last ClearEvents. The view drains these each frame.
        public IReadOnlyList<PieceDelta> Deltas => _deltas;

        public IReadOnlyList<TierPresented> Tiers => _tiers;

        public int PendingTiers
        {
            get
            {
                int pending = 0;
                for (int i = 0; i < _chains.Count; i++)
                {
                    pending += _chains[i].PendingTiers;
                }

                return pending;
            }
        }

        // A predicate over state, never a chained tween callback: any frame is inspectable, and
        // interrupting playback is just dropping the chain rather than stranding a half-run chain
        // of callbacks holding state nothing can see.
        public bool IsIdle => _chains.Count == 0 && Pieces.AllArrived;

        public void Reset(Board board)
        {
            _chains.Clear();
            _deltas.Clear();
            _tiers.Clear();
            _backlog.Reset();
            Pieces.Reset(board);
        }

        public bool CanSwap(Board board, GridPos a, GridPos b) => Gate.CanSwap(board, a, b, _chains.Count);

        public bool CanDetonate(Board board, GridPos cell) => Gate.CanDetonate(board, cell, _chains.Count);

        // The board is already at its final state by the time this is called - TrySwap resolved
        // the whole cascade - so the swap itself is retargeted here and the tiers are played
        // back over the following ticks.
        public ResolveChain BeginChain(IReadOnlyList<ResolveStep> steps, GridPos a, GridPos b)
        {
            ApplySwap(a, b);
            return BeginChain(steps);
        }

        // Retargets just the two swapped pieces. Kept separate so the caller can let the swap land
        // before the first tier's pops start, instead of both playing over each other.
        public void ApplySwap(GridPos a, GridPos b) => Pieces.SwapTargets(a, b, _deltas);

        public ResolveChain BeginChain(IReadOnlyList<ResolveStep> steps)
        {
            ResolveChain chain = new ResolveChain(_nextChainId++, steps, _timings);
            _chains.Add(chain);
            return chain;
        }

        public void Tick(ISimClock clock) => Tick(clock.DeltaTime);

        public void Tick(float deltaTime)
        {
            _backlog.Tick(deltaTime, PendingTiers);

            float speed = _backlog.SpeedMultiplier;

            for (int i = 0; i < _chains.Count; i++)
            {
                ResolveChain chain = _chains[i];

                // Re-read arrival per chain: an earlier chain's falls in this same tick make
                // pieces pending again, and a stale flag would let a later chain skip ahead.
                switch (chain.Tick(deltaTime, speed, Pieces.AllArrived))
                {
                    case ChainTick.TierClears:
                        ApplyClears(chain.CurrentStep);
                        _tiers.Add(new TierPresented(chain.Id, chain.TierIndex, chain.CurrentStep));
                        _backlog.Advance();
                        break;

                    case ChainTick.TierFalls:
                        ApplyFalls(chain.CurrentStep);
                        _backlog.Advance();
                        break;
                }
            }

            for (int i = _chains.Count - 1; i >= 0; i--)
            {
                if (_chains[i].IsComplete)
                {
                    _chains.RemoveAt(i);
                }
            }
        }

        public bool MarkArrived(int pieceId) => Pieces.MarkArrived(pieceId);

        public void ClearEvents()
        {
            _deltas.Clear();
            _tiers.Clear();
        }

        // Sync straight to the board, discarding staged playback. Used after a shuffle, and the
        // path more than one concurrent chain would take, since overlapping step lists can no
        // longer be replayed in order.
        public void Reconcile(Board board) => Pieces.Reconcile(board, _deltas);

        // The editor-only assertion and the headless test oracle: whenever the board drains,
        // the view and the board must agree exactly.
        public bool AgreesWith(Board board) => IsIdle && Pieces.MatchesBoard(board);

        private void ApplyClears(ResolveStep step)
        {
            if (step == null || step.IsShuffle)
            {
                return;
            }

            Pieces.ApplySpecials(step.SpecialsCreated, _deltas);
            Pieces.ApplyCleared(step.Cleared, _deltas);
        }

        private void ApplyFalls(ResolveStep step)
        {
            if (step == null)
            {
                return;
            }

            if (step.IsShuffle)
            {
                Pieces.ReconcileSnapshot(step.ShuffledBoard, _deltas);
                return;
            }

            Pieces.ApplyFalls(step.Falls, _deltas);
            Pieces.ApplySpawns(step.Spawns, _deltas);
        }
    }
}
