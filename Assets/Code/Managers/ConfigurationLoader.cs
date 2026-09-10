using Code.Addressables;
using Code.Containers;
using Code.FileServices;
using Code.ServiceLocator;
using UnityEngine;

namespace Code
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

            IsReady = true;
        }
    }
}
