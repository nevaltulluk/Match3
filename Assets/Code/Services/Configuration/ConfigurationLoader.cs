using Code.AssetLoading;
using Code.Containers;
using Code.Files;
using Code.ServiceLocator;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.Configuration
{
    public class ConfigurationLoader : IService
    {
        public bool IsReady { get; set; }
        public GameConfiguration GameConfiguration { get; private set; }

        public ConfigurationLoader()
        {
            AddressableAssetLoader addressables = MainContainer.Instance.Resolve<AddressableAssetLoader>();
            if (addressables.TryLoad(Constants.ConfigAddress, out TextAsset textAsset))
            {
                GameConfiguration = JsonUtility.FromJson<GameConfiguration>(textAsset.text);
            }

            ApplyFallbacks();

            IsReady = true;
        }

        public Match3Rules CreateRules() => GameConfiguration.Match3.ToRules();

        public SimTimings CreateTimings() => GameConfiguration.Match3.ToTimings();

        private void ApplyFallbacks()
        {
            if (GameConfiguration == null)
            {
                Debug.LogWarning($"[{nameof(ConfigurationLoader)}] Config missing, using built-in defaults.");
                GameConfiguration = new GameConfiguration();
            }

            if (GameConfiguration.Match3 == null || !GameConfiguration.Match3.IsValid())
            {
                Debug.LogWarning($"[{nameof(ConfigurationLoader)}] Match3 config invalid, using built-in defaults.");
                GameConfiguration.Match3 = Match3Config.Default();
            }
        }
    }
}
