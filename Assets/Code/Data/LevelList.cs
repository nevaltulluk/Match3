using System;
using Match3.Core;
using UnityEngine;

namespace Code.Data
{
    // What the menu needs to know about a level - which prefab draws it - plus the objective the round
    // runs on. Timings and scoring rates stay in GameConfig.json, which is remote-updatable; this is
    // authored level design.
    [Serializable]
    public struct LevelDefinition
    {
        [Tooltip("Drawn with the hard level prefab.")]
        public bool IsHard;

        [Tooltip("Time makes the level score attack; Moves makes it a target to reach.")]
        public LevelLimit Limit;

        [Tooltip("Read when Limit is Time. Zero falls back to Match3.RoundSeconds.")]
        public float Seconds;

        [Tooltip("Read when Limit is Moves.")]
        public int Moves;

        [Tooltip("Points needed to clear. Zero is score attack, which cannot be lost.")]
        public int TargetScore;

        [Tooltip("Boards this level deals, rotating one per attempt. Empty draws a fresh one every time.")]
        public int[] Seeds;
    }

    // The level list. Numbers are 1-based and index the array, so the asset is just the levels in
    // order.
    [CreateAssetMenu(menuName = "Match3/Level List", fileName = "LevelList")]
    public sealed class LevelList : ScriptableObject
    {
        // A move level authored with no budget would fail the instant it started, which reads as a
        // broken game rather than as bad data. Better to play it and say so in the console.
        private const int FallbackMoves = 20;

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

        public bool IsTimed(int number) => Get(number).Limit == LevelLimit.Time;

        // Which LevelConfig section of GameConfig.json the round runs on. Hard levels take Hard;
        // everything else takes Easy, the only section tuned today.
        public Difficulty DifficultyOf(int number) => Get(number).IsHard ? Difficulty.Hard : Difficulty.Easy;

        // The board for an attempt at a level. Authored seeds are a short rotation rather than a single
        // fixed board: a level that dealt one board would hand a player who just failed the same
        // opening back, which reads as the game refusing to move on. Attempts past the end wrap, so
        // three seeds means the fourth try sees the first board again - by design, since every board in
        // the list is one someone chose, and a salted seed would deal an unplayed one instead.
        //
        // Zero is not a usable seed downstream, so an empty list means unauthored and leaves the round
        // to draw its own board. A zero in a slot reads the same way, which is a cheap way to author
        // "this attempt is a fresh board".
        public int SeedOf(int number, int attemptIndex)
        {
            int[] seeds = Get(number).Seeds;

            if (seeds == null || seeds.Length == 0)
            {
                return 0;
            }

            return seeds[Mathf.Max(0, attemptIndex) % seeds.Length];
        }

        // The round's win condition. Seconds come from the level when authored and from config
        // otherwise, which keeps the one remote-tunable round length meaningful.
        public LevelObjective ObjectiveOf(int number, float fallbackSeconds)
        {
            LevelDefinition level = Get(number);

            if (level.Limit == LevelLimit.Time)
            {
                float seconds = level.Seconds > 0f ? level.Seconds : fallbackSeconds;
                return new LevelObjective(LevelLimit.Time, seconds, 0, level.TargetScore);
            }

            int moves = level.Moves;

            if (moves <= 0)
            {
                Debug.LogWarning($"[{nameof(LevelList)}] Level {number} is move-limited with no moves authored, using {FallbackMoves}.");
                moves = FallbackMoves;
            }

            return LevelObjective.TargetInMoves(moves, level.TargetScore);
        }

        // Alternating modes: a timed score-attack level, then a move level with a target to clear.
        private static LevelDefinition[] Mock()
        {
            return new[]
            {
                ScoreAttack(60f, isHard: false),
                Target(25, 1200, isHard: false),
                ScoreAttack(60f, isHard: false),
                Target(22, 1800, isHard: true),
                ScoreAttack(50f, isHard: true),
                Target(20, 2200, isHard: false),
                ScoreAttack(50f, isHard: false),
                Target(18, 2600, isHard: true),
                ScoreAttack(45f, isHard: false),
                Target(16, 3000, isHard: true)
            };
        }

        private static LevelDefinition ScoreAttack(float seconds, bool isHard)
        {
            return new LevelDefinition
            {
                IsHard = isHard,
                Limit = LevelLimit.Time,
                Seconds = seconds
            };
        }

        private static LevelDefinition Target(int moves, int targetScore, bool isHard)
        {
            return new LevelDefinition
            {
                IsHard = isHard,
                Limit = LevelLimit.Moves,
                Moves = moves,
                TargetScore = targetScore
            };
        }
    }
}
