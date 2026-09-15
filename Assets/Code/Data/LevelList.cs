using System;
using UnityEngine;

namespace Code.Data
{
    // What the menu needs to know about a level: which prefab draws it. Round length and scoring stay
    // in GameConfig.json, which is remote-updatable; this is authored art data.
    [Serializable]
    public struct LevelDefinition
    {
        [Tooltip("Drawn with the hard level prefab.")]
        public bool IsHard;
    }

    // The level list. Numbers are 1-based and index the array, so the asset is just the levels in
    // order.
    [CreateAssetMenu(menuName = "Match3/Level List", fileName = "LevelList")]
    public sealed class LevelList : ScriptableObject
    {
        // Mock data, so a freshly created asset is already usable. It only seeds a new asset - once
        // saved, the values in the asset win.
        [SerializeField] private LevelDefinition[] _levels = Mock();

        public int Count => _levels?.Length ?? 0;

        // Numbers past the end wrap rather than clamp, so the four slots the menu shows always have
        // an entry and the number the player reads keeps counting up.
        public LevelDefinition Get(int number)
        {
            if (_levels == null || _levels.Length == 0)
            {
                Debug.LogError($"[{nameof(LevelList)}] {name} has no levels.");
                return default;
            }

            return _levels[(Mathf.Max(1, number) - 1) % _levels.Length];
        }

        public bool IsHard(int number) => Get(number).IsHard;

        // Which LevelConfig section of GameConfig.json the round runs on. Hard levels take Hard;
        // everything else takes Easy, the only section tuned today.
        public Difficulty DifficultyOf(int number) => Get(number).IsHard ? Difficulty.Hard : Difficulty.Easy;

        private static LevelDefinition[] Mock()
        {
            LevelDefinition[] levels = new LevelDefinition[10];
            levels[4].IsHard = true;
            levels[9].IsHard = true;
            return levels;
        }
    }
}
