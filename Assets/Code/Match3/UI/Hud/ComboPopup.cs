using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace Code.UI
{
    // The "+N" that floats off a cleared match, carrying "x2", "x3", "x4" as the chain deepens. It is
    // the only place the score is tied to the thing that earned it, which is what makes a cascade read
    // as a cascade rather than as a number that jumps on its own.
    //
    // Pooled, because a long cascade fires one of these per tier and nothing should Instantiate during
    // play. Labels live on the HUD canvas and are positioned from the board's world space, so they
    // scale with the UI rather than with the camera.
    public sealed class ComboPopup : MonoBehaviour
    {
        [Tooltip("Parent for the pooled labels. A child of the HUD canvas, not of the board.")]
        [SerializeField] private RectTransform _root;

        [SerializeField] private TMP_Text _labelPrefab;

        [Tooltip("The camera the board is drawn with. Falls back to Camera.main.")]
        [SerializeField] private Camera _worldCamera;

        [SerializeField] private int _prewarm = 8;

        [Tooltip("How far the label travels, in canvas units.")]
        [SerializeField] private float _riseDistance = 70f;

        [SerializeField] private float _riseSeconds = 0.55f;

        [SerializeField] private float _baseFontSize = 44f;

        [Tooltip("Added per cascade tier, so a deep chain shouts louder than its first match.")]
        [SerializeField] private float _fontSizePerCascade = 7f;

        [SerializeField] private float _maxFontSize = 86f;

        private readonly Stack<TMP_Text> _idle = new Stack<TMP_Text>();
        private readonly List<TMP_Text> _all = new List<TMP_Text>();

        private Canvas _canvas;

        private void Awake()
        {
            if (_root == null || _labelPrefab == null)
            {
                Debug.LogError($"[{nameof(ComboPopup)}] Needs a root and a label prefab.");
                enabled = false;
                return;
            }

            _canvas = _root.GetComponentInParent<Canvas>();

            for (int i = 0; i < _prewarm; i++)
            {
                Recycle(Create());
            }
        }

        private void OnDestroy()
        {
            // The labels are pooled, so a tween outliving the scene would be writing into a destroyed
            // RectTransform on the next one.
            for (int i = 0; i < _all.Count; i++)
            {
                DOTween.Kill(_all[i].rectTransform);
                DOTween.Kill(_all[i]);
            }
        }

        public void Show(int points, int cascade, Vector3 world)
        {
            if (!enabled || points <= 0)
            {
                return;
            }

            if (!TryCanvasPoint(world, out Vector2 anchored))
            {
                return;
            }

            TMP_Text label = _idle.Count > 0 ? _idle.Pop() : Create();

            // The multiplier is the tier count, so the first match carries none: an "x1" on every
            // clear would train the player to ignore the one place the escalation is shown.
            if (cascade > 0)
            {
                label.SetText("+{0} <size=70%>x{1}</size>", points, cascade + 1);
            }
            else
            {
                label.SetText("+{0}", points);
            }

            label.fontSize = Mathf.Min(_maxFontSize, _baseFontSize + cascade * _fontSizePerCascade);
            label.alpha = 1f;

            RectTransform rect = label.rectTransform;
            rect.anchoredPosition = anchored;
            rect.localScale = Vector3.one;
            label.gameObject.SetActive(true);

            DOTween.Kill(rect);
            DOTween.Kill(label);

            rect.DOAnchorPosY(anchored.y + _riseDistance, _riseSeconds).SetEase(Ease.OutCubic);
            label.DOFade(0f, _riseSeconds).SetEase(Ease.InQuad).OnComplete(() => Recycle(label));
        }

        private TMP_Text Create()
        {
            TMP_Text label = Instantiate(_labelPrefab, _root);
            _all.Add(label);
            return label;
        }

        private void Recycle(TMP_Text label)
        {
            label.gameObject.SetActive(false);
            _idle.Push(label);
        }

        // World space to a position inside the canvas. Overlay canvases take a null camera here,
        // which is the one thing this conversion is easy to get wrong.
        private bool TryCanvasPoint(Vector3 world, out Vector2 anchored)
        {
            anchored = default;

            Camera boardCamera = _worldCamera != null ? _worldCamera : Camera.main;

            if (boardCamera == null || _canvas == null)
            {
                return false;
            }

            Vector2 screen = RectTransformUtility.WorldToScreenPoint(boardCamera, world);
            Camera uiCamera = _canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _canvas.worldCamera;

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, uiCamera, out anchored);
        }
    }
}
