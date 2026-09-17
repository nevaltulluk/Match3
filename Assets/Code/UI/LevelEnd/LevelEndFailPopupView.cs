using Code.Containers;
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

        [SerializeField] private TMP_Text _headerText;

        [Tooltip("Optional. The score reached against the target that was missed.")]
        [SerializeField] private TMP_Text _targetText;

        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _backToMainMenuButton;

        private GameLoader _loader;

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

            _retryButton.onClick.AddListener(OnRetryClicked);
            _backToMainMenuButton.onClick.AddListener(OnBackToMainMenuClicked);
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

        // A retry replays the level that was lost, so progress is left where it is.
        private void OnRetryClicked() => _loader.LoadCurrentLevel();

        private void OnBackToMainMenuClicked() => _loader.LoadMainMenu();
    }
}
