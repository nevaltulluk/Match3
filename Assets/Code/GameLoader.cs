using Code.Containers;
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

        // Which level config the next round runs on. There is one level today, so the menu always
        // asks for Easy; when the levels array becomes selectable it passes the picked one here
        // instead, and nothing else about the flow has to change.
        public Difficulty SelectedDifficulty { get; private set; } = Difficulty.Easy;

        public void LoadGame(Difficulty difficulty)
        {
            SelectedDifficulty = difficulty;
            _gameState = GameState.Game;
            LoadScene(Constants.GameScene);
        }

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
