using Code.Containers;
using Code.Lives;
using TMPro;
using UnityEngine;

namespace Code.UI
{
    // The menu lives chip: count on the heart, "Full" or a m:ss countdown beside it. It only
    // reads LivesService, so play, fail, and the rest of the HUD stay unaware of lives.
    public sealed class LifeHudView : MonoBehaviour
    {
        private const string FullLabel = "Full";

        [SerializeField] private TMP_Text _livesText;
        [SerializeField] private TMP_Text _timerText;

        private LivesService _lives;
        private bool _unavailable;
        private int _shownLives = int.MinValue;
        private int _shownTimerSeconds = int.MinValue;
        private bool _shownFull;

        private void OnEnable() => Refresh();

        private void Update() => Refresh();

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                Refresh();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            if (!TryResolve())
            {
                return;
            }

            _lives.Refresh();
            Apply();
        }

        private bool TryResolve()
        {
            if (_lives != null)
            {
                return true;
            }

            if (_unavailable)
            {
                return false;
            }

            if (MainContainer.Instance == null)
            {
                _unavailable = true;
                Debug.LogError($"[{nameof(LifeHudView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return false;
            }

            _lives = MainContainer.Instance.Resolve<LivesService>();
            return true;
        }

        private void Apply()
        {
            int lives = _lives.Lives;
            bool isFull = _lives.IsFull;
            int timerSeconds = isFull
                ? 0
                : Mathf.Max(0, Mathf.CeilToInt((float)_lives.TimeUntilNextLife.TotalSeconds));

            if (_livesText != null && lives != _shownLives)
            {
                _shownLives = lives;
                _livesText.text = lives.ToString();
            }

            if (_timerText == null || (isFull == _shownFull && timerSeconds == _shownTimerSeconds))
            {
                return;
            }

            _shownFull = isFull;
            _shownTimerSeconds = timerSeconds;
            _timerText.text = isFull ? FullLabel : FormatTimer(timerSeconds);
        }

        private static string FormatTimer(int totalSeconds)
        {
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes}:{seconds:D2}";
        }
    }
}
