using System.Collections;
using Code.Containers;
using Code.RemoteConfig;
using Code.UI;
using UnityEngine;

namespace Code
{
    public class AppBootstrap : MonoBehaviour
    {
        [SerializeField] private LoadingBarView _loadingBar;
        [SerializeField] private float _barDuration = 1f;

        private void Start()
        {
            // The variant is not read until the game end popup, so the fetch runs in the
            // background rather than holding the menu behind its timeout. The service is
            // owned by the persistent container, so it outlives this scene.
            RemoteConfigService remoteConfig = MainContainer.Instance.Resolve<RemoteConfigService>();
            _ = remoteConfig.InitializeAndFetchAsync();

            StartCoroutine(FillBarThenLoadMenu());
        }

        // Nothing here is genuinely waited on: the container builds its services in Awake and the
        // remote config fetch is meant to outlive this scene. The bar is a fixed-length stand-in
        // for that work, and it owns the handoff so the menu cannot replace a half-drawn bar.
        private IEnumerator FillBarThenLoadMenu()
        {
            if (_loadingBar != null)
            {
                // Unscaled, so a time scale left low for debugging does not stretch the boot.
                for (float elapsed = 0f; elapsed < _barDuration; elapsed += Time.unscaledDeltaTime)
                {
                    _loadingBar.SetProgress(elapsed / _barDuration);
                    yield return null;
                }

                _loadingBar.SetProgress(1f);

                // A frame at full, otherwise the last bar the player sees is short of its end.
                yield return null;
            }

            MainContainer.Instance.Resolve<GameLoader>().LoadMainMenu();
        }
    }
}
