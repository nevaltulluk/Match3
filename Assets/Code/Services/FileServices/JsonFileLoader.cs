using System;
using System.IO;
using UnityEngine;

namespace Code.FileServices
{
    public class JsonFileLoader : IFileLoader
    {
        public bool TryLoadFile<T>(string path, out T data)
        {
            data = default;
            try
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"JSON load skipped, file missing: {path}");
                    return false;
                }

                string jsonText = File.ReadAllText(path);
                data = JsonUtility.FromJson<T>(jsonText);
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"JSON load failed: {path}\n{e}");
                data = default;
                return false;
            }
        }
    }
}
