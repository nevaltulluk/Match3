using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using IService = Code.ServiceLocator.IService;
using RuntimeConfig = Unity.Services.RemoteConfig.RuntimeConfig;
using UgsRemoteConfig = Unity.Services.RemoteConfig.RemoteConfigService;

namespace Code.RemoteConfig
{
    public class RemoteConfigService : IService
    {
        private const float FetchTimeoutSeconds = 3f;

        public bool IsReady { get; set; }

        private GameEndPopupVariant _gameEndPopupVariant = GameEndPopupVariant.A;
        private bool _fetched;

        public GameEndPopupVariant GetGameEndPopupVariant() => _gameEndPopupVariant;

        public async Task InitializeAndFetchAsync()
        {
            if (_fetched)
            {
                IsReady = true;
                return;
            }

            try
            {
                Task<GameEndPopupVariant> fetchTask = FetchVariantAsync();
                Task completed = await Task.WhenAny(fetchTask, Task.Delay(TimeSpan.FromSeconds(FetchTimeoutSeconds)));
                if (completed == fetchTask)
                {
                    _gameEndPopupVariant = await fetchTask;
                    Debug.Log($"[RemoteConfig] {RemoteConfigKeys.GameEndPopupVariant}={_gameEndPopupVariant}");
                }
                else
                {
                    // The variant must stay stable for the whole session, so a late
                    // response is dropped rather than applied on top of the default.
                    ObserveAbandonedFetch(fetchTask);
                    Debug.LogWarning("[RemoteConfig] Fetch timed out; using defaults.");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[RemoteConfig] Fetch failed; using defaults. {e.Message}");
            }
            finally
            {
                _fetched = true;
                IsReady = true;
            }
        }

        private static void ObserveAbandonedFetch(Task task)
        {
            task.ContinueWith(
                t => Debug.LogWarning($"[RemoteConfig] Late fetch failed. {t.Exception?.GetBaseException().Message}"),
                TaskContinuationOptions.OnlyOnFaulted);
        }

        private static async Task<GameEndPopupVariant> FetchVariantAsync()
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync();
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            await UgsRemoteConfig.Instance.FetchConfigsAsync(new UserAttributes(), new AppAttributes());

            RuntimeConfig config = UgsRemoteConfig.Instance.appConfig;

            // origin distinguishes a real server response from the local fallback,
            // which GetString alone cannot do since it returns "A" for a missing key.
            Debug.Log($"[RemoteConfig] origin={config.origin}, " +
                      $"keyPresent={config.HasKey(RemoteConfigKeys.GameEndPopupVariant)}");

            string raw = config.GetString(RemoteConfigKeys.GameEndPopupVariant, "A");

            return ParseVariant(raw);
        }

        private static GameEndPopupVariant ParseVariant(string raw)
        {
            if (string.Equals(raw, "B", StringComparison.OrdinalIgnoreCase))
            {
                return GameEndPopupVariant.B;
            }

            return GameEndPopupVariant.A;
        }

        private struct UserAttributes
        {
        }

        private struct AppAttributes
        {
        }
    }
}
