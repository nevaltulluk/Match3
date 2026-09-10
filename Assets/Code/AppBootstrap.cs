using Code.Containers;
using Code.RemoteConfig;
using UnityEngine;

namespace Code
{
    public class AppBootstrap : MonoBehaviour
    {
        private void Start()
        {
            // The variant is not read until the game end popup, so the fetch runs in the
            // background rather than holding the menu behind its timeout. The service is
            // owned by the persistent container, so it outlives this scene.
            RemoteConfigService remoteConfig = MainContainer.Instance.Resolve<RemoteConfigService>();
            _ = remoteConfig.InitializeAndFetchAsync();

            MainContainer.Instance.Resolve<GameLoader>().LoadMainMenu();
        }
    }
}
