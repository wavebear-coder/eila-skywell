using System;
using System.IO;
using ProjectJ.Core.Account;
using ProjectJ.Core.Save;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Offline account storage: persistentDataPath/servers/{serverId}/account.json (character list + shared 창고 · 외형)
    /// and char_{id}.json per character (a <see cref="SaveData"/> holding that character's one class).
    /// Writes are atomic (temp file → replace), deleted characters are kept as .bak copies.
    /// </summary>
    public sealed class AccountService
    {
        public const string AccountFile = "account.json";

        public string Root { get; }

        public AccountService(string root = null)
        {
            Root = string.IsNullOrEmpty(root) ? Path.Combine(Application.persistentDataPath, "servers") : root;
        }

        public string ServerDir(string serverId) => Path.Combine(Root, serverId);
        public string AccountPath(string serverId) => Path.Combine(ServerDir(serverId), AccountFile);
        public string CharacterPath(string serverId, string characterId) => Path.Combine(ServerDir(serverId), $"char_{characterId}.json");

        public bool AnyAccount()
        {
            foreach (var s in GameServers.All) if (File.Exists(AccountPath(s.Id))) return true;
            return false;
        }

        public ServerAccount LoadAccount(string serverId)
        {
            string path = AccountPath(serverId);
            ServerAccount account = null;
            if (File.Exists(path))
            {
                try
                {
                    account = JsonUtility.FromJson<ServerAccount>(File.ReadAllText(path));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[ProjectJ] Account file unreadable ({e.Message}); kept copy: {MoveAside(path, "corrupt")}");
                }
            }
            account = account ?? new ServerAccount();
            account.Sanitize();
            // 삭제 대기 over → gone for good.
            var gone = CharacterRules.PurgeExpired(account, DateTime.UtcNow);
            if (gone.Count > 0)
            {
                foreach (var id in gone)
                {
                    string charPath = CharacterPath(serverId, id);
                    if (File.Exists(charPath)) MoveAside(charPath, "deleted");
                }
                WriteAccount(serverId, account);
            }
            return account;
        }

        // ---------- 계정 단위 일일 제한 (all servers) ----------

        public string DailyPath => Path.Combine(Root, "daily.json");

        public AccountDaily LoadDaily()
        {
            try
            {
                if (File.Exists(DailyPath)) return JsonUtility.FromJson<AccountDaily>(File.ReadAllText(DailyPath)) ?? new AccountDaily();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Daily file unreadable ({e.Message}); kept copy: {MoveAside(DailyPath, "corrupt")}");
            }
            return new AccountDaily();
        }

        public void WriteDaily(AccountDaily daily) => WriteAtomic(DailyPath, JsonUtility.ToJson(daily ?? new AccountDaily()));

        public void WriteAccount(string serverId, ServerAccount account)
        {
            account.Version = ServerAccount.CurrentVersion;
            WriteAtomic(AccountPath(serverId), JsonUtility.ToJson(account));
        }

        /// <summary>Creates the character in the list and writes its first save (level 1, its class only).</summary>
        public CreateResult CreateCharacter(string serverId, ServerAccount account, string name, int classId, CharacterAppearance look,
            Func<int, bool> isValidClass, out CharacterEntry entry)
        {
            var result = CharacterRules.Create(account, name, classId, look, DateTime.UtcNow, isValidClass, out entry);
            if (result != CreateResult.Ok) return result;
            var save = new SaveData { LastClass = classId, LastItemUid = account.LastItemUid };
            save.GetOrAddClass(classId);
            new SaveService(CharacterPath(serverId, entry.Id)).Write(save);
            WriteAccount(serverId, account);
            return result;
        }

        /// <summary>
        /// 캐릭터 삭제: below Lv.30 the character goes now (save moved aside as .deleted-….bak); from Lv.30 it waits
        /// 24 hours (<see cref="CharacterRules.RequestDelete"/>) and is removed by the next <see cref="LoadAccount"/> after that.
        /// </summary>
        public DeleteResult DeleteCharacter(string serverId, ServerAccount account, string characterId)
        {
            var result = CharacterRules.RequestDelete(account, characterId, DateTime.UtcNow);
            if (result == DeleteResult.Deleted)
            {
                string path = CharacterPath(serverId, characterId);
                if (File.Exists(path)) MoveAside(path, "deleted");
            }
            if (result == DeleteResult.Deleted || result == DeleteResult.Scheduled) WriteAccount(serverId, account);
            return result;
        }

        /// <summary>Developer only (no in-game button): cancels a 삭제 대기 on <paramref name="serverId"/>.</summary>
        public bool RestoreCharacter(string serverId, string characterId)
        {
            var account = LoadAccount(serverId);
            if (!CharacterRules.Restore(account, characterId)) return false;
            WriteAccount(serverId, account);
            return true;
        }

        /// <summary>
        /// First start after the character update: splits the old single save (<paramref name="legacyPath"/>) into
        /// characters (<see cref="LegacySplit"/>) and moves it aside. No-op when accounts already exist or there is no old save.
        /// </summary>
        public bool MigrateLegacy(string legacyPath, Func<int, string> className)
        {
            if (AnyAccount() || string.IsNullOrEmpty(legacyPath) || !File.Exists(legacyPath)) return false;
            var legacy = new SaveService(legacyPath).Load(out var status);
            if (status != SaveLoadStatus.Loaded) return false;
            var split = LegacySplit.Split(legacy, className, DateTime.UtcNow);
            foreach (var p in split.Characters)
                new SaveService(CharacterPath(GameServers.All[p.Server].Id, p.Entry.Id)).Write(p.Save);
            for (int s = 0; s < split.Accounts.Length; s++)
                if (split.Accounts[s].Characters.Count > 0 || s == 0)
                    WriteAccount(GameServers.All[s].Id, split.Accounts[s]);
            MoveAside(legacyPath, "migrated");
            Debug.Log($"[ProjectJ] Old save split into {split.Characters.Count} character(s).");
            return true;
        }

        private static void WriteAtomic(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string temp = path + ".tmp";
            File.WriteAllText(temp, text);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }

        private static string MoveAside(string path, string reason)
        {
            string target = $"{path}.{reason}-{DateTime.Now:yyyyMMdd-HHmmss}.bak";
            try
            {
                File.Move(path, target);
                return target;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[ProjectJ] Could not move {path} aside: {e.Message}");
                return null;
            }
        }
    }

    /// <summary>
    /// The character picked on the title screen, handed to the game scene. Inactive (tests, opening the game scene
    /// directly in the editor) → the game uses the single legacy save as before.
    /// </summary>
    public static class GameSession
    {
        public const string TitleScene = "Title";
        public const string GameScene = "Prototype";

        public static AccountService Service { get; private set; }
        public static string ServerId { get; private set; }
        public static ServerAccount Account { get; private set; }
        public static string CharacterId { get; private set; }
        /// <summary>Set when the game returns to the title: open the character list of the same server directly.</summary>
        public static bool ReturnToSelect { get; set; }

        public static bool Active => Service != null && Account != null && Entry != null;
        public static CharacterEntry Entry => Account?.Find(CharacterId);

        public static string ServerName
        {
            get
            {
                int i = GameServers.IndexOf(ServerId);
                return i >= 0 ? GameServers.All[i].Name : "";
            }
        }

        public static void Begin(AccountService service, string serverId, ServerAccount account, string characterId)
        {
            Service = service;
            ServerId = serverId;
            Account = account;
            CharacterId = characterId;
        }

        /// <summary>계정 단위 일일 제한, loaded by the game scene when it starts in character mode.</summary>
        public static AccountDaily Daily { get; set; }

        public static void End()
        {
            Daily = null;
            Service = null;
            Account = null;
            ServerId = null;
            CharacterId = null;
        }

        /// <summary>Writes the account file (character list, shared storage / cosmetics).</summary>
        public static void SaveAccount()
        {
            if (Service != null && Account != null && !string.IsNullOrEmpty(ServerId)) Service.WriteAccount(ServerId, Account);
            if (Service != null && Daily != null) Service.WriteDaily(Daily);
        }

        public static string CharacterSavePath => Active ? Service.CharacterPath(ServerId, CharacterId) : null;
    }
}
