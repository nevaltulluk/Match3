using System.Collections.Generic;
using Code.ServiceLocator;
using UnityEngine;

namespace Code.Files
{
    public class UserDataLoader : IService, IUserDataStore
    {
        private readonly FileManager _fileManager;

        public UserData UserData { get; private set; }
        public bool IsReady { get; set; }

        // Stays synchronous: this is a local File.ReadAllText, not an Addressables fetch, and the
        // save file has to be there before anything asks which level the player is on.
        public UserDataLoader(FileManager fileManager)
        {
            _fileManager = fileManager;
            string path = StoragePaths.GetWritablePath(StoragePaths.UserDataFileName);

            if (_fileManager.TryLoad(FileType.JSON, path, out UserData data))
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

        // Levels are 1-based, so a fresh file - where the field deserializes to 0 - reads as level 1
        // without needing a fixup pass after every load.
        public int CurrentLevel => Mathf.Max(1, UserData.CurrentLevel);

        public void SetCurrentLevel(int number)
        {
            int clamped = Mathf.Max(1, number);

            // Moving to a different level starts its attempts over, so the new level opens on the first
            // board its designer chose. Setting the same number again is not a move and leaves the count
            // alone, so nothing can reset the rotation by re-committing where the player already is.
            if (clamped != UserData.CurrentLevel)
            {
                UserData.AttemptIndex = 0;
            }

            UserData.CurrentLevel = clamped;

            // A level ends far less often than a frame, so writing the file on every change costs
            // nothing and leaves no question about when progress is flushed.
            Save();
        }

        public void AdvanceLevel() => SetCurrentLevel(CurrentLevel + 1);

        // Which attempt at the current level the next round is, counted from zero.
        public int AttemptIndex => Mathf.Max(0, UserData.AttemptIndex);

        // A failed level is the only thing that moves the rotation on. Abandoning a round mid-play does
        // not count: the player never saw it through, and dealing them a different board for walking
        // away would make the board they were on unreachable.
        public void RegisterFailedAttempt()
        {
            UserData.AttemptIndex = AttemptIndex + 1;
            Save();
        }

        // Zero for a level that has never been played, which reads as "no best yet" everywhere it is
        // shown and is beaten by any real score.
        public int BestScoreOf(int levelNumber)
        {
            int index = Mathf.Max(1, levelNumber) - 1;
            List<int> scores = UserData.BestScores;

            return scores != null && index < scores.Count ? Mathf.Max(0, scores[index]) : 0;
        }

        // Returns true when this round set a new best, so the caller can say so without asking twice.
        // The list grows to fit the level rather than being sized up front: levels wrap past the end of
        // LevelList, so there is no fixed count to allocate for.
        public bool TrySetBestScore(int levelNumber, int score)
        {
            if (score <= BestScoreOf(levelNumber))
            {
                return false;
            }

            int index = Mathf.Max(1, levelNumber) - 1;
            UserData.BestScores ??= new List<int>();

            while (UserData.BestScores.Count <= index)
            {
                UserData.BestScores.Add(0);
            }

            UserData.BestScores[index] = score;
            Save();
            return true;
        }

        public bool Save()
        {
            string path = StoragePaths.GetWritablePath(StoragePaths.UserDataFileName);
            return _fileManager.TryWrite(FileType.JSON, path, UserData);
        }
    }
}
