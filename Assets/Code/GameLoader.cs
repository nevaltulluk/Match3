using Code.Containers;
using Code.Data;
using Code.Events;
using Code.Files;
using Code.ServiceLocator;
using UnityEngine.SceneManagement;

namespace Code
{
    public class GameLoader : IService
    {
        public bool IsReady { get; set; } = true;

        private GameState _gameState = GameState.Init;

        public GameLoader()
        {
            // Static handler and an unsubscribe first, so entering play mode with domain reload
            // turned off re-registers rather than stacking a second copy.
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        public GameState GetGameState() => _gameState;

        public void LoadMainMenu()
        {
            _gameState = GameState.MainMenu;
            LoadScene(Constants.MainScene);
        }

        // Which level config the next round runs on. It follows from the level being played, so the
        // two calls below derive it; LoadGame stays public for a caller that picks one directly, which
        // is what the levels array will do once it is selectable.
        public Difficulty SelectedDifficulty { get; private set; } = Difficulty.Easy;

        // Where "play this level" lives, so a button only has to say which one it means. The level and
        // its difficulty are two lookups away from each other, and a caller that knew about both would
        // be free to get the pairing wrong.
        // Progress is committed by LevelEndController the moment a level is cleared, so there is no
        // "load the next one" here: the level the player is on is already the next one.
        public void LoadCurrentLevel()
        {
            LoadGame(Levels.DifficultyOf(Progress.CurrentLevel));
        }

        public void LoadGame(Difficulty difficulty)
        {
            SelectedDifficulty = difficulty;
            _gameState = GameState.Game;
            LoadScene(Constants.GameScene);
        }

        private static UserDataLoader Progress => MainContainer.Instance.Resolve<UserDataLoader>();

        private static LevelList Levels => MainContainer.Instance.ResolveAsset<LevelList>();

        private static void LoadScene(string sceneName)
        {
            SceneManager.LoadScene(sceneName);
        }

        // Subscribers are scene scoped but the bus lives on the persistent container, so a handler
        // left behind by the outgoing scene would keep firing into a destroyed object. A single
        // load has already torn that scene down by the time this runs, which makes it the one
        // moment the leaked handlers are both dead and still present - so they are named and
        // dropped here, and anything genuinely persistent is left alone.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (MainContainer.Instance == null)
            {
                return;
            }

            MainContainer.Instance.Resolve<EventBus>().PruneDeadSubscribers();
        }
    }

    public enum GameState
    {
        Init,
        MainMenu,
        Game
    }

    // Names the LevelConfig sections in GameConfig.json.
    public enum Difficulty
    {
        Easy,
        Medium,
        Hard
    }
}
