using Code.Containers;
using Code.Lives;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // The menu has exactly one action for now: play the level the player is on. The levels array beside
    // it is not selectable yet - when it is, it passes the picked level to GameLoader instead of the
    // current one, and nothing else here changes.
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private Button _playButton;

        private GameLoader _loader;
        private LivesService _lives;

        private void Start()
        {
            // MainContainer comes from InitScene on DontDestroyOnLoad, so entering play on MainScene
            // directly leaves nothing to resolve.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(MainMenuView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            _loader = MainContainer.Instance.Resolve<GameLoader>();
            _lives = MainContainer.Instance.Resolve<LivesService>();
            _playButton.onClick.AddListener(OnPlayClicked);
        }

        private void OnDestroy()
        {
            if (_playButton != null)
            {
                _playButton.onClick.RemoveListener(OnPlayClicked);
            }
        }

        // Polled rather than driven by an event, because the thing that makes Play live again is the
        // wall clock reaching the next life - the same thing LifeHudView beside it is already polling.
        private void Update()
        {
            if (_lives == null || _playButton == null)
            {
                return;
            }

            _lives.Refresh();
            _playButton.interactable = _lives.HasLife;
        }

        private void OnPlayClicked()
        {
            // The button is already dimmed at zero, so this only catches the life running out between
            // the frame that enabled it and the frame the click landed on.
            if (!_lives.HasLife)
            {
                return;
            }

            _loader.LoadCurrentLevel();
        }
    }
}
