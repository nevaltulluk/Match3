using System.IO;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.Files
{
    public interface IFileLoader
    {
        bool TryLoadFile<T>(string path, out T data);
    }

    public interface IFileWriter
    {
        bool TrySaveFile<T>(string path, T data);
    }

    // The whole of the save file that a gameplay service needs: the data, and a way to flush it.
    // UserDataLoader is the real implementation; naming the seam is what lets rules that happen to
    // live on disk - lives regeneration, most of all - be tested without touching one.
    public interface IUserDataStore
    {
        UserData UserData { get; }

        bool Save();
    }

    [System.Serializable]
    public class GameConfiguration
    {
        public LevelConfig Easy;
        public LevelConfig Medium;
        public LevelConfig Hard;
        public Match3Config Match3;

        public override string ToString()
        {
            return $"Easy: {Easy},\n Medium: {Medium},\n Hard: {Hard},\n Match3: {Match3}";
        }
    }

    [System.Serializable]
    public class Match3Config
    {
        public int GridWidth;
        public int GridHeight;
        public int ColorCount;
        public int MinMatch;
        public float RoundSeconds;
        public int PointsPerPiece;
        public float CascadeBonus;
        public int LongMatchBonus;
        public int HugeMatchBonus;
        public int SpecialMatchLength;
        public float SwapSeconds;
        public float SwapLeadSeconds;
        public float FallSecondsPerCell;
        public float MaxFallSeconds;
        public float ClearToFallSeconds;
        public float ClearStaggerSeconds;
        public float CascadeSeconds;
        public float MaxPlaybackSpeed;

        public static Match3Config Default()
        {
            return new Match3Config
            {
                GridWidth = 8,
                GridHeight = 8,
                ColorCount = 4,
                MinMatch = 3,
                RoundSeconds = 60f,
                PointsPerPiece = 10,
                CascadeBonus = 0.5f,
                LongMatchBonus = 20,
                HugeMatchBonus = 50,
                SpecialMatchLength = 4,
                SwapSeconds = 0.154f,
                SwapLeadSeconds = 0.044f,
                FallSecondsPerCell = 0.143f,
                MaxFallSeconds = 0.33f,
                ClearToFallSeconds = 0.077f,
                ClearStaggerSeconds = 0.009f,
                CascadeSeconds = 0f,
                MaxPlaybackSpeed = 2f
            };
        }

        public bool IsValid()
        {
            return GridWidth > 0
                   && GridHeight > 0
                   && ColorCount > 1
                   && MinMatch > 1
                   && SpecialMatchLength >= MinMatch
                   && RoundSeconds > 0f
                   && PointsPerPiece > 0
                   && CascadeBonus >= 0f
                   && LongMatchBonus >= 0
                   && HugeMatchBonus >= 0
                   && SwapSeconds > 0f
                   && SwapLeadSeconds >= 0f
                   && FallSecondsPerCell > 0f
                   && MaxFallSeconds > 0f
                   && ClearToFallSeconds > 0f
                   && ClearStaggerSeconds >= 0f
                   && CascadeSeconds >= 0f
                   && MaxPlaybackSpeed >= 1f;
        }

        public Match3Rules ToRules()
        {
            return new Match3Rules
            {
                GridWidth = GridWidth,
                GridHeight = GridHeight,
                ColorCount = ColorCount,
                MinMatch = MinMatch,
                SpecialMatchLength = SpecialMatchLength,
                PointsPerPiece = PointsPerPiece,
                CascadeBonus = CascadeBonus,
                LongMatchBonus = LongMatchBonus,
                HugeMatchBonus = HugeMatchBonus
            };
        }

        public SimTimings ToTimings()
        {
            return new SimTimings
            {
                SwapSeconds = SwapSeconds,
                SwapLeadSeconds = SwapLeadSeconds,
                FallSecondsPerCell = FallSecondsPerCell,
                MaxFallSeconds = MaxFallSeconds,
                ClearToFallSeconds = ClearToFallSeconds,
                ClearStaggerSeconds = ClearStaggerSeconds,
                CascadeSeconds = CascadeSeconds,
                MaxPlaybackSpeed = MaxPlaybackSpeed
            };
        }

        public override string ToString()
        {
            return $"Grid: {GridWidth}x{GridHeight}, ColorCount: {ColorCount}, MinMatch: {MinMatch}, " +
                   $"RoundSeconds: {RoundSeconds}, PointsPerPiece: {PointsPerPiece}, CascadeBonus: {CascadeBonus}, " +
                   $"LongMatchBonus: {LongMatchBonus}, HugeMatchBonus: {HugeMatchBonus}, " +
                   $"SpecialMatchLength: {SpecialMatchLength}";
        }
    }

    [System.Serializable]
    public class LevelConfig
    {
        public int GameButtons;
        public int PointsEachStep;
        public float GameTime;
        public bool RepeatMode;
        public float GameSpeed;

        public override string ToString()
        {
            return $"GameButtons: {GameButtons}, PointsEachStep: {PointsEachStep}, GameTime: {GameTime}, RepeatMode: {RepeatMode}, GameSpeed: {GameSpeed}";
        }
    }

    [System.Serializable]
    public class UserData
    {
        public string Name;
        public int CurrentLevel;

        // How many times the current level has been failed, which picks the board it deals next. Only
        // meaningful for the level being played: clearing one resets it, and progression never goes
        // back, so there is nothing to remember per level.
        public int AttemptIndex;

        // Best score per level, indexed by level number minus one. A score-attack level has no target
        // to clear, so this is the number it is played for; a move level shows it beside the target.
        public System.Collections.Generic.List<int> BestScores;

        // LivesInitialized is the migration flag: existing saves predate the lives fields, and
        // JsonUtility would otherwise read Lives as 0. The first load that sees false writes a
        // full tank and never treats a real 0 as "never saved".
        public bool LivesInitialized;
        public int Lives;
        public long NextLifeUtcTicks;

        public override string ToString()
        {
            string bestScores = BestScores != null ? string.Join(", ", BestScores) : "none";
            return $"Name: {Name}, CurrentLevel: {CurrentLevel}, AttemptIndex: {AttemptIndex}, Lives: {Lives}, BestScores: {bestScores}";
        }
    }
}
