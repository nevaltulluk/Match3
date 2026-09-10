using System;
using System.IO;
using UnityEngine;

namespace Code.FileServices
{
    public class JsonFileWriter : IFileWriter
    {
        public bool TrySaveFile<T>(string path, T data)
        {
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(path, json);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"JSON save failed: {path}\n{e}");
                return false;
            }
        }
    }
}
