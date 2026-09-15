using Code.Data;
using UnityEngine;

namespace Code.UI
{
    // The four level slots on the menu, in the order they are assigned: the current level and the
    // three after it. Where a slot sits and how big it is stays authored in the prefab; this decides
    // only which prefab lands in it and what number it shows.
    public sealed class LevelParentView : MonoBehaviour
    {
        [SerializeField] private GameData _gameData;
        [SerializeField] private LevelList _levels;

        [Tooltip("Bottom to top: current level, +1, +2, +3.")]
        [SerializeField] private RectTransform[] _slots = new RectTransform[4];

        [SerializeField] private LevelView _levelPrefab;
        [SerializeField] private LevelView _hardLevelPrefab;

        private LevelView[] _spawned;
        private bool[] _spawnedHard;

        private void Start()
        {
            if (_gameData == null || _levels == null || _levelPrefab == null || _hardLevelPrefab == null)
            {
                Debug.LogError($"[{nameof(LevelParentView)}] Game data, level list and both level prefabs must be assigned.");
                return;
            }

            _spawned = new LevelView[_slots.Length];
            _spawnedHard = new bool[_slots.Length];

            Refresh();
        }

        public void Refresh()
        {
            if (_spawned == null)
            {
                return;
            }

            int currentLevel = _gameData.CurrentLevel;

            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i] == null)
                {
                    Debug.LogError($"[{nameof(LevelParentView)}] Slot {i} is not assigned.");
                    continue;
                }

                int number = currentLevel + i;
                bool isHard = _levels.IsHard(number);

                // A slot is only respawned when the kind of level in it changed, so advancing one
                // level costs four text assignments and at most one instantiate.
                if (_spawned[i] == null || _spawnedHard[i] != isHard)
                {
                    Replace(i, isHard);
                }

                _spawned[i].SetLevelNumber(number);
            }
        }

        private void Replace(int index, bool isHard)
        {
            if (_spawned[index] != null)
            {
                Destroy(_spawned[index].gameObject);
            }

            _spawned[index] = Instantiate(isHard ? _hardLevelPrefab : _levelPrefab, _slots[index], false);
            _spawnedHard[index] = isHard;
        }
    }
}
