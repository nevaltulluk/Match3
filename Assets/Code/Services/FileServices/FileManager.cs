using System.Collections.Generic;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.FileServices
{
    public class FileManager : IService
    {
        private readonly Dictionary<FileType, IFileLoader> _loaders;
        private readonly Dictionary<FileType, IFileWriter> _writers;

        public bool IsReady { get; set; }

        public FileManager()
        {
            _loaders = new Dictionary<FileType, IFileLoader>
            {
                { FileType.JSON, new JsonFileLoader() },
                { FileType.XML, new XmlFileLoader() }
            };
            _writers = new Dictionary<FileType, IFileWriter>
            {
                { FileType.JSON, new JsonFileWriter() }
            };

            IsReady = true;
        }

        public bool TryLoad<T>(FileType fileType, string path, out T data)
        {
            data = default;
            if (!_loaders.TryGetValue(fileType, out IFileLoader loader))
            {
                Debug.LogError($"No loader registered for {fileType}");
                return false;
            }

            return loader.TryLoadFile(path, out data);
        }

        public bool TryWrite<T>(FileType fileType, string path, T data)
        {
            if (!_writers.TryGetValue(fileType, out IFileWriter writer))
            {
                Debug.LogError($"No writer registered for {fileType}");
                return false;
            }

            return writer.TrySaveFile(path, data);
        }

        public T Load<T>(FileType fileType, string path)
        {
            TryLoad(fileType, path, out T data);
            return data;
        }

        public void Write<T>(FileType fileType, string path, T data)
        {
            TryWrite(fileType, path, data);
        }
    }
}
