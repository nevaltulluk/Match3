using Code.Containers;
using Code.Data;
using Code.FileServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Code.UI
{
    // Dresses the play button for the level it will start: green for a normal level, red for a hard
    // one. MainMenuView owns the click; this owns the look.
    public sealed class PlayButtonView : MonoBehaviour
    {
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

        private UserDataLoader _userData;
        private LevelList _levels;

        // Covers both ways the button comes back into view: a freshly loaded menu scene after a
        // round, and a menu that hides and shows its screens instead of reloading them.
        private void OnEnable() => Refresh();

        public void Refresh()
        {
            if (!TryResolve())
            {
                return;
            }

            Apply(_levels.IsHard(_userData.CurrentLevel));
        }

        private bool TryResolve()
        {
            if (_userData != null && _levels != null)
            {
                return true;
            }

            // MainContainer comes from InitScene on DontDestroyOnLoad, so entering play on MainScene
            // directly leaves nothing to resolve.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(PlayButtonView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return false;
            }

            _userData = MainContainer.Instance.Resolve<UserDataLoader>();
            _levels = MainContainer.Instance.ResolveAsset<LevelList>();
            return true;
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
