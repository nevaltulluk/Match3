using System.IO;
using UnityEngine;

namespace Code
{
    public static class Constants
    {
        public const string InitScene = "InitScene";
        public const string MainScene = "MainScene";
        public const string GameScene = "GameScene";

        public const string UserDataFileName = "userdata.json";
        public const string ConfigFileName = "config.json";
        public const string ConfigAddress = "GameConfig";
        public const string EditorDataFolder = "Assets/UserData";

        public static string GetWritablePath(string fileName)
        {
#if UNITY_EDITOR
            return Path.Combine(EditorDataFolder, fileName).Replace('\\', '/');
#else
            return Path.Combine(Application.persistentDataPath, fileName);
#endif
        }
    }
}
