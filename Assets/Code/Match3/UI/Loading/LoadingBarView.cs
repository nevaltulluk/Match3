using UnityEngine;

namespace Code.UI
{
    // The boot screen's bar. Both the track and the fill are 9-sliced sprites, so progress is the
    // fill's width rather than an Image fill amount: a filled Image cuts the sprite at a flat edge
    // and would leave the rounded cap sitting at the end of the bar. Widening it instead keeps both
    // caps drawn and stretches only the middle slice.
    public sealed class LoadingBarView : MonoBehaviour
    {
        [SerializeField] private RectTransform _fill;

        private RectTransform _track;

        private void Awake()
        {
            _track = (RectTransform)transform;
            SetProgress(0f);
        }

        // The fill is anchored to the track's left edge with a matching pivot, so only its width
        // moves. The track width is read per call rather than cached because the canvas scaler
        // settles it on the first layout pass, after this component wakes.
        public void SetProgress(float normalized)
        {
            if (_fill == null)
            {
                return;
            }

            float width = _track.rect.width * Mathf.Clamp01(normalized);
            _fill.sizeDelta = new Vector2(width, _fill.sizeDelta.y);
        }
    }
}
