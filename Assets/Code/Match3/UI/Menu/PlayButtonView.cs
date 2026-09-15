using Code.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Dresses the play button for the level it will start: green for a normal level, red for a hard
    // one. MainMenuView owns the click; this owns the look.
    public sealed class PlayButtonView : MonoBehaviour
    {
        [SerializeField] private GameData _gameData;
        [SerializeField] private LevelList _levels;

        [Header("Targets")]
        [SerializeField] private TMP_Text _label;
        [SerializeField] private Image _buttonImage;
        [SerializeField] private Image _firstDetailImage;
        [SerializeField] private Image _secondDetailImage;

        [Header("Normal level")]
        [SerializeField] private Material _greenFontMaterial;
        [SerializeField] private Sprite _greenButtonSprite;
        [SerializeField] private Sprite _greenFirstDetailSprite;
        [SerializeField] private Sprite _greenSecondDetailSprite;

        [Header("Hard level")]
        [SerializeField] private Material _redFontMaterial;
        [SerializeField] private Sprite _redButtonSprite;
        [SerializeField] private Sprite _redFirstDetailSprite;
        [SerializeField] private Sprite _redSecondDetailSprite;

        // Covers both ways the button comes back into view: a freshly loaded menu scene after a
        // round, and a menu that hides and shows its screens instead of reloading them.
        private void OnEnable() => Refresh();

        public void Refresh()
        {
            if (_gameData == null || _levels == null)
            {
                Debug.LogError($"[{nameof(PlayButtonView)}] Game data and level list must be assigned.");
                return;
            }

            Apply(_levels.IsHard(_gameData.CurrentLevel));
        }

        private void Apply(bool isHard)
        {
            if (_label != null)
            {
                // fontSharedMaterial, not fontMaterial: the two materials are authored assets to
                // switch between, and fontMaterial would clone one per instance instead.
                _label.fontSharedMaterial = isHard ? _redFontMaterial : _greenFontMaterial;
            }

            if (_buttonImage != null)
            {
                _buttonImage.sprite = isHard ? _redButtonSprite : _greenButtonSprite;
            }

            if (_firstDetailImage != null)
            {
                _firstDetailImage.sprite = isHard ? _redFirstDetailSprite : _greenFirstDetailSprite;
            }

            if (_secondDetailImage != null)
            {
                _secondDetailImage.sprite = isHard ? _redSecondDetailSprite : _greenSecondDetailSprite;
            }
        }
    }
}
