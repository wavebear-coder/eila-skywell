using System;
using System.IO;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// productName 변경(project-j → 에일라: 하늘샘 순례)으로 데스크톱의 persistentDataPath가 바뀌므로, 옛 폴더의 저장을
    /// 한 번 복사한다. Android · iOS paths follow the bundle id, so there is no old sibling folder there. The old folder
    /// is left untouched as a backup.
    /// </summary>
    public static class LegacyDataMigration
    {
        public const string LegacyProductName = "project-j";
        private const string ServersFolder = "servers";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RunOnStartup()
        {
            if (Application.isBatchMode) return; // tests never touch real saves
            string current = Application.persistentDataPath;
            string parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent)) return;
            try
            {
                Migrate(Path.Combine(parent, LegacyProductName), current);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning($"[ProjectJ] Save folder migration failed: {e.Message}");
            }
        }

        /// <summary>
        /// Copies the single save and the account folder from <paramref name="from"/> to <paramref name="to"/>.
        /// Never overwrites. True if anything was copied.
        /// </summary>
        public static bool Migrate(string from, string to)
        {
            if (!Directory.Exists(from) || Path.GetFullPath(from) == Path.GetFullPath(to)) return false;
            string servers = Path.Combine(to, ServersFolder);
            if (Directory.Exists(servers)) return false; // already moved, or already playing in the new folder

            bool copied = false;
            Directory.CreateDirectory(to);
            string save = Path.Combine(from, SaveService.DefaultFileName);
            string newSave = Path.Combine(to, SaveService.DefaultFileName);
            if (File.Exists(save) && !File.Exists(newSave))
            {
                File.Copy(save, newSave);
                copied = true;
            }
            string oldServers = Path.Combine(from, ServersFolder);
            if (Directory.Exists(oldServers))
            {
                // Copied aside first: a half copy must not look like a finished one on the next start.
                string temp = servers + ".migrating";
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
                CopyDirectory(oldServers, temp);
                Directory.Move(temp, servers);
                copied = true;
            }
            return copied;
        }

        private static void CopyDirectory(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
            foreach (var dir in Directory.GetDirectories(from)) CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)));
        }
    }
}
