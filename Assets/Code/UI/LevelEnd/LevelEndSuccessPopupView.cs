using Code.Containers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Shown over the finished board when the round is won. Both A/B dressings of the win screen carry
    // this same script and differ only in layout, which is what keeps the remote-config test from
    // needing a second class.
    //
    // The summary is handed in rather than read from GameSession, so whoever ends the round decides
    // which total the player sees - and the number climbs into the popup instead of snapping, using
    // the same counter as the HUD.
    public sealed class LevelEndSuccessPopupView : MonoBehaviour
    {
        private const string ClearedHeader = "LEVEL CLEARED!";
        private const string NewBestHeader = "NEW BEST!";
        private const string TimeUpHeader = "TIME UP!";
        private const string BestFormat = "BEST {0:n0}";

        [Tooltip("Optional. Reads the outcome; left unassigned the popup's authored title stands.")]
        [SerializeField] private TMP_Text _headerText;

        [SerializeField] private TMP_Text _scoreText;

        [Tooltip("Optional. The best score on record, including this round.")]
        [SerializeField] private TMP_Text _bestText;

        [SerializeField] private Button _nextLevelButton;
        [SerializeField] private Button _backToMainMenuButton;

        [SerializeField] private float _countUpRate = 7f;

        private GameLoader _loader;
        private ScoreCounter _counter;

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

        public void Show(LevelEndSummary summary)
        {
            // From zero, so the count-up is the reveal rather than a correction.
            _counter.SnapTo(0);
            _counter.SetTarget(summary.Score);
            WriteScore();

            if (_headerText != null)
            {
                _headerText.text = summary.IsNewBest
                    ? NewBestHeader
                    : summary.IsScoreAttack ? TimeUpHeader : ClearedHeader;
            }

            if (_bestText != null)
            {
                _bestText.text = string.Format(BestFormat, summary.BestScore);
            }

            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        private void Update()
        {
            if (_counter.Tick(Time.deltaTime, _countUpRate))
            {
                WriteScore();
            }
        }

        private void WriteScore()
        {
            if (_scoreText == null)
            {
                Debug.LogError($"[{nameof(LevelEndSuccessPopupView)}] {nameof(_scoreText)} is not assigned.");
                enabled = false;
                return;
            }

            _scoreText.SetText("{0}", _counter.Shown);
        }

        // Progress was committed when the level was cleared, so this plays whatever level the player
        // is on now rather than advancing again.
        private void OnNextLevelClicked() => _loader.LoadCurrentLevel();

        private void OnBackToMainMenuClicked() => _loader.LoadMainMenu();
    }
}
