using TMPro;
using UnityEngine;

namespace Code.UI
{
    // Goes on both level prefabs, normal and hard. They differ only in art, so neither knows which
    // one it is - LevelParentView reads that from the level list and spawns the matching prefab.
    public sealed class LevelView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _numberText;

        public int LevelNumber { get; private set; }

        public void SetLevelNumber(int number)
        {
            LevelNumber = number;

            if (_numberText == null)
            {
                Debug.LogError($"[{nameof(LevelView)}] {nameof(_numberText)} is not assigned on {name}.");
                return;
            }

            _numberText.text = number.ToString();
        }
    }
}
