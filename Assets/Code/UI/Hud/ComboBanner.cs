using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Code.UI
{
    // The verdict on a whole cascade: one line across the middle of the screen once the board is
    // quiet again, reading "Amazing x4". The floating "+N x4" labels report each tier as it pops;
    // this reports what the chain came to, which is the part the player wants told back to them.
    //
    // It flies in from the right, snaps to the middle, holds long enough to be read and leaves the
    // same way. A single label, not a pool: only one chain can settle at a time, and a second
    // verdict arriving mid-banner replaces the first rather than stacking with it.
    public sealed class ComboBanner : MonoBehaviour
    {
        [Tooltip("The rect that travels. Its authored position is the middle it snaps to.")]
        [SerializeField] private RectTransform _root;

        [SerializeField] private TMP_Text _label;

        [Tooltip("Indexed from the smallest multiplier that gets a banner. The last word covers everything deeper.")]
        [SerializeField] private string[] _praise = { "Nice", "Great", "Amazing", "Incredible", "Unstoppable" };

        [Tooltip("Below this a chain is just a match, and a banner for it would be noise.")]
        [SerializeField] private int _minMultiplier = 2;

        [Tooltip("How far off-centre the banner starts and ends, in canvas units. Must clear the screen edge.")]
        [SerializeField] private float _travelDistance = 1200f;

        [SerializeField] private float _enterSeconds = 0.26f;

        [Tooltip("Time held in the middle. This is the whole point of the banner, so it is the longest leg.")]
        [SerializeField] private float _holdSeconds = 0.6f;

        [SerializeField] private float _exitSeconds = 0.22f;

        [Tooltip("On: the banner carries on and leaves to the left. Off: it retreats the way it came.")]
        [SerializeField] private bool _exitLeft = true;

        [Tooltip("Overshoot, so the line snaps into place instead of sliding to a stop.")]
        [SerializeField] private Ease _enterEase = Ease.OutBack;

        [SerializeField] private Ease _exitEase = Ease.InBack;

        [SerializeField] private float _baseFontSize = 96f;

        [Tooltip("Added per multiplier above the smallest, so a deeper chain reads louder.")]
        [SerializeField] private float _fontSizePerMultiplier = 10f;

        [SerializeField] private float _maxFontSize = 150f;

        private readonly StringBuilder _text = new StringBuilder(32);

        private Sequence _sequence;
        private Vector2 _home;

        private void Awake()
        {
            if (_root == null || _label == null)
            {
                Debug.LogError($"[{nameof(ComboBanner)}] Needs a root and a label.");
                enabled = false;
                return;
            }

            _home = _root.anchoredPosition;
            _root.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            _sequence?.Kill();
        }

        public void Show(int multiplier)
        {
            if (!enabled || multiplier < _minMultiplier || _praise.Length == 0)
            {
                return;
            }

            _sequence?.Kill();

            int word = Mathf.Clamp(multiplier - _minMultiplier, 0, _praise.Length - 1);

            _text.Clear().Append(_praise[word]).Append(" x").Append(multiplier);
            _label.SetText(_text);
            _label.fontSize = Mathf.Min(_maxFontSize, _baseFontSize + (multiplier - _minMultiplier) * _fontSizePerMultiplier);
            _label.alpha = 0f;

            _root.anchoredPosition = new Vector2(_home.x + _travelDistance, _home.y);
            _root.gameObject.SetActive(true);

            float exitX = _exitLeft ? _home.x - _travelDistance : _home.x + _travelDistance;

            // Fading in over half the entrance keeps the line legible before it lands, without
            // showing it crawling in from the edge.
            _sequence = DOTween.Sequence()
                .Append(_root.DOAnchorPosX(_home.x, _enterSeconds).SetEase(_enterEase))
                .Join(_label.DOFade(1f, _enterSeconds * 0.5f))
                .AppendInterval(_holdSeconds)
                .Append(_root.DOAnchorPosX(exitX, _exitSeconds).SetEase(_exitEase))
                .Join(_label.DOFade(0f, _exitSeconds))
                .OnComplete(Hide);
        }

        // Only ever reached from the sequence completing: Kill does not run callbacks, so a banner
        // replaced mid-flight is hidden by the Show that replaced it rather than by this.
        private void Hide()
        {
            _sequence = null;
            _root.anchoredPosition = _home;
            _root.gameObject.SetActive(false);
        }
    }
}
