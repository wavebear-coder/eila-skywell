using System;
using System.Collections.Generic;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;

namespace ProjectJ.Core.Save
{
    /// <summary>
    /// GDD §10 local save (JSON, versioned). Everything the account owns: per-class growth and equipment, the
    /// shared bag and currencies, the last played class and the raid lockout. Plain serializable data.
    /// </summary>
    [Serializable]
    public sealed class SaveData
    {
        /// <summary>v2: consumables in the bag, storage (창고), learned skill books. v5: 명예 and 복수 목록. v6: 골드 int → long (JSON 숫자 호환, 변환 없음).
        /// v7: 순례 단련 단계 (<see cref="CharacterProgress.Training"/>) and 펫 경험치 결정 판매 daily limit — both start at 0.</summary>
        public const int CurrentVersion = 7;

        public int Version = CurrentVersion;
        public string SavedAtUtc = "";
        /// <summary>Gameplay ClassId as int (Core does not know the enum).</summary>
        public int LastClass = -1;
        public long LastItemUid;
        public Inventory Bag = new Inventory();
        public List<ClassSave> Classes = new List<ClassSave>();
        public string LockoutWeekKey = "";
        public int LockoutClears;
        /// <summary>펫 경험치 던전 daily limit (day key yyyyMMdd + rewarded clears that day).</summary>
        public string PetDungeonDayKey = "";
        public int PetDungeonClears;
        /// <summary>펫 경험치 결정 골드 판매 daily limit (account-wide; v7): day key yyyyMMdd + bought that day.</summary>
        public string PetSaleDayKey = "";
        public int PetSaleCount;
        public Storage Storage = new Storage();
        /// <summary>
        /// Skill books arrived in v2. Characters that already reached a skill's level before that keep it
        /// (granted once by the game layer, which knows the skill list), then this flag is set.
        /// </summary>
        public bool SkillsGrandfathered;
        /// <summary>
        /// Skill unlock levels moved (3/5/8/12/20 → 5/10/15/20/60). The game layer fills
        /// <see cref="CharacterProgress.LevelExempt"/> once, then sets this. Absent in older saves, so no format change.
        /// </summary>
        public bool SkillUnlocksMoved;
        /// <summary>Level of the hunting spot the player was last in (0 = none) — 사냥터 복귀 / 마지막 사냥터로 이동.</summary>
        public int LastHuntingSpot;
        /// <summary>Index of the town last entered (world layout): start / respawn point. −1 = the starting town.</summary>
        public int LastTown = -1;
        /// <summary>외형 보관함: costumes, mounts, pets, 샘결정 and 뽑기권 (account-wide).</summary>
        public CosmeticCollection Cosmetics = new CosmeticCollection();
        /// <summary>일일 · 주간 과제 (character mode: the server account's board).</summary>
        public Missions.MissionBoard Missions = new Missions.MissionBoard();
        /// <summary>메인 · 서브 퀘스트 (the character's own).</summary>
        public Quests.QuestLog Quests = new Quests.QuestLog();
        /// <summary>튜토리얼 (the character's own). Absent in older saves = not started, so no format change.</summary>
        public Tutorial.TutorialState Tutorial = new Tutorial.TutorialState();
        /// <summary>복수 목록 (v5, the character's own).</summary>
        public Combat.RevengeList Revenge = new Combat.RevengeList();

        public ClassSave FindClass(int classId) => Classes.Find(c => c.ClassId == classId);

        public ClassSave GetOrAddClass(int classId)
        {
            var c = FindClass(classId);
            if (c != null) return c;
            c = new ClassSave { ClassId = classId };
            Classes.Add(c);
            return c;
        }
    }

    [Serializable]
    public sealed class ClassSave
    {
        public int ClassId;
        public CharacterProgress Progress = new CharacterProgress();
        /// <summary>Only occupied slots (JsonUtility cannot store nulls inside arrays).</summary>
        public List<EquippedItem> Equipment = new List<EquippedItem>();
    }

    [Serializable]
    public sealed class EquippedItem
    {
        public int Slot;
        public ItemInstance Item;
    }

    /// <summary>펫 경험치 던전 daily limit backed by the save data (<see cref="ILockoutStore.WeekKey"/> holds the day key).</summary>
    public sealed class SavePetDungeonStore : ILockoutStore
    {
        private readonly SaveData _data;
        private readonly Action _changed;

        public SavePetDungeonStore(SaveData data, Action changed)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _changed = changed;
        }

        public string WeekKey
        {
            get => _data.PetDungeonDayKey ?? "";
            set
            {
                _data.PetDungeonDayKey = value;
                _changed?.Invoke();
            }
        }

        public int Clears
        {
            get => _data.PetDungeonClears;
            set
            {
                _data.PetDungeonClears = value;
                _changed?.Invoke();
            }
        }
    }

    /// <summary>펫 경험치 결정 판매 daily limit backed by the save data (day key + count).</summary>
    public sealed class SavePetSaleStore : ILockoutStore
    {
        private readonly SaveData _data;
        private readonly Action _changed;

        public SavePetSaleStore(SaveData data, Action changed)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _changed = changed;
        }

        public string WeekKey
        {
            get => _data.PetSaleDayKey ?? "";
            set
            {
                _data.PetSaleDayKey = value;
                _changed?.Invoke();
            }
        }

        public int Clears
        {
            get => _data.PetSaleCount;
            set
            {
                _data.PetSaleCount = value;
                _changed?.Invoke();
            }
        }
    }

    /// <summary>Raid lockout backed by the save data; <paramref name="changed"/> marks the save dirty.</summary>
    public sealed class SaveLockoutStore : ILockoutStore
    {
        private readonly SaveData _data;
        private readonly Action _changed;

        public SaveLockoutStore(SaveData data, Action changed)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            _changed = changed;
        }

        public string WeekKey
        {
            get => _data.LockoutWeekKey ?? "";
            set
            {
                _data.LockoutWeekKey = value;
                _changed?.Invoke();
            }
        }

        public int Clears
        {
            get => _data.LockoutClears;
            set
            {
                _data.LockoutClears = value;
                _changed?.Invoke();
            }
        }
    }
}
