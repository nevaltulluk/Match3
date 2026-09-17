using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // The clock on a timed level. Written only when the displayed second changes, so a readout that
    // updates twice a minute does not rebuild a text mesh sixty times a second.
    public sealed class TimerView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _timeText;

        [Tooltip("Optional. Drains with the clock.")]
        [SerializeField] private Image _fill;

        [Tooltip("Seconds left at which the clock turns urgent.")]
        [SerializeField] private float _lowSeconds = 10f;

        [SerializeField] private Color _normalColor = Color.white;

        [SerializeField] private Color _lowColor = new Color(0.94f, 0.28f, 0.24f, 1f);

        private int _shownSeconds = -1;
        private bool _isLow;

        public void SetTime(float remaining, float total)
        {
            // Ceiling, not rounding: a clock reading 0 with time still on it is a lie, and the last
            // second should be visible for the whole of it.
            int seconds = Mathf.Max(0, Mathf.CeilToInt(remaining));

            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;

                if (_timeText != null)
                {
                    _timeText.SetText("{0:00}:{1:00}", seconds / 60f, seconds % 60f);
                }

                ApplyUrgency(seconds <= _lowSeconds);
            }

            if (_fill != null)
            {
                _fill.fillAmount = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;
            }
        }

        private void ApplyUrgency(bool isLow)
        {
            if (isLow == _isLow)
            {
                return;
            }

            _isLow = isLow;

            if (_timeText != null)
            {
                _timeText.color = isLow ? _lowColor : _normalColor;
            }
        }
    }
}
