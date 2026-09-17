using System.Collections;
using System.Threading.Tasks;
using Code.Configuration;
using Code.Containers;
using Code.RemoteConfig;
using Code.ServiceLocator;
using Code.UI;
using UnityEngine;

namespace Code
{
    public class AppBootstrap : MonoBehaviour
    {
        [SerializeField] private LoadingBarView _loadingBar;

        [Tooltip("Floor on how long the bar is shown, so fast boots do not flash it. Real work is " +
                 "waited on regardless of this.")]
        [SerializeField] private float _barDuration = 1f;

        private void Start()
        {
            // The variant is not read until the game end popup, so the fetch runs in the
            // background rather than holding the menu behind its timeout. The service is
            // owned by the persistent container, so it outlives this scene.
            RemoteConfigService remoteConfig = MainContainer.Instance.Resolve<RemoteConfigService>();
            _ = remoteConfig.InitializeAndFetchAsync();

            ConfigurationLoader configuration = MainContainer.Instance.Resolve<ConfigurationLoader>();
            Task initialization = configuration.InitializeAsync();

            StartCoroutine(FillBarThenLoadMenu(configuration, initialization));
        }

        // How far the bar is allowed to get while work is still outstanding. It keeps moving on the
        // clock so the screen never looks frozen, but the last sliver belongs to the work itself.
        private const float HeldShortOfFull = 0.9f;

        // The bar fills on the clock and is capped by how much of the work has actually finished, so
        // a slow load is shown honestly and a fast one does not flash past. The handoff to the menu
        // lives here so the menu cannot replace a half-drawn bar.
        private IEnumerator FillBarThenLoadMenu(ConfigurationLoader configuration, Task initialization)
        {
            IService[] awaited = { configuration };

            float elapsed = 0f;
            float progress = 0f;

            while (progress < 1f)
            {
                // Unscaled, so a time scale left low for debugging does not stretch the boot.
                elapsed += Time.unscaledDeltaTime;

                float onTheClock = _barDuration > 0f ? Mathf.Clamp01(elapsed / _barDuration) : 1f;
                float ceiling = Mathf.Lerp(HeldShortOfFull, 1f, ReadinessOf(awaited, initialization));
                progress = Mathf.Min(onTheClock, ceiling);

                if (_loadingBar != null)
                {
                    _loadingBar.SetProgress(progress);
                }

                yield return null;
            }

            // A faulted Task swallows its exception unless something looks at it, and a boot that
            // failed to read config is worth a line in the log even though the fallbacks cover it.
            if (initialization.IsFaulted)
            {
                Debug.LogError($"[{nameof(AppBootstrap)}] Initialization failed.\n{initialization.Exception}");
            }

            // A frame at full, otherwise the last bar the player sees is short of its end.
            yield return null;

            MainContainer.Instance.Resolve<GameLoader>().LoadMainMenu();
        }

        // IsReady is the signal, but a task that threw before it could set the flag would hold the
        // bar forever, so a finished task counts as done either way.
        private static float ReadinessOf(IService[] services, Task initialization)
        {
            if (initialization.IsCompleted)
            {
                return 1f;
            }

            int ready = 0;

            for (int i = 0; i < services.Length; i++)
            {
                if (services[i].IsReady)
                {
                    ready++;
                }
            }

            return (float)ready / services.Length;
        }
    }
}
