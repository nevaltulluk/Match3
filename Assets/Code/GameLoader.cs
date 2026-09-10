using Code.Containers;
using Code.ServiceLocator;
using UnityEngine.SceneManagement;

namespace Code
{
    public class GameLoader : IService
    {
        public bool IsReady { get; set; } = true;

        private GameState _gameState = GameState.Init;

        public GameState GetGameState() => _gameState;

        public void LoadMainMenu()
        {
            _gameState = GameState.MainMenu;
            LoadScene(Constants.MainScene);
        }

        public void LoadGame()
        {
            _gameState = GameState.Game;
            LoadScene(Constants.GameScene);
        }

        // Subscribers are scene scoped but the bus lives on the persistent container,
        // so it is cleared here to keep handlers on destroyed objects from piling up.
        private static void LoadScene(string sceneName)
        {
            MainContainer.Instance.Resolve<EventBus>().Clear();
            SceneManager.LoadScene(sceneName);
        }
    }

    public enum GameState
    {
        Init,
        MainMenu,
        Game
    }
}
