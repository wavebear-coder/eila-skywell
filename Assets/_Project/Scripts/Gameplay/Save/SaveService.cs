using System;
using System.IO;
using ProjectJ.Core.Save;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    public enum SaveLoadStatus
    {
        /// <summary>No save yet — new account.</summary>
        New,
        Loaded,
        /// <summary>The file could not be read; it was moved aside and a new account started.</summary>
        RecoveredFromCorrupt,
        /// <summary>
        /// Written by a newer build; a temporary new account starts. The file is copied to *.newer.bak and the game must
        /// not write over it for the rest of the run.
        /// </summary>
        NewerVersion,
    }

    /// <summary>
    /// Reads/writes <see cref="SaveData"/> as JSON under persistentDataPath. Writes go to a temp file first and
    /// then replace the real one, so a crash mid-write never leaves a half file.
    /// </summary>
    public sealed class SaveService
    {
        public const string DefaultFileName = "save.json";

        public string Path { get; }

        public SaveService(string path = null)
        {
            Path = string.IsNullOrEmpty(path) ? System.IO.Path.Combine(Application.persistentDataPath, DefaultFileName) : path;
        }

        public bool Exists => File.Exists(Path);

        public SaveData Load(out SaveLoadStatus status)
        {
            if (!File.Exists(Path))
            {
                status = SaveLoadStatus.New;
                return new SaveData();
            }

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(File.ReadAllText(Path));
                if (data == null) throw new InvalidDataException("empty save");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Save unreadable, starting fresh ({e.Message}). Kept copy: {MoveAside("corrupt")}");
                status = SaveLoadStatus.RecoveredFromCorrupt;
                return new SaveData();
            }

            if (SaveRules.Migrate(data) == SaveCheck.FromNewerVersion)
            {
                Debug.LogWarning($"[ProjectJ] Save version {data.Version} is newer than this build ({SaveData.CurrentVersion}); not loading it.");
                KeepNewerCopy();
                status = SaveLoadStatus.NewerVersion;
                return new SaveData();
            }
            SaveRules.Sanitize(data);
            status = SaveLoadStatus.Loaded;
            return data;
        }

        public void Write(SaveData data)
        {
            data.Version = SaveData.CurrentVersion;
            data.SavedAtUtc = DateTime.UtcNow.ToString("o");
            string json = JsonUtility.ToJson(data);
            string dir = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = Path + ".tmp";
            File.WriteAllText(temp, json);
            if (File.Exists(Path)) File.Replace(temp, Path, null);
            else File.Move(temp, Path);
        }

        /// <summary>Removes the save (keeping a backup copy) so the next start is a new account.</summary>
        public string Reset() => File.Exists(Path) ? MoveAside("reset") : null;

        private void KeepNewerCopy()
        {
            try
            {
                File.Copy(Path, Path + ".newer.bak", true);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Could not copy the newer save: {e.Message}");
            }
        }

        private string MoveAside(string reason)
        {
            string target = $"{Path}.{reason}-{DateTime.Now:yyyyMMdd-HHmmss}.bak";
            try
            {
                File.Move(Path, target);
                return target;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Could not move save aside: {e.Message}");
                return null;
            }
        }
    }
}
