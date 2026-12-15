using System;
using System.Collections.Generic;
using ProjectJ.Core.Cosmetics;

namespace ProjectJ.Core.Account
{
    /// <summary>A game server. Offline build: each server is its own folder of saves (Phase 7 connects real servers).</summary>
    public readonly struct GameServer
    {
        public readonly string Id;
        public readonly string Name;

        public GameServer(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }

    public static class GameServers
    {
        public const int SlotsPerServer = 3;

        public static readonly GameServer[] All =
        {
            new GameServer("s1", "새벽샘"),
            new GameServer("s2", "별무리"),
        };

        public static int IndexOf(string id) => Array.FindIndex(All, s => s.Id == id);
        public static bool Exists(string id) => IndexOf(id) >= 0;
    }

    /// <summary>One character on a server: name, class (fixed), look. Progress lives in its own save file.</summary>
    [Serializable]
    public sealed class CharacterEntry
    {
        public string Id = "";
        public string Name = "";
        /// <summary>Gameplay ClassId as int (Core does not know the enum).</summary>
        public int ClassId;
        public CharacterAppearance Appearance = new CharacterAppearance();
        /// <summary>Cached for the character list (the save file is the truth).</summary>
        public int Level = 1;
        public string CreatedUtc = "";
        public string LastPlayedUtc = "";
        /// <summary>삭제 대기 (Lv.30+): when the character is removed for good. Empty = not being deleted.</summary>
        public string DeleteAtUtc = "";

        public bool PendingDelete => !string.IsNullOrEmpty(DeleteAtUtc);

        public DateTime? DeleteAt =>
            DateTime.TryParse(DeleteAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToUniversalTime() : (DateTime?)null;
    }

    /// <summary>
    /// What one account owns on one server: the character list plus what the characters share —
    /// 외형 보관함 (costumes, mounts, pets, 샘결정, 뽑기권). 창고 is per character.
    /// </summary>
    [Serializable]
    public sealed class ServerAccount
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public List<CharacterEntry> Characters = new List<CharacterEntry>();
        public string LastCharacterId = "";
        /// <summary>Highest item uid any character of this server handed out (uids stay unique across characters).</summary>
        public long LastItemUid;
        public CosmeticCollection Cosmetics = new CosmeticCollection();
        /// <summary>일일 · 주간 과제 — shared by the server's characters, like the 뽑기권 they pay.</summary>
        public Missions.MissionBoard Missions = new Missions.MissionBoard();

        public CharacterEntry Find(string id) => string.IsNullOrEmpty(id) ? null : Characters.Find(c => c.Id == id);

        public bool IsFull => Characters.Count >= GameServers.SlotsPerServer;

        public void Sanitize()
        {
            if (Characters == null) Characters = new List<CharacterEntry>();
            Characters.RemoveAll(c => c == null || string.IsNullOrEmpty(c.Id));
            foreach (var c in Characters)
            {
                if (c.Appearance == null) c.Appearance = new CharacterAppearance();
                c.Appearance.Sanitize();
                c.Level = Math.Max(1, c.Level);
            }
            if (Cosmetics == null) Cosmetics = new CosmeticCollection();
            if (Missions == null) Missions = new Missions.MissionBoard();
            Missions.Sanitize();
            var last = Find(LastCharacterId);
            if (last == null || last.PendingDelete) LastCharacterId = FirstPlayable()?.Id ?? "";
        }

        /// <summary>First character not waiting for deletion.</summary>
        public CharacterEntry FirstPlayable() => Characters.Find(c => !c.PendingDelete);
    }

    /// <summary>
    /// 계정 단위 일일 제한 (every server and character together): 오늘의 제작 and 펫 경험치 던전.
    /// The raid's weekly limit stays per character.
    /// </summary>
    [Serializable]
    public sealed class AccountDaily
    {
        public string ScrollDayKey = "";
        public int ScrollCrafted;
        public string PetDungeonDayKey = "";
        public int PetDungeonClears;
        /// <summary>펫 경험치 결정 골드 판매 (하루 5개, 계정 합산).</summary>
        public string PetSaleDayKey = "";
        public int PetSaleCount;
    }

    public enum NameCheck
    {
        Ok,
        Empty,
        TooShort,
        TooLong,
        InvalidCharacters,
        Taken,
    }

    public enum DeleteResult
    {
        /// <summary>Removed now (below Lv.30).</summary>
        Deleted,
        /// <summary>Lv.30+: 24시간 삭제 대기, removed when the time is up (only a developer can restore it).</summary>
        Scheduled,
        AlreadyPending,
        NotFound,
    }

    public enum CreateResult
    {
        Ok,
        InvalidName,
        SlotsFull,
        InvalidClass,
    }

    /// <summary>캐릭터 생성 · 삭제 rules.</summary>
    public static class CharacterRules
    {
        public const int NameMin = 2, NameMax = 10;

        /// <summary>2–10 characters of 한글 (완성형), English letters or digits; unique on the server (case-insensitive).</summary>
        public static NameCheck CheckName(string name, ServerAccount account)
        {
            if (string.IsNullOrWhiteSpace(name)) return NameCheck.Empty;
            if (name.Length < NameMin) return NameCheck.TooShort;
            if (name.Length > NameMax) return NameCheck.TooLong;
            foreach (char ch in name)
            {
                bool ok = (ch >= '가' && ch <= '힣') || (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9');
                if (!ok) return NameCheck.InvalidCharacters;
            }
            if (account != null && account.Characters.Exists(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                return NameCheck.Taken;
            return NameCheck.Ok;
        }

        public static string Message(NameCheck check)
        {
            switch (check)
            {
                case NameCheck.Ok: return "사용할 수 있는 이름입니다";
                case NameCheck.Empty: return "이름을 입력하세요";
                case NameCheck.TooShort: return $"이름은 {NameMin}자 이상이어야 합니다";
                case NameCheck.TooLong: return $"이름은 {NameMax}자 이하여야 합니다";
                case NameCheck.InvalidCharacters: return "한글 · 영문 · 숫자만 쓸 수 있습니다 (띄어쓰기 불가)";
                case NameCheck.Taken: return "이미 이 서버에 있는 이름입니다";
                default: return "";
            }
        }

        /// <summary>Adds a character (name trimmed). <paramref name="isValidClass"/> lets the game layer check the class id.</summary>
        public static CreateResult Create(ServerAccount account, string name, int classId, CharacterAppearance look, DateTime nowUtc,
            Func<int, bool> isValidClass, out CharacterEntry created)
        {
            created = null;
            if (account == null) throw new ArgumentNullException(nameof(account));
            name = name?.Trim();
            if (account.IsFull) return CreateResult.SlotsFull;
            if (isValidClass != null && !isValidClass(classId)) return CreateResult.InvalidClass;
            if (CheckName(name, account) != NameCheck.Ok) return CreateResult.InvalidName;
            created = new CharacterEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = name,
                ClassId = classId,
                Appearance = (look ?? CharacterAppearance.Default(0)).Clone().Sanitize(),
                Level = 1,
                CreatedUtc = nowUtc.ToString("o"),
            };
            account.Characters.Add(created);
            account.LastCharacterId = created.Id;
            return CreateResult.Ok;
        }

        /// <summary>Lv.30+ characters wait this long before they are really deleted.</summary>
        public const int GraceLevel = 30;
        public static readonly TimeSpan Grace = TimeSpan.FromHours(24);

        /// <summary>캐릭터 삭제: below Lv.30 at once, from Lv.30 a 24-hour 삭제 대기 (slot and name stay taken).</summary>
        public static DeleteResult RequestDelete(ServerAccount account, string id, DateTime nowUtc)
        {
            var entry = account?.Find(id);
            if (entry == null) return DeleteResult.NotFound;
            if (entry.PendingDelete) return DeleteResult.AlreadyPending;
            if (entry.Level < GraceLevel)
            {
                Delete(account, id);
                return DeleteResult.Deleted;
            }
            entry.DeleteAtUtc = nowUtc.ToUniversalTime().Add(Grace).ToString("o");
            if (account.LastCharacterId == id) account.LastCharacterId = account.FirstPlayable()?.Id ?? "";
            return DeleteResult.Scheduled;
        }

        /// <summary>Removes characters whose 삭제 대기 is over; returns their ids (the caller deletes the save files).</summary>
        public static List<string> PurgeExpired(ServerAccount account, DateTime nowUtc)
        {
            var gone = new List<string>();
            if (account == null) return gone;
            foreach (var c in account.Characters.ToArray())
            {
                var at = c.DeleteAt;
                if (c.PendingDelete && (at == null || at.Value <= nowUtc.ToUniversalTime()))
                {
                    Delete(account, c.Id);
                    gone.Add(c.Id);
                }
            }
            return gone;
        }

        /// <summary>Developer only: cancels a 삭제 대기.</summary>
        public static bool Restore(ServerAccount account, string id)
        {
            var entry = account?.Find(id);
            if (entry == null || !entry.PendingDelete) return false;
            entry.DeleteAtUtc = "";
            return true;
        }

        /// <summary>Removes a character from the list right away (the caller deletes its save file). False when not found.</summary>
        public static bool Delete(ServerAccount account, string id)
        {
            if (account == null) return false;
            int removed = account.Characters.RemoveAll(c => c.Id == id);
            if (removed == 0) return false;
            if (account.LastCharacterId == id) account.LastCharacterId = account.FirstPlayable()?.Id ?? "";
            return true;
        }
    }
}
