using Code.Containers;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.FileServices
{
    public class UserDataLoader : IService
    {
        public UserData UserData { get; private set; }
        public bool IsReady { get; set; }

        public UserDataLoader()
        {
            FileManager fileManager = MainContainer.Instance.Resolve<FileManager>();
            string path = Constants.GetWritablePath(Constants.UserDataFileName);

            if (fileManager.TryLoad(FileType.JSON, path, out UserData data))
            {
                UserData = data;
                Debug.Log(UserData.ToString());
            }
            else
            {
                UserData = new UserData();
                Debug.LogWarning($"No user data at {path}, using defaults.");
            }

            IsReady = true;
        }

        public bool Save()
        {
            FileManager fileManager = MainContainer.Instance.Resolve<FileManager>();
            string path = Constants.GetWritablePath(Constants.UserDataFileName);
            return fileManager.TryWrite(FileType.JSON, path, UserData);
        }
    }
}
