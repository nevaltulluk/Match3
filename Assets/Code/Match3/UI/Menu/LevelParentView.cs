using Code.Containers;
using Code.Data;
using Code.FileServices;
using UnityEngine;

namespace Code.UI
{
    // The four level slots on the menu, in the order they are assigned: the current level and the
    // three after it. Where a slot sits and how big it is stays authored in the prefab; this decides
    // only which prefab lands in it and what number it shows.
    public sealed class LevelParentView : MonoBehaviour
    {
        [Tooltip("Bottom to top: current level, +1, +2, +3.")]
        [SerializeField] private RectTransform[] _slots = new RectTransform[4];

        [SerializeField] private LevelView _levelPrefab;
        [SerializeField] private LevelView _hardLevelPrefab;

        private UserDataLoader _userData;
        private LevelList _levels;
        private LevelView[] _spawned;
        private bool[] _spawnedHard;

        private void Start()
        {
            // MainContainer comes from InitScene on DontDestroyOnLoad, so entering play on MainScene
            // directly leaves nothing to resolve.
            if (MainContainer.Instance == null)
            {
                Debug.LogError($"[{nameof(LevelParentView)}] No {nameof(MainContainer)}. Enter play from InitScene.");
                return;
            }

            if (_levelPrefab == null || _hardLevelPrefab == null)
            {
                Debug.LogError($"[{nameof(LevelParentView)}] Both level prefabs must be assigned.");
                return;
            }

            _userData = MainContainer.Instance.Resolve<UserDataLoader>();
            _levels = MainContainer.Instance.ResolveAsset<LevelList>();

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

            int currentLevel = _userData.CurrentLevel;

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
                _spawned[i].SetTimed(_levels.IsTimed(number));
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
