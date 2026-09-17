using System.Threading.Tasks;
using Code.AssetLoading;
using Code.Files;
using Code.ServiceLocator;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.Configuration
{
    public class ConfigurationLoader : IService
    {
        // The Addressables key the config JSON is published under.
        private const string ConfigAddress = "GameConfig";

        private readonly AddressableAssetLoader _addressables;

        public ConfigurationLoader(AddressableAssetLoader addressables)
        {
            _addressables = addressables;

            // Defaults are in place from construction, so a caller that somehow reads config before
            // InitializeAsync finishes gets a playable game rather than a null reference. IsReady is
            // what distinguishes the two, and GameContainer says so if it ever sees the difference.
            ApplyFallbacks(quietly: true);
        }

        public bool IsReady { get; set; }

        public GameConfiguration GameConfiguration { get; private set; }

        // Deliberately not done in the constructor. This runs during MainContainer.Awake, and the
        // load behind it is an Addressables fetch - local today, remote the moment the catalog
        // moves - so blocking on it would stall the first frame of the app for however long the
        // network takes. AppBootstrap awaits this instead.
        public async Task InitializeAsync()
        {
            TextAsset textAsset = await _addressables.LoadAssetAsync<TextAsset>(ConfigAddress);

            if (textAsset != null)
            {
                GameConfiguration = JsonUtility.FromJson<GameConfiguration>(textAsset.text);
            }
            else
            {
                GameConfiguration = null;
            }

            ApplyFallbacks(quietly: false);

            IsReady = true;
        }

        public Match3Rules CreateRules() => GameConfiguration.Match3.ToRules();

        public SimTimings CreateTimings() => GameConfiguration.Match3.ToTimings();

        private void ApplyFallbacks(bool quietly)
        {
            if (GameConfiguration == null)
            {
                if (!quietly)
                {
                    Debug.LogWarning($"[{nameof(ConfigurationLoader)}] Config missing, using built-in defaults.");
                }

                GameConfiguration = new GameConfiguration();
            }

            if (GameConfiguration.Match3 == null || !GameConfiguration.Match3.IsValid())
            {
                if (!quietly)
                {
                    Debug.LogWarning($"[{nameof(ConfigurationLoader)}] Match3 config invalid, using built-in defaults.");
                }

                GameConfiguration.Match3 = Match3Config.Default();
            }
        }
    }
}
