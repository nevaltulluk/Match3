using Code.Containers;
using Code.FileServices;
using UnityEngine;

namespace Code.Data
{
    // Runtime game state as one asset, so a view can point at it in the inspector and initialize
    // itself instead of reaching through a container. Progress belongs to the player, so the current
    // level is backed by the saved user data; the serialized number is only what a fresh install (or
    // a play session started outside InitScene) starts from.
    [CreateAssetMenu(menuName = "Match3/Game Data", fileName = "GameData")]
    public sealed class GameData : ScriptableObject
    {
        [Tooltip("Starting level until there is saved progress. Editing this in play mode is temporary.")]
        [SerializeField] private int _currentLevel = 1;

        private bool _loaded;

        public int CurrentLevel
        {
            get
            {
                Load();
                return _currentLevel;
            }
        }

        public void SetCurrentLevel(int number)
        {
            Load();
            _currentLevel = Mathf.Max(1, number);
            Save();
        }

        public void Advance() => SetCurrentLevel(CurrentLevel + 1);

        // Lazy rather than an Initialize the scene has to call: every path into this asset reads
        // through here, so there is no initialization order left to get wrong.
        private void Load()
        {
            if (_loaded)
            {
                return;
            }

            // Set before the early return: with no container there is nothing to load, and retrying
            // on every access would only repeat that.
            _loaded = true;

            UserDataLoader loader = TryGetLoader();
            if (loader?.UserData == null)
            {
                return;
            }

            if (loader.UserData.CurrentLevel > 0)
            {
                _currentLevel = loader.UserData.CurrentLevel;
            }
        }

        private void Save()
        {
            UserDataLoader loader = TryGetLoader();
            if (loader?.UserData == null)
            {
                return;
            }

            // A level ends far less often than a frame, so writing the file on every change costs
            // nothing and removes the question of when progress is flushed.
            loader.UserData.CurrentLevel = _currentLevel;
            loader.Save();
        }

        // MainContainer lives in InitScene on DontDestroyOnLoad. Entering play on MainScene or
        // GameScene directly leaves nothing to resolve, and the serialized level is then the whole
        // truth - that is a convenience, not a failure, so it stays quiet.
        private static UserDataLoader TryGetLoader()
        {
            return MainContainer.Instance == null ? null : MainContainer.Instance.Resolve<UserDataLoader>();
        }
    }
}
