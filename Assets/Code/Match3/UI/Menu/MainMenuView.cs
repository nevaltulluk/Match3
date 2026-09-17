using Code.Containers;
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
            _playButton.onClick.AddListener(OnPlayClicked);
        }

        private void OnDestroy()
        {
            if (_playButton != null)
            {
                _playButton.onClick.RemoveListener(OnPlayClicked);
            }
        }

        private void OnPlayClicked() => _loader.LoadCurrentLevel();
    }
}
