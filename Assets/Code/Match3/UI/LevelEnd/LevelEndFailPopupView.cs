using Code.Containers;
using Code.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Shown over the finished board when the level is lost. A level is limited either by time or by
    // moves, and that is the only thing separating the two headers, so it is one flag rather than a
    // string the caller passes in.
    public sealed class LevelEndFailPopupView : MonoBehaviour
    {
        private const string NoTimeHeader = "No Time!";
        private const string NoMovesHeader = "No Moves!";

        [SerializeField] private GameData _gameData;
        [SerializeField] private LevelList _levels;

        [SerializeField] private TMP_Text _headerText;

        [Tooltip("On for a level limited by time, off for one limited by moves.")]
        [SerializeField] private bool _isTimedLevel = true;

        [SerializeField] private Button _retryButton;
        [SerializeField] private Button _backToMainMenuButton;

        private GameLoader _loader;

        public bool IsTimedLevel => _isTimedLevel;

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

            ApplyHeader();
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

        public void SetTimedLevel(bool isTimedLevel)
        {
            _isTimedLevel = isTimedLevel;
            ApplyHeader();
        }

        public void Show(bool isTimedLevel)
        {
            SetTimedLevel(isTimedLevel);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void ApplyHeader()
        {
            if (_headerText == null)
            {
                Debug.LogError($"[{nameof(LevelEndFailPopupView)}] {nameof(_headerText)} is not assigned.");
                return;
            }

            _headerText.text = _isTimedLevel ? NoTimeHeader : NoMovesHeader;
        }

        // A retry replays the level that was lost, so progress is left where it is.
        private void OnRetryClicked() => _loader.LoadGame(_levels.DifficultyOf(_gameData.CurrentLevel));

        private void OnBackToMainMenuClicked() => _loader.LoadMainMenu();
    }
}
