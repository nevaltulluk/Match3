using System.IO;
using UnityEngine;

namespace Code.Files
{
    // Where save data lives. In a player that is persistentDataPath; in the editor it is a folder
    // under Assets, so the file can be opened and edited while tuning.
    public static class StoragePaths
    {
        public const string UserDataFileName = "userdata.json";

        private const string EditorDataFolder = "Assets/UserData";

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
