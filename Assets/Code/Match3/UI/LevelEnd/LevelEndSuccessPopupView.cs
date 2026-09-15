using Code.Containers;
using Code.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Shown over the finished board when the level is won. The score is handed in rather than read
    // from GameSession, so whoever ends the round decides which total the player sees - the count-up
    // in Plan 3 drives the same setter.
    public sealed class LevelEndSuccessPopupView : MonoBehaviour
    {
        [SerializeField] private GameData _gameData;
        [SerializeField] private LevelList _levels;

        [SerializeField] private TMP_Text _scoreText;
        [SerializeField] private Button _nextLevelButton;
        [SerializeField] private Button _backToMainMenuButton;

        private GameLoader _loader;

        private void Start()
        {
            // MainContainer comes from InitScene on DontDestroyOnLoad, so entering play on GameScene
            // directly leaves nothing to resolve.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(LevelEndSuccessPopupView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            _loader = MainContainer.Instance.Resolve<GameLoader>();

            _nextLevelButton.onClick.AddListener(OnNextLevelClicked);
            _backToMainMenuButton.onClick.AddListener(OnBackToMainMenuClicked);
        }

        private void OnDestroy()
        {
            if (_nextLevelButton != null)
            {
                _nextLevelButton.onClick.RemoveListener(OnNextLevelClicked);
            }

            if (_backToMainMenuButton != null)
            {
                _backToMainMenuButton.onClick.RemoveListener(OnBackToMainMenuClicked);
            }
        }

        public void SetScore(int score)
        {
            if (_scoreText == null)
            {
                Debug.LogError($"[{nameof(LevelEndSuccessPopupView)}] {nameof(_scoreText)} is not assigned.");
                return;
            }

            _scoreText.text = score.ToString();
        }

        public void Show(int score)
        {
            SetScore(score);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        // The round that just ended was the current level, so progress moves on before the next one
        // loads. That is also the level the menu shows if the player comes back later instead.
        private void OnNextLevelClicked()
        {
            _gameData.Advance();
            _loader.LoadGame(_levels.DifficultyOf(_gameData.CurrentLevel));
        }

        private void OnBackToMainMenuClicked() => _loader.LoadMainMenu();
    }
}
