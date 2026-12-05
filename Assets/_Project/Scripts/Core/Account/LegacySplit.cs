using System;
using System.Collections.Generic;
using System.Linq;
using ProjectJ.Core.Items;
using ProjectJ.Core.Save;

namespace ProjectJ.Core.Account
{
    /// <summary>
    /// Before 캐릭터 생성 the account was one save where a single character switched between the five classes.
    /// Every class that was played becomes its own character (named after the class, default look): the last played
    /// class first, then by level, filling 서버 1 then 서버 2. The shared bag and 창고 go to the last played character;
    /// 외형 보관함 goes to 서버 1. Classes beyond the free slots are dropped (5 classes ≤ 6 slots, so none today).
    /// </summary>
    public static class LegacySplit
    {
        public sealed class Placement
        {
            public int Server;
            public CharacterEntry Entry;
            public SaveData Save;
        }

        public sealed class Result
        {
            public ServerAccount[] Accounts;
            public readonly List<Placement> Characters = new List<Placement>();
        }

        private static bool Played(ClassSave c, int lastClass) =>
            c != null && (c.ClassId == lastClass || (c.Progress != null && (c.Progress.Level > 1 || c.Progress.Exp > 0)) || (c.Equipment != null && c.Equipment.Count > 0));

        public static Result Split(SaveData legacy, Func<int, string> className, DateTime nowUtc)
        {
            if (legacy == null) throw new ArgumentNullException(nameof(legacy));
            var result = new Result { Accounts = new ServerAccount[GameServers.All.Length] };
            for (int s = 0; s < result.Accounts.Length; s++) result.Accounts[s] = new ServerAccount { LastItemUid = legacy.LastItemUid };
            result.Accounts[0].Cosmetics = legacy.Cosmetics ?? new Cosmetics.CosmeticCollection();

            var played = (legacy.Classes ?? new List<ClassSave>())
                .Where(c => Played(c, legacy.LastClass))
                .OrderByDescending(c => c.ClassId == legacy.LastClass)
                .ThenByDescending(c => c.Progress?.Level ?? 1)
                .ToList();

            bool bagGiven = false;
            int server = 0;
            foreach (var cls in played)
            {
                while (server < result.Accounts.Length && result.Accounts[server].IsFull) server++;
                if (server >= result.Accounts.Length) break;
                var account = result.Accounts[server];
                string name = UniqueName(className?.Invoke(cls.ClassId) ?? "모험가", account);
                if (CharacterRules.Create(account, name, cls.ClassId, CharacterAppearance.Default(0), nowUtc, null, out var entry) != CreateResult.Ok)
                    continue;
                entry.Level = Math.Max(1, cls.Progress?.Level ?? 1);
                var save = new SaveData
                {
                    LastClass = cls.ClassId,
                    LastItemUid = legacy.LastItemUid,
                    Bag = bagGiven ? new Inventory() : (legacy.Bag ?? new Inventory()),
                    Storage = bagGiven ? new Storage() : (legacy.Storage ?? new Storage()),
                    Classes = new List<ClassSave> { cls },
                    LockoutWeekKey = legacy.LockoutWeekKey,
                    LockoutClears = legacy.LockoutClears,
                    PetDungeonDayKey = legacy.PetDungeonDayKey,
                    PetDungeonClears = legacy.PetDungeonClears,
                    SkillsGrandfathered = legacy.SkillsGrandfathered,
                    SkillUnlocksMoved = legacy.SkillUnlocksMoved,
                    LastHuntingSpot = legacy.LastHuntingSpot,
                    LastTown = legacy.LastTown,
                };
                bagGiven = true;
                result.Characters.Add(new Placement { Server = server, Entry = entry, Save = save });
            }
            foreach (var a in result.Accounts)
            {
                // The last played character is the one selected first.
                a.LastCharacterId = a.Characters.Count > 0 ? a.Characters[0].Id : "";
            }
            return result;
        }

        private static string UniqueName(string baseName, ServerAccount account)
        {
            string name = new string((baseName ?? "").Where(ch => CharacterRules.CheckName(ch.ToString() + ch, null) == NameCheck.Ok).ToArray());
            if (name.Length < CharacterRules.NameMin) name = "모험가";
            if (name.Length > CharacterRules.NameMax) name = name.Substring(0, CharacterRules.NameMax);
            if (CharacterRules.CheckName(name, account) == NameCheck.Ok) return name;
            for (int i = 2; i < 100; i++)
            {
                string suffix = i.ToString();
                string candidate = (name.Length + suffix.Length > CharacterRules.NameMax ? name.Substring(0, CharacterRules.NameMax - suffix.Length) : name) + suffix;
                if (CharacterRules.CheckName(candidate, account) == NameCheck.Ok) return candidate;
            }
            return name;
        }
    }
}
