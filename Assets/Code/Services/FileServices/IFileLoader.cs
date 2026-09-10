using System.IO;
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

        public override string ToString()
        {
            return $"Easy: {Easy},\n Medium: {Medium},\n Hard: {Hard}";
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
        public System.Collections.Generic.List<string> Names;
        public System.Collections.Generic.List<string> Scores;
        public System.Collections.Generic.List<string> Dates;

        public override string ToString()
        {
            return $"Name: {Name}, Names: {string.Join(", ", Names)},\n Scores: {string.Join(", ", Scores)},\n Dates: {string.Join(", ", Dates)}";
        }
    }
}
