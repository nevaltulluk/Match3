using System;
using System.Collections.Generic;
using Code.Configuration;
using Code.Containers;
using Code.Events;
using Code.ServiceLocator;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.Gameplay
{
    // The only class that mutates game state. Everything else either decides timing (Match3.Sim) or
    // draws the result (BoardView). A move resolves in the core instantly, so this drives the
    // presentation of an outcome that is already settled rather than a simulation in progress.
    public sealed class Match3Game : MonoBehaviour, IService
    {
        public enum State
        {
            Intro = 0,
            Idle = 1,
            Swapping = 2,
            Reverting = 3,
            Draining = 4,
            Shuffling = 5,
            GameOver = 6
        }

        [SerializeField] private BoardView _view;

        [Tooltip("How many cascades may be in flight at once. Ships at 1, which makes InputGate refuse " +
                 "every cell while one is draining - the classic single-chain game.")]
        [SerializeField] private int _maxActiveChains = 1;

        [Tooltip("Overrides the level's seed for every level. 0 leaves it to the level. Debug knob.")]
        [SerializeField] private int _seed;

        [Tooltip("Minimum intro time. Input also waits until the entrance drop has finished.")]
        [SerializeField] private float _introSeconds = 1.4f;

        private readonly List<PieceView> _reverting = new List<PieceView>();

        private EventBus _bus;
        private Board _board;
        private MatchSim _sim;
        private Match3Rules _rules;
        private GameSession _session;
        private IRandomSource _random;
        private IRandomSource _shuffleRandom;

        private IReadOnlyList<ResolveStep> _pendingSteps;
        private State _state;
        private float _stateElapsed;
        private bool _limitReached;

        // The deepest tier presented since the board was last quiet. Tracked here rather than in the
        // HUD because overlapping chains make "which tier belongs to this settle" a question only the
        // thing that drives the chains can answer.
        private int _topCascade;

        public bool IsReady { get; set; }

        public State CurrentState => _state;

        // Whether there is a round to interact with at all. Deliberately not a check for State.Idle:
        // that made the state machine the authority and left InputGate - which answers per cell, and
        // is what MaxActiveChains switches on - unreachable. This only excludes the states where
        // there is nothing on the board to touch.
        //
        // It is the coarse guard, and it is what input uses to decide whether to keep reading
        // gestures. Whether a particular move can happen this frame is CanSwapNow's question.
        public bool AcceptsInput =>
            _sim != null
            && !_session.Ended
            && _state != State.Intro
            && _state != State.GameOver;

        // The gate plus the one thing the gate cannot see. Between OnSwapRequested accepting a move
        // and TickState calling BeginChain there is no chain yet, so the gate's activeChains check
        // would pass and a second swap elsewhere on the board would overwrite _pendingSteps.
        //
        // At the shipped cap of 1 this answers as the old State.Idle check did everywhere except
        // Reverting, which holds no chain: the player can now act during the rejection shake instead
        // of waiting it out.
        public bool CanSwapNow(GridPos from, GridPos to) =>
            AcceptsInput && _state != State.Swapping && _sim.CanSwap(_board, from, to);

        public bool CanDetonateNow(GridPos cell) =>
            AcceptsInput && _state != State.Swapping && _sim.CanDetonate(_board, cell);

        public float CellSize => _view.CellSize;

        // Hit-testing and drag feedback are synchronous queries. EventBus is a one-way command
        // channel (SwapRequested already travels on it); it cannot return a piece id this frame.
        public bool TryCellAt(Vector3 world, out GridPos cell) => _view.TryCellAt(world, out cell);

        // The other direction, for anything that has to draw at a cell - the combo popup reads the
        // cells off MatchCleared and needs them in world space.
        public Vector3 WorldCentreOf(GridPos cell) => _view.WorldCentreOf(cell);

        public bool TrySettledPieceAt(GridPos cell, out int pieceId)
        {
            pieceId = Piece.NoId;
            return _sim != null
                   && _sim.Pieces.TrySettledAt(cell, out pieceId)
                   && _board[cell].Id == pieceId;
        }

        // The one fact input needs beyond a piece id: a second tap on a TNT lights it instead of
        // re-selecting it. Read off the board, so it is the same piece the tap has already validated.
        public bool IsTntAt(GridPos cell) =>
            _sim != null && _board.InBounds(cell) && _board[cell].Type == PieceType.Tnt;

        public bool TryCellOfPiece(int pieceId, out GridPos cell)
        {
            cell = default;
            return _sim != null
                   && _sim.Pieces.TryGetTarget(pieceId, out cell)
                   && _board[cell].Id == pieceId;
        }

        public void SetPieceTint(int pieceId, Color color)
        {
            if (_view.TryGetView(pieceId, out PieceView view))
            {
                view.Tint = color;
            }
        }

        public void SetPieceNudge(int pieceId, Vector3 nudge)
        {
            if (_view.TryGetView(pieceId, out PieceView view))
            {
                view.Nudge = nudge;
            }
        }
        
        private void Start()
        {
            // GameContainer has already reported the cause; leaving _sim null keeps Update inert
            // rather than logging the same failure sixty times a second.
            if (MainContainer.Instance == null || GameContainer.Instance == null || _view == null)
            {
                return;
            }

            _bus = MainContainer.Instance.Resolve<EventBus>();

            ConfigurationLoader config = MainContainer.Instance.Resolve<ConfigurationLoader>();
            _rules = config.CreateRules();
            _session = GameContainer.Instance.Resolve<GameSession>();

            if (!_view.Catalog.Validate(_rules.ColorCount, out string problem))
            {
                Debug.LogError($"[{nameof(Match3Game)}] {nameof(PieceVisualCatalog)} is incomplete: {problem}.");
            }

            _view.Animator.Configure(config.CreateTimings());

            // The field wins so it stays useful for reproducing a bug on a level that authors its own
            // board; the level's seed is the default, and only when neither is set does the round deal
            // something new.
            int authored = _seed != 0 ? _seed : _session.Seed;
            int seed = authored != 0 ? authored : Environment.TickCount;
            _random = new SeededRandom(seed);
            _shuffleRandom = SeededRandom.ForShuffle(seed);

            _board = BoardFiller.CreateInitialBoard(_rules, _random);

            _sim = new MatchSim(config.CreateTimings()) { MaxActiveChains = Mathf.Max(1, _maxActiveChains) };
            _sim.Reset(_board);

            _view.Build(_board, _sim);
            _view.PlayEntrance(1f);

            _session.Start();
            _bus.Subscribe<SwapRequested>(OnSwapRequested);
            _bus.Subscribe<DetonateRequested>(OnDetonateRequested);
            _bus.Fire(new GameStarted(
                _board.Width,
                _board.Height,
                _session.LevelNumber,
                _session.BestScore,
                _session.Objective));

            PublishLimit();

            Enter(State.Intro);
            IsReady = true;
        }

        private void OnDestroy()
        {
            _bus?.Unsubscribe<SwapRequested>(OnSwapRequested);
            _bus?.Unsubscribe<DetonateRequested>(OnDetonateRequested);
        }

        private void Update()
        {
            if (_sim == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;

            TickClock(deltaTime);

            // A burst that throws mid-Consume must not skip the state machine: Intro would
            // never end and Idle would never return, which is the same as "the game takes
            // no input".
            try
            {
                TickSim(deltaTime);
            }
            finally
            {
                TickState(deltaTime);
            }
        }

        private void TickClock(float deltaTime)
        {
            if (_state == State.GameOver)
            {
                return;
            }

            if (_session.Tick(deltaTime))
            {
                _limitReached = true;
            }

            // A move level has no clock to report, and publishing one would leave the HUD deciding
            // which widget to believe.
            if (_session.Objective.IsTimed)
            {
                _bus.Fire(new TimeChanged(_session.Remaining, _session.Total));
            }
        }

        // The level's own limit, whichever it is. Fired once at the start so the HUD opens on the
        // full budget rather than on a zero that the first swap corrects.
        private void PublishLimit()
        {
            if (_session.Objective.IsTimed)
            {
                _bus.Fire(new TimeChanged(_session.Remaining, _session.Total));
                return;
            }

            _bus.Fire(new MovesChanged(_session.MovesRemaining, _session.MovesTotal));
        }

        private void TickSim(float deltaTime)
        {
            _sim.Tick(deltaTime);

            float speed = _sim.Backlog.SpeedMultiplier;

            PublishTiers();

            try
            {
                _view.Consume(_sim.Deltas, speed);
            }
            finally
            {
                _sim.ClearEvents();
                _view.SyncArrivals(_sim);
            }
        }

        private void PublishTiers()
        {
            IReadOnlyList<TierPresented> tiers = _sim.Tiers;

            for (int i = 0; i < tiers.Count; i++)
            {
                ResolveStep step = tiers[i].Step;

                if (step.IsShuffle)
                {
                    _bus.Fire(new BoardShuffled(step.ShuffledBoard.Count));
                    continue;
                }

                _topCascade = Mathf.Max(_topCascade, step.CascadeIndex);

                // Score is staged here rather than at accept time so the number climbs with the
                // tier the player is watching.
                int granted = _session.Advance(step.ScoreDelta);
                _bus.Fire(new ScoreChanged(_session.Displayed, granted));
                _bus.Fire(new MatchCleared(step.Cleared, step.CascadeIndex, step.ScoreDelta, tiers[i].ChainId));

                for (int s = 0; s < step.SpecialsCreated.Count; s++)
                {
                    _bus.Fire(new SpecialCreated(step.SpecialsCreated[s].Cell, step.SpecialsCreated[s].Type));
                }
            }
        }

        private void TickState(float deltaTime)
        {
            _stateElapsed += deltaTime;

            switch (_state)
            {
                case State.Intro:
                    if (_stateElapsed >= _introSeconds && !_view.HasAnimatingPieces)
                    {
                        Enter(State.Idle);
                    }

                    break;

                case State.Idle:
                    if (_limitReached || _session.Cleared)
                    {
                        Finish();
                    }

                    break;

                case State.Swapping:
                    // Mostly land the two pieces before the first tier pops, or the match resolves on
                    // top of the swap that caused it. Only mostly: waiting for the last frames of the
                    // swap put a visible beat between the player's input and the board answering,
                    // and the lead is short enough that the pop still starts on a settled pair.
                    if (_sim.Pieces.AllArrived || _stateElapsed >= _sim.Timings.SwapSeconds - _sim.Timings.SwapLeadSeconds)
                    {
                        _sim.BeginChain(_pendingSteps);
                        _pendingSteps = null;
                        Enter(State.Draining);
                    }

                    break;

                case State.Reverting:
                    if (!AnyReverting())
                    {
                        Enter(State.Idle);
                    }

                    break;

                case State.Draining:
                case State.Shuffling:
                    if (_sim.IsIdle)
                    {
                        OnDrained();
                    }

                    break;
            }
        }

        private void OnSwapRequested(SwapRequested request)
        {
            // Not "no", but "not yet": a cell still settling, or a cascade already holding the chain
            // cap. Shaking here would be feedback for a move the player never got to make, and it
            // would enter Reverting from Draining and strand the cascade. Dropped silently instead -
            // BoardInput holds the gesture and retries it the moment the cells settle.
            if (!CanSwapNow(request.From, request.To))
            {
                return;
            }

            SwapOutcome outcome = SwapResolver.TrySwap(
                _board,
                request.From,
                request.To,
                _rules,
                _random,
                resolveDeadlock: false);

            // The one genuine rejection: two settled pieces the player was allowed to move, whose
            // swap makes no match. Only reachable with no chain in flight, so entering Reverting
            // from here can never interrupt a cascade.
            if (!outcome.Valid)
            {
                Reject(request);
                return;
            }

            _session.AddResolved(outcome.TotalScore);
            SpendMove();
            _pendingSteps = outcome.Steps;
            _sim.ApplySwap(request.From, request.To);
            Enter(State.Swapping);
        }

        // Accepted player actions cost a move on a move-limited level. A rejected swap and the
        // shuffle that follows a deadlock are the game's doing, so they are free.
        private void SpendMove()
        {
            if (_session.Objective.IsTimed)
            {
                return;
            }

            if (_session.ConsumeMove())
            {
                _limitReached = true;
            }

            _bus.Fire(new MovesChanged(_session.MovesRemaining, _session.MovesTotal));
        }

        private void OnDetonateRequested(DetonateRequested request)
        {
            // No rejection feedback here. The only way this fails is a cell that stopped being a
            // settled TNT between the tap and this call, and a shake on a piece the player is no
            // longer looking at teaches them nothing.
            if (!CanDetonateNow(request.Cell))
            {
                return;
            }

            SwapOutcome outcome = DetonationResolver.TryDetonate(
                _board,
                request.Cell,
                _rules,
                _random,
                resolveDeadlock: false);

            if (!outcome.Valid)
            {
                return;
            }

            _session.AddResolved(outcome.TotalScore);

            // Lighting a TNT is a move like any other: it is the player spending their turn on the
            // board, and a free detonation would make a move budget mean nothing on a board with one.
            SpendMove();

            // Straight to Draining: nothing changed places, so there is no swap for the first tier
            // to wait on, and the blast starts on the frame the fuse was lit.
            _sim.BeginChain(outcome.Steps);
            Enter(State.Draining);
        }

        private void Reject(SwapRequested request)
        {
            _bus.Fire(new SwapRejected(request.From, request.To));

            _reverting.Clear();

            if (TryLean(request.From, request.To))
            {
                TryLean(request.To, request.From);
                Enter(State.Reverting);
            }
        }

        private bool TryLean(GridPos from, GridPos to)
        {
            if (!_sim.Pieces.TrySettledAt(from, out int pieceId) || !_view.TryGetView(pieceId, out PieceView view))
            {
                return false;
            }

            _view.Animator.RejectShake(view, _view.WorldOf(to), 1f);
            _reverting.Add(view);
            return true;
        }

        private bool AnyReverting()
        {
            for (int i = 0; i < _reverting.Count; i++)
            {
                if (_view.Animator.IsAnimating(_reverting[i].PieceId))
                {
                    return true;
                }
            }

            _reverting.Clear();
            return false;
        }

        private void OnDrained()
        {
            // Whenever everything settles, the view and the board must agree. The same predicate
            // that ends Draining doubles as the assertion, which catches every desync class for
            // the price of one comparison.
#if UNITY_EDITOR
            if (!_sim.AgreesWith(_board))
            {
                Debug.LogError($"[{nameof(Match3Game)}] view and board disagree after a drain.");
            }
#endif

            int owed = _session.Settle();
            if (owed > 0)
            {
                _bus.Fire(new ScoreChanged(_session.Displayed, owed));
            }

            int topCascade = _topCascade;
            _topCascade = 0;

            // The round is decided before the board is repaired. The other order plays a pointless
            // shuffle animation over a level that is already won or lost.
            if (_limitReached || _session.Cleared)
            {
                Finish();
                return;
            }

            // Announced only on a settle the player keeps playing through: a verdict on the cascade
            // sliding in over the end popup would be two announcements fighting for one beat.
            _bus.Fire(new BoardSettled(topCascade));

            // Deadlock is checked on drain rather than inside TrySwap: with overlapping chains one
            // move's end-of-cascade board is not the final board.
            if (!PossibleMoveFinder.HasAnyMove(_board, _rules.MinMatch))
            {
                _sim.BeginChain(new[] { ShuffleResolver.CreateStep(_board, _rules, _shuffleRandom, 0) });
                Enter(State.Shuffling);
                return;
            }

            Enter(State.Idle);
        }

        // The round ends only once the board is quiet, so a cascade in flight when the limit ran out
        // still pays out and the counter climbs into the result popup instead of snapping.
        private void Finish()
        {
            // Read before End, purely so the outcome is computed from the same counters the state
            // machine decided on.
            LevelOutcome outcome = _session.Outcome;

            _session.End();
            Enter(State.GameOver);

            _bus.Fire(new ScoreChanged(_session.Displayed, 0));
            _bus.Fire(new GameEnded(_session.Resolved, _session.LevelNumber, outcome, _session.Objective));
        }

        private void Enter(State state)
        {
            // Reverting can now be left before the shake finishes, because input is accepted during
            // it. The tween itself is killed by whatever moves the piece next; this just drops the
            // references so nothing holds a view that is about to go back in the pool.
            if (_state == State.Reverting && state != State.Reverting)
            {
                _reverting.Clear();
            }

            _state = state;
            _stateElapsed = 0f;
        }
    }
}
