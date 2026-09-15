using System.IO;
using Match3.Core;
using Match3.Sim;
using UnityEngine;

namespace Code.FileServices
{
    public interface IFileLoader
    {
        bool TryLoadFile<T>(string path, out T data);
    }

    public interface IFileWriter
    {
        bool TrySaveFile<T>(string path, T data);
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
                SpecialMatchLength = 4,
                SwapSeconds = 0.14f,
                SwapLeadSeconds = 0.04f,
                FallSecondsPerCell = 0.13f,
                MaxFallSeconds = 0.3f,
                ClearToFallSeconds = 0.07f,
                ClearStaggerSeconds = 0.008f,
                CascadeSeconds = 0f,
                MaxPlaybackSpeed = 3f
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
                CascadeBonus = CascadeBonus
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
        public System.Collections.Generic.List<string> Names;
        public System.Collections.Generic.List<string> Scores;
        public System.Collections.Generic.List<string> Dates;

        public override string ToString()
        {
            return $"Name: {Name}, CurrentLevel: {CurrentLevel}, Names: {string.Join(", ", Names)},\n Scores: {string.Join(", ", Scores)},\n Dates: {string.Join(", ", Dates)}";
        }
    }
}
