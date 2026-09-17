using TMPro;
using UnityEngine;

namespace Code.UI
{
    // The move budget on a move-limited level. Same shape as TimerView so GameHud can treat the two
    // widgets identically.
    public sealed class MovesView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _movesText;

        [Tooltip("Moves left at which the counter turns urgent.")]
        [SerializeField] private int _lowMoves = 5;

        [SerializeField] private Color _normalColor = Color.white;

        [SerializeField] private Color _lowColor = new Color(0.94f, 0.28f, 0.24f, 1f);

        private int _shownMoves = -1;

        public void SetMoves(int remaining, int total)
        {
            if (remaining == _shownMoves)
            {
                return;
            }

            _shownMoves = remaining;

            if (_movesText == null)
            {
                return;
            }

            _movesText.SetText("{0}", remaining);
            _movesText.color = remaining <= _lowMoves ? _lowColor : _normalColor;
        }
    }
}
