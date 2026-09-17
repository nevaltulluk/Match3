using Code.Containers;
using Code.Events;
using Code.Gameplay;
using Match3.Core;
using TMPro;
using UnityEngine;

namespace Code.UI
{
    // The only HUD class that talks to the bus. The widgets under it are setters, which keeps the
    // subscription list in one place and lets any of them be replaced without touching gameplay.
    //
    // One prefab serves both level kinds: the clock and the move counter are the same widget slot, and
    // GameStarted says which one this level needs.
    public sealed class GameHud : MonoBehaviour
    {
        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private ScoreView _score;

        [Tooltip("Shown on a timed level.")]
        [SerializeField] private TimerView _timer;

        [Tooltip("Shown on a move-limited level.")]
        [SerializeField] private MovesView _moves;

        [SerializeField] private ComboPopup _combo;

        [Tooltip("The verdict on a finished chain, across the middle of the screen.")]
        [SerializeField] private ComboBanner _banner;

        private EventBus _bus;
        private Match3Game _game;

        // Subscribed in Awake, not Start. GameStarted is fired from Match3Game.Start, and Unity
        // guarantees no Start order between two scene objects, so a HUD that subscribes in Start can
        // miss the one message it configures itself from. Both containers register in Awake and
        // Container runs at -2, so there is nothing to wait for.
        private void Awake()
        {
            if (MainContainer.Instance == null || GameContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(GameHud)}] No container. Enter play from InitScene.");
                return;
            }

            _bus = MainContainer.Instance.Resolve<EventBus>();
            _game = GameContainer.Instance.Resolve<Match3Game>();

            _bus.Subscribe<GameStarted>(OnGameStarted);
            _bus.Subscribe<ScoreChanged>(OnScoreChanged);
            _bus.Subscribe<TimeChanged>(OnTimeChanged);
            _bus.Subscribe<MovesChanged>(OnMovesChanged);
            _bus.Subscribe<MatchCleared>(OnMatchCleared);
            _bus.Subscribe<BoardSettled>(OnBoardSettled);
        }

        private void OnDestroy()
        {
            if (_bus == null)
            {
                return;
            }

            _bus.Unsubscribe<GameStarted>(OnGameStarted);
            _bus.Unsubscribe<ScoreChanged>(OnScoreChanged);
            _bus.Unsubscribe<TimeChanged>(OnTimeChanged);
            _bus.Unsubscribe<MovesChanged>(OnMovesChanged);
            _bus.Unsubscribe<MatchCleared>(OnMatchCleared);
            _bus.Unsubscribe<BoardSettled>(OnBoardSettled);
        }

        private void OnGameStarted(GameStarted started)
        {
            if (_levelText != null)
            {
                _levelText.SetText("LEVEL {0}", started.LevelNumber);
            }

            if (_score != null)
            {
                _score.Configure(started.Objective, started.BestScore);
            }

            bool isTimed = started.Objective.Limit == LevelLimit.Time;

            if (_timer != null)
            {
                _timer.gameObject.SetActive(isTimed);
            }

            if (_moves != null)
            {
                _moves.gameObject.SetActive(!isTimed);
            }
        }

        private void OnScoreChanged(ScoreChanged changed)
        {
            if (_score != null)
            {
                _score.SetScore(changed.Total);
            }
        }

        private void OnTimeChanged(TimeChanged changed)
        {
            if (_timer != null)
            {
                _timer.SetTime(changed.Remaining, changed.Total);
            }
        }

        private void OnMovesChanged(MovesChanged changed)
        {
            if (_moves != null)
            {
                _moves.SetMoves(changed.Remaining, changed.Total);
            }
        }

        // The label floats over the middle of the match rather than over one end of it, so a
        // five-in-a-row reads as one clear instead of pointing at an arbitrary piece.
        private void OnMatchCleared(MatchCleared cleared)
        {
            if (_combo == null || _game == null || cleared.Cells == null || cleared.Cells.Count == 0)
            {
                return;
            }

            Vector3 centre = Vector3.zero;

            for (int i = 0; i < cleared.Cells.Count; i++)
            {
                centre += _game.WorldCentreOf(cleared.Cells[i]);
            }

            _combo.Show(cleared.Points, cleared.Cascade, centre / cleared.Cells.Count);
        }

        // The banner decides for itself whether a chain this deep is worth announcing, so the HUD does
        // not hold a copy of that threshold.
        private void OnBoardSettled(BoardSettled settled)
        {
            if (_banner != null)
            {
                _banner.Show(settled.Multiplier);
            }
        }
    }
}
