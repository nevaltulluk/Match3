using Code.Containers;
using Code.Lives;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Shown over the finished board when the round is lost. A level is limited either by time or by
    // moves, and that is the only thing separating the two headers, so the summary's limit picks one
    // rather than the caller passing a string.
    //
    // Only a level with a target can be lost. A timed score-attack round has nothing to fail, so it
    // always ends on the success screen.
    public sealed class LevelEndFailPopupView : MonoBehaviour
    {
        private const string NoTimeHeader = "NO TIME!";
        private const string NoMovesHeader = "NO MOVES!";
        private const string TargetFormat = "{0:n0} / {1:n0}";
        private const string NextLifeFormat = "Next life in {0}";

        [SerializeField] private TMP_Text _headerText;

        [Tooltip("Optional. The score reached against the target that was missed.")]
        [SerializeField] private TMP_Text _targetText;

        [Tooltip("Optional. Why Retry is unavailable, and how long until it is not. Shown only at zero lives.")]
        [SerializeField] private TMP_Text _noLivesText;

        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _backToMainMenuButton;

        private GameLoader _loader;
        private LivesService _lives;

        private void Start()
        {
            // MainContainer comes from InitScene on DontDestroyOnLoad, so entering play on GameScene
            // directly leaves nothing to resolve.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(LevelEndFailPopupView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            _loader = MainContainer.Instance.Resolve<GameLoader>();
            _lives = MainContainer.Instance.Resolve<LivesService>();

            _retryButton.onClick.AddListener(OnRetryClicked);
            _backToMainMenuButton.onClick.AddListener(OnBackToMainMenuClicked);
        }

        // The life spent on this loss may have been the last one, and the only thing that gives it
        // back is the wall clock, so the state is polled while the popup is up. A dead Retry button
        // with no explanation reads as a bug, hence the countdown beside it.
        private void Update()
        {
            if (_lives == null)
            {
                return;
            }

            _lives.Refresh();
            bool canRetry = _lives.HasLife;

            if (_retryButton != null)
            {
                _retryButton.interactable = canRetry;
            }

            if (_noLivesText != null)
            {
                _noLivesText.gameObject.SetActive(!canRetry);

                if (!canRetry)
                {
                    _noLivesText.text = string.Format(NextLifeFormat, LivesText.Countdown(_lives.TimeUntilNextLife));
                }
            }
        }

        private void OnDestroy()
        {
            if (_retryButton != null)
            {
                _retryButton.onClick.RemoveListener(OnRetryClicked);
            }

            if (_backToMainMenuButton != null)
            {
                _backToMainMenuButton.onClick.RemoveListener(OnBackToMainMenuClicked);
            }
        }

        public void Show(LevelEndSummary summary)
        {
            if (_headerText != null)
            {
                _headerText.text = summary.IsTimed ? NoTimeHeader : NoMovesHeader;
            }

            if (_targetText != null)
            {
                _targetText.text = string.Format(TargetFormat, summary.Score, summary.Objective.TargetScore);
            }

            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        // A retry replays the level that was lost, so progress is left where it is. It costs nothing
        // here: the life was taken when the round was lost, and this is what that life buys.
        private void OnRetryClicked()
        {
            if (_lives != null && !_lives.HasLife)
            {
                return;
            }

            _loader.LoadCurrentLevel();
        }

        private void OnBackToMainMenuClicked() => _loader.LoadMainMenu();
    }
}
