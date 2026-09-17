using Code.Addressables;
using Code.Audio;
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
            Register(new LivesService());
            Register(new ConfigurationLoader());
            Register(new RemoteConfigService());
            Register(new GameLoader());

            // A component rather than a plain service, because it needs AudioSources and a
            // destruction hook, and added here rather than authored in the scene because there is
            // nothing on it for an author to set. Last, so the bus it listens to already exists.
            AudioManager audio = gameObject.AddComponent<AudioManager>();
            audio.Initialize(Resolve<EventBus>(), ResolveAsset<SoundBank>());
            Register(audio);
        }
    }
}
