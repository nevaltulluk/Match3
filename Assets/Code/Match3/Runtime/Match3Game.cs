using System;
using System.Collections.Generic;
using Code.Containers;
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

        [Tooltip("Ships at 1, which makes Draining reject every input and reproduces the classic Idle gate.")]
        [SerializeField] private int _maxActiveChains = 1;

        [Tooltip("0 draws a fresh seed each round. Set it to reproduce a run.")]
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
        private bool _timeExpired;

        public bool IsReady { get; set; }

        public State CurrentState => _state;

        // Input asks before it bothers resolving a gesture. The gate is still the authority on a
        // specific pair of cells; this only says whether the game is listening at all.
        public bool AcceptsInput => _sim != null && _state == State.Idle && !_session.Ended;

        public float CellSize => _view.CellSize;

        // Hit-testing and drag feedback are synchronous queries. EventBus is a one-way command
        // channel (SwapRequested already travels on it); it cannot return a piece id this frame.
        public bool TryCellAt(Vector3 world, out GridPos cell) => _view.TryCellAt(world, out cell);

        public bool TrySettledPieceAt(GridPos cell, out int pieceId)
        {
            pieceId = Piece.NoId;
            return _sim != null
                   && _sim.Pieces.TrySettledAt(cell, out pieceId)
                   && _board[cell].Id == pieceId;
        }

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

            int seed = _seed != 0 ? _seed : Environment.TickCount;
            _random = new SeededRandom(seed);
            _shuffleRandom = SeededRandom.ForShuffle(seed);

            _board = BoardFiller.CreateInitialBoard(_rules, _random);

            _sim = new MatchSim(config.CreateTimings()) { MaxActiveChains = Mathf.Max(1, _maxActiveChains) };
            _sim.Reset(_board);

            _view.Build(_board, _sim);
            _view.PlayEntrance(1f);

            _session.Start();
            _bus.Subscribe<SwapRequested>(OnSwapRequested);
            _bus.Fire(new GameStarted(_board.Width, _board.Height, _session.Total));

            Enter(State.Intro);
            IsReady = true;
        }

        private void OnDestroy()
        {
            _bus?.Unsubscribe<SwapRequested>(OnSwapRequested);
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
                _timeExpired = true;
            }

            _bus.Fire(new TimeChanged(_session.Remaining, _session.Total));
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

                // Score is staged here rather than at accept time so the number climbs with the
                // tier the player is watching.
                int granted = _session.Advance(step.ScoreDelta);
                _bus.Fire(new ScoreChanged(_session.Displayed, granted));
                _bus.Fire(new MatchCleared(step.Cleared, step.CascadeIndex, tiers[i].ChainId));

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
                    if (_timeExpired)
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
            if (!AcceptsInput)
            {
                return;
            }

            // A dead board cannot accept anything, so rejection feedback here would just teach the
            // player to keep trying. The shuffle that follows a drain closes that window.
            if (!_sim.CanSwap(_board, request.From, request.To))
            {
                Reject(request);
                return;
            }

            SwapOutcome outcome = SwapResolver.TrySwap(
                _board,
                request.From,
                request.To,
                _rules,
                _random,
                resolveDeadlock: false);

            if (!outcome.Valid)
            {
                Reject(request);
                return;
            }

            _session.AddResolved(outcome.TotalScore);
            _pendingSteps = outcome.Steps;
            _sim.ApplySwap(request.From, request.To);
            Enter(State.Swapping);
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

            // Deadlock is checked on drain rather than inside TrySwap: with overlapping chains one
            // move's end-of-cascade board is not the final board.
            if (!PossibleMoveFinder.HasAnyMove(_board, _rules.MinMatch))
            {
                _sim.BeginChain(new[] { ShuffleResolver.CreateStep(_board, _rules, _shuffleRandom, 0) });
                Enter(State.Shuffling);
                return;
            }

            if (_timeExpired)
            {
                Finish();
                return;
            }

            Enter(State.Idle);
        }

        // The round ends only once the board is quiet, so a cascade in flight when the timer runs
        // out still pays out and the counter climbs into the result popup instead of snapping.
        private void Finish()
        {
            _session.End();
            Enter(State.GameOver);

            _bus.Fire(new ScoreChanged(_session.Displayed, 0));

            // Plan 3 owns high scores; until then nothing claims a new best.
            _bus.Fire(new GameEnded(_session.Resolved, isNewBest: false));
        }

        private void Enter(State state)
        {
            _state = state;
            _stateElapsed = 0f;
        }
    }
}
