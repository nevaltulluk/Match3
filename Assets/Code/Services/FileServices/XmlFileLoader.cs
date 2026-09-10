using System;
using System.IO;
using System.Xml.Serialization;
using UnityEngine;

namespace Code.FileServices
{
    public class XmlFileLoader : IFileLoader
    {
        public bool TryLoadFile<T>(string path, out T data)
        {
            data = default;
            try
            {
                if (!File.Exists(path))
                {
                    Debug.LogWarning($"XML load skipped, file missing: {path}");
                    return false;
                }

                var serializer = new XmlSerializer(typeof(T));
                using (var stream = new FileStream(path, FileMode.Open))
                {
                    data = (T)serializer.Deserialize(stream);
                }

                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"XML load failed: {path}\n{e}");
                data = default;
                return false;
            }
        }
    }
}
