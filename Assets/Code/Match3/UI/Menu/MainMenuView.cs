using Code.Containers;
using Code.Data;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // The menu has exactly one action for now: play the level the game data reports. The levels array
    // beside it draws itself from the same two assets and is not selectable yet - when it is, the
    // level it reports replaces the current level below.
    public sealed class MainMenuView : MonoBehaviour
    {
        [SerializeField] private GameData _gameData;
        [SerializeField] private LevelList _levels;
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

        private void OnPlayClicked() => _loader.LoadGame(_levels.DifficultyOf(_gameData.CurrentLevel));
    }
}
