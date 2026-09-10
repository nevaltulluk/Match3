using Code.Addressables;
using Code.FileServices;
using Code.RemoteConfig;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.Containers
{
    public class MainContainer : Container
    {
        public static MainContainer Instance;

        protected override void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            base.Awake();
            DontDestroyOnLoad(gameObject);
            Instance = this;
            Register(new EventBus());
            Register(new FileManager());
            Register(new AddressableAssetLoader());
            Register(new UserDataLoader());
            Register(new ConfigurationLoader());
            Register(new RemoteConfigService());
            Register(new GameLoader());
        }
    }
}
