using System.Collections;
using Code.Containers;
using Code.Events;
using Code.Files;
using Code.Lives;
using Code.RemoteConfig;
using UnityEngine;

namespace Code.UI
{
    // Turns the end of a round into a screen. It owns the popups as inactive instances in the scene -
    // no instantiation, and every one of them reachable in the editor without entering play - and it
    // is the only class that writes progress.
    //
    // Progress is committed here, at the win, rather than on the Next Level button: a player who
    // clears a level and then quits to the menu has earned it either way.
    public sealed class LevelEndController : MonoBehaviour
    {
        [Tooltip("Dims the board behind whichever screen is up. First child of this object, so it sits under all of them.")]
        [SerializeField] private RectTransform _fade;

        [Tooltip("The win screen, indexed by remote-config variant: slot 0 is A, slot 1 is B.")]
        [SerializeField] private LevelEndSuccessPopupView[] _successVariants;

        [SerializeField] private LevelEndFailPopupView _failPopup;

        [Tooltip("A beat of quiet between the board settling and the screen arriving.")]
        [SerializeField] private float _delaySeconds = 0.5f;

        private EventBus _bus;
        private UserDataLoader _userData;
        private LivesService _lives;
        private GameEndPopupVariant _variant;

        private void Awake()
        {
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(LevelEndController)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            _bus = MainContainer.Instance.Resolve<EventBus>();
            _userData = MainContainer.Instance.Resolve<UserDataLoader>();
            _lives = MainContainer.Instance.Resolve<LivesService>();

            // Fetched once at boot and held stable for the session, so there is no async work here and
            // a failed or slow fetch has already fallen back to A.
            _variant = MainContainer.Instance.Resolve<RemoteConfigService>().GetGameEndPopupVariant();

            HideAll();

            _bus.Subscribe<GameEnded>(OnGameEnded);
        }

        private void OnDestroy()
        {
            _bus?.Unsubscribe<GameEnded>(OnGameEnded);
        }

        private void OnGameEnded(GameEnded ended)
        {
            // Written before the summary is read, so BestScore already includes this round and a new
            // best survives the player quitting from the popup.
            bool isNewBest = _userData.TrySetBestScore(ended.LevelNumber, ended.Score);

            LevelEndSummary summary = new LevelEndSummary(
                ended.LevelNumber,
                ended.Score,
                _userData.BestScoreOf(ended.LevelNumber),
                isNewBest,
                ended.Objective);

            // AdvanceLevel starts the next level's attempts over, so the two branches together keep the
            // count meaning "tries at the level the player is on".
            if (ended.Cleared)
            {
                _userData.AdvanceLevel();
            }
            else
            {
                _userData.RegisterFailedAttempt();

                // Losing costs a life; winning costs nothing. Spent here rather than on entry so a
                // player who quits mid-round is not charged for a level they never finished.
                _lives.TrySpend();
            }

            StartCoroutine(ShowAfterDelay(summary, ended.Cleared));
        }

        private IEnumerator ShowAfterDelay(LevelEndSummary summary, bool cleared)
        {
            yield return new WaitForSeconds(_delaySeconds);

            if (cleared)
            {
                ShowSuccess(summary);
                yield break;
            }

            if (_failPopup == null)
            {
                Debug.LogError($"[{nameof(LevelEndController)}] No fail popup assigned.");
                yield break;
            }

            ShowFade();
            _failPopup.Show(summary);
        }

        // No branch on the variant beyond the lookup: both prefabs carry the same view and the same
        // buttons, so the A/B test is a prefab swap rather than a second code path.
        private void ShowSuccess(LevelEndSummary summary)
        {
            int index = (int)_variant;

            if (_successVariants == null || _successVariants.Length == 0)
            {
                Debug.LogError($"[{nameof(LevelEndController)}] No success popups assigned.");
                return;
            }

            if (index < 0 || index >= _successVariants.Length || _successVariants[index] == null)
            {
                Debug.LogWarning($"[{nameof(LevelEndController)}] No popup for variant {_variant}, falling back to slot 0.");
                index = 0;
            }

            if (_successVariants[index] == null)
            {
                Debug.LogError($"[{nameof(LevelEndController)}] Success popup slot {index} is empty.");
                return;
            }

            ShowFade();
            _successVariants[index].Show(summary);
        }

        // Raised alongside the popup rather than on its own, so a missing screen never leaves the
        // board dimmed and unreachable behind nothing.
        private void ShowFade()
        {
            if (_fade != null)
            {
                _fade.gameObject.SetActive(true);
            }
        }

        private void HideAll()
        {
            if (_fade != null)
            {
                _fade.gameObject.SetActive(false);
            }

            if (_successVariants != null)
            {
                for (int i = 0; i < _successVariants.Length; i++)
                {
                    if (_successVariants[i] != null)
                    {
                        _successVariants[i].Hide();
                    }
                }
            }

            if (_failPopup != null)
            {
                _failPopup.Hide();
            }
        }
    }
}
