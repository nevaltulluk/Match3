using Code.Configuration;
using Code.Data;
using Code.Files;
using Code.Gameplay;
using Code.ServiceLocator;
using Match3.Core;
using UnityEngine;

namespace Code.Containers
{
    public class GameContainer : Container
    {
        public static GameContainer Instance;

        // Composition root for the round: the scene wires the controller here, everyone else
        // Resolve<Match3Game>(). The view stays on Match3Game because it is presentation the
        // controller owns, not a manager other systems should look up.
        [SerializeField] private Match3Game _game;

        protected override void Awake()
        {
            base.Awake();
            Instance = this;

            // MainContainer lives in InitScene and survives on DontDestroyOnLoad, so pressing Play
            // on GameScene directly leaves every service unresolvable. Say so plainly instead of
            // letting eight null references race each other.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(GameContainer)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            // GameSession is built here because the objective comes from the level being played and
            // from config, neither of which is scene data. Match3Game resolves it in Start, after
            // every Container.Awake has run.
            ConfigurationLoader configuration = MainContainer.Instance.Resolve<ConfigurationLoader>();

            // GameScene only loads once AppBootstrap has awaited this, so reaching here unready
            // means someone found a route into the round that skipped boot. The fallbacks below
            // still produce a playable level, but on defaults rather than on config.
            if (!configuration.IsReady)
            {
                Debug.LogError(
                    $"[{nameof(GameContainer)}] {nameof(ConfigurationLoader)} is not ready. " +
                    "The round will run on built-in defaults.");
            }

            Match3Config config = configuration.GameConfiguration.Match3;
            UserDataLoader userData = MainContainer.Instance.Resolve<UserDataLoader>();
            LevelList levels = MainContainer.Instance.ResolveAsset<LevelList>();

            int levelNumber = userData.CurrentLevel;
            LevelObjective objective = levels.ObjectiveOf(levelNumber, config.RoundSeconds);

            Register(new GameSession(
                objective,
                levelNumber,
                userData.BestScoreOf(levelNumber),
                levels.SeedOf(levelNumber, userData.AttemptIndex)));

            if (_game == null)
            {
                Debug.LogError($"[{nameof(GameContainer)}] {nameof(Match3Game)} is not assigned.");
                return;
            }

            Register(_game);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
