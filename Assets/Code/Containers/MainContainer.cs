using Code.AssetLoading;
using Code.Audio;
using Code.Configuration;
using Code.Events;
using Code.Files;
using Code.Lives;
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

            // Dependencies are handed over rather than fetched back out of this container, so each
            // service names what it needs and the construction order below is the only place that
            // has to be right. Nothing here does I/O; AppBootstrap drives that.
            FileManager files = new FileManager();
            AddressableAssetLoader addressables = new AddressableAssetLoader();
            UserDataLoader userData = new UserDataLoader(files);

            Register(new EventBus());
            Register(files);
            Register(addressables);
            Register(userData);
            Register(new LivesService(userData));
            Register(new ConfigurationLoader(addressables));
            Register(new RemoteConfigService());
            Register(new GameLoader());

            // A component rather than a plain service, because it needs AudioSources and a
            // destruction hook, and added here rather than authored in the scene because there is
            // nothing on it for an author to set. Last, so the bus it listens to already exists.
            AudioManager audio = gameObject.AddComponent<AudioManager>();
            audio.Initialize(Resolve<EventBus>(), ResolveAsset<SoundBank>());
            Register(audio);
        }

        // Cleared the same way the scene-scoped containers clear theirs. The Instance == this guard
        // is what makes this safe for the duplicate above, which is destroyed before it ever claims
        // the field - and with domain reload off, a static left pointing at a destroyed container is
        // exactly the stale reference every Resolve would then fail on.
        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}
