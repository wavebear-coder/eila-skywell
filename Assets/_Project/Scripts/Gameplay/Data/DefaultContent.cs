using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Default tuning. Single source of truth for both the editor scene builder (saved as assets on first build)
    /// and runtime fallbacks (tests, missing references). Lv.1 targets per class are noted on each body.
    /// </summary>
    public static class DefaultContent
    {
        public static readonly ClassId[] AllClasses =
            { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper };

        public static ClassData[] CreateAllClasses()
        {
            var result = new ClassData[AllClasses.Length];
            for (int i = 0; i < AllClasses.Length; i++) result[i] = CreateClass(AllClasses[i]);
            return result;
        }

        public static ClassData CreateClass(ClassId id)
        {
            switch (id)
            {
                // Lv.1 ≈ HP 420 · ATK 20 · DEF 20 · 치명 8% · 공속 0.9s
                case ClassId.Bulwark:
                    return Class(id, "방벽수", "탱커 · 근접", ClassMechanic.Guard,
                        Body("Bulwark", "방벽수", hp: 300f, atk: 11f, def: 15f, crit: 0.07f, critMult: 1.5f,
                            move: 4.5f, range: 1.7f, interval: 0.92f, new Color(0.45f, 0.6f, 0.85f), 1.1f),
                        basePrimary: new PrimaryStats(8, 4, 2, 12, 4, 3), growth: new PrimaryStats(1.0f, 0.4f, 0.1f, 1.4f, 0.3f, 0.2f),
                        perStr: 1.0f, perAgi: 0.3f, perInt: 0f, hpPerLevel: 22f, ranged: false,
                        CreateBulwarkSkills());
                // Lv.1 ≈ HP 320 · ATK 28 · DEF 10 · 치명 15% · 공속 0.7s
                case ClassId.BladeDancer:
                    return Class(id, "칼날무희", "근접 딜러", ClassMechanic.Combo,
                        Body("BladeDancer", "칼날무희", hp: 250f, atk: 11f, def: 7f, crit: 0.13f, critMult: 1.6f,
                            move: 4.75f, range: 1.6f, interval: 0.73f, new Color(0.86f, 0.32f, 0.38f), 1f),
                        basePrimary: new PrimaryStats(10, 9, 2, 7, 3, 5), growth: new PrimaryStats(1.2f, 1.0f, 0.1f, 0.8f, 0.2f, 0.4f),
                        perStr: 1.2f, perAgi: 0.6f, perInt: 0f, hpPerLevel: 15f, ranged: false,
                        CreateBladeDancerSkills());
                // Lv.1 ≈ HP 240 · ATK 30 · DEF 6 · 치명 10% · 공속 1.0s · 사거리 6
                case ClassId.Astromancer:
                    return Class(id, "별자리술사", "원거리 마법 딜러", ClassMechanic.Stars,
                        Body("Astromancer", "별자리술사", hp: 190f, atk: 11f, def: 4f, crit: 0.084f, critMult: 1.5f,
                            move: 4.5f, range: 6f, interval: 1.02f, new Color(0.62f, 0.45f, 0.9f), 1f),
                        basePrimary: new PrimaryStats(2, 4, 13, 5, 7, 4), growth: new PrimaryStats(0.1f, 0.3f, 1.5f, 0.6f, 0.6f, 0.3f),
                        perStr: 0f, perAgi: 0.2f, perInt: 1.4f, hpPerLevel: 12f, ranged: true,
                        CreateAstromancerSkills());
                // Lv.1 ≈ HP 270 · ATK 26 · DEF 8 · 치명 20% · 공속 0.8s · 사거리 7
                case ClassId.Tracker:
                    return Class(id, "추적자", "원거리 물리 딜러", ClassMechanic.Traps,
                        Body("Tracker", "추적자", hp: 210f, atk: 13f, def: 5.6f, crit: 0.164f, critMult: 1.7f,
                            move: 4.75f, range: 7f, interval: 0.844f, new Color(0.4f, 0.7f, 0.45f), 1f),
                        basePrimary: new PrimaryStats(4, 11, 3, 6, 3, 9), growth: new PrimaryStats(0.4f, 1.3f, 0.2f, 0.6f, 0.2f, 0.8f),
                        perStr: 0.5f, perAgi: 1.0f, perInt: 0f, hpPerLevel: 14f, ranged: true,
                        CreateTrackerSkills());
                // Lv.1 ≈ HP 280 · ATK 18 · DEF 10 · 치명 8% · 공속 1.0s · 사거리 5.5 · 회복량 ×1.24
                case ClassId.Wellkeeper:
                    return Class(id, "샘지기", "힐러 · 버퍼", ClassMechanic.Wells,
                        Body("Wellkeeper", "샘지기", hp: 210f, atk: 9f, def: 7.2f, crit: 0.064f, critMult: 1.5f,
                            move: 4.75f, range: 5.5f, interval: 1.02f, new Color(0.35f, 0.8f, 0.8f), 1f),
                        basePrimary: new PrimaryStats(3, 4, 9, 7, 12, 4), growth: new PrimaryStats(0.1f, 0.3f, 1.0f, 0.8f, 1.4f, 0.3f),
                        perStr: 0f, perAgi: 0f, perInt: 1.0f, hpPerLevel: 15f, ranged: true,
                        CreateWellkeeperSkills());
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }

        // ---------- skills (slot order; unlock Lv 1 / 3 / 5) ----------

        public static SkillData[] CreateBulwarkSkills() => new[]
        {
            Skill("bw_shield_bash", "방패강타", SkillShape.Circle, unlock: 1, cooldown: 5f, mult: 1.0f, range: 0f, radius: 2.2f,
                new Color(0.6f, 0.75f, 1f), status: StatusKind.Stun, statusDuration: 1.0f),
            Skill("bw_bastion", "수호의 벽", SkillShape.ShieldSelf, unlock: 3, cooldown: 12f, mult: 0.15f, range: 0f, radius: 0f,
                new Color(0.55f, 0.85f, 1f), bonus: 0.25f, duration: 6f),
            Skill("bw_retribution", "응징", SkillShape.GuardRelease, unlock: 5, cooldown: 9f, mult: 1.3f, range: 0f, radius: 3f,
                new Color(1f, 0.85f, 0.45f), bonus: 2.0f),
        };

        public static SkillData[] CreateBladeDancerSkills() => new[]
        {
            Skill("bd_gale_slash", "질풍베기", SkillShape.Dash, unlock: 1, cooldown: 4f, mult: 1.4f, range: 4f, radius: 1.2f,
                new Color(0.55f, 0.85f, 1f), combo: ComboRole.Builder),
            Skill("bd_whirl_dance", "회오리춤", SkillShape.Circle, unlock: 3, cooldown: 6f, mult: 1.1f, range: 0f, radius: 2.5f,
                new Color(1f, 0.8f, 0.35f), combo: ComboRole.Builder),
            Skill("bd_falling_petal", "낙화일섬", SkillShape.SingleTarget, unlock: 5, cooldown: 8f, mult: 2.2f, range: 3f, radius: 0f,
                new Color(1f, 0.45f, 0.6f), combo: ComboRole.Finisher),
        };

        public static SkillData[] CreateAstromancerSkills() => new[]
        {
            Skill("as_etch_star", "별 새기기", SkillShape.GroundCircle, unlock: 1, cooldown: 2.5f, mult: 0.8f, range: 7f, radius: 1.2f,
                new Color(1f, 0.92f, 0.55f), duration: 12f, placesStar: true),
            Skill("as_meteor", "유성 낙하", SkillShape.GroundCircle, unlock: 3, cooldown: 7f, mult: 1.6f, range: 7f, radius: 2.2f,
                new Color(1f, 0.6f, 0.35f), duration: 12f, placesStar: true),
            Skill("as_constellation", "성좌 잇기", SkillShape.Constellation, unlock: 5, cooldown: 6f, mult: 1.4f, range: 0f, radius: 0.8f,
                new Color(0.75f, 0.6f, 1f), bonus: 1.2f),
        };

        public static SkillData[] CreateTrackerSkills() => new[]
        {
            Skill("tr_weak_mark", "약점 표식", SkillShape.SingleTarget, unlock: 1, cooldown: 6f, mult: 0.7f, range: 8f, radius: 0f,
                new Color(1f, 0.4f, 0.3f), status: StatusKind.Mark, statusDuration: 8f, statusMagnitude: 0.3f),
            Skill("tr_snare", "올가미 덫", SkillShape.Trap, unlock: 3, cooldown: 8f, mult: 1.2f, range: 6f, radius: 1.8f,
                new Color(0.85f, 0.7f, 0.35f), status: StatusKind.Root, statusDuration: 2.5f, duration: 15f),
            Skill("tr_pierce", "관통 사격", SkillShape.Line, unlock: 5, cooldown: 7f, mult: 1.9f, range: 9f, radius: 0.7f,
                new Color(0.6f, 1f, 0.6f)),
        };

        public static SkillData[] CreateWellkeeperSkills() => new[]
        {
            Skill("wk_purify", "정화의 빛", SkillShape.SingleTarget, unlock: 1, cooldown: 3f, mult: 1.4f, range: 7f, radius: 0f,
                new Color(1f, 1f, 0.7f), status: StatusKind.Slow, statusDuration: 2f, statusMagnitude: 0.3f),
            Skill("wk_well", "치유의 샘", SkillShape.HealingWell, unlock: 3, cooldown: 14f, mult: 0.25f, range: 0f, radius: 3f,
                new Color(0.4f, 1f, 0.7f), duration: 6f, tick: 0.5f),
            Skill("wk_blessing", "샘의 축복", SkillShape.Blessing, unlock: 5, cooldown: 16f, mult: 1.5f, range: 0f, radius: 6f,
                new Color(0.6f, 0.95f, 1f), status: StatusKind.AttackUp, statusDuration: 8f, statusMagnitude: 0.25f),
        };

        // ---------- monsters ----------

        public static CharacterData CreateMossBlob(ItemData[] items = null)
        {
            var d = Body("MossBlob", "이끼방울", hp: 120f, atk: 9f, def: 5f, crit: 0.05f, critMult: 1.5f,
                move: 2.85f, range: 1.3f, interval: 1.4f, new Color(0.42f, 0.72f, 0.36f), 0.8f);
            d.Level = 1;
            d.ExpReward = 15;
            d.LootTable = CreateMossLoot(items ?? CreateItems());
            d.AggroRange = 6f;
            d.LeashRange = 12f;
            return d;
        }

        /// <summary>Tougher outer-ring monster (Lv.5) so growth has a next target.</summary>
        public static CharacterData CreateThornshell(ItemData[] items = null)
        {
            var d = Body("Thornshell", "가시껍질", hp: 420f, atk: 22f, def: 18f, crit: 0.05f, critMult: 1.5f,
                move: 2.6f, range: 1.4f, interval: 1.6f, new Color(0.78f, 0.5f, 0.3f), 1.05f);
            d.Level = 5;
            d.ExpReward = 70;
            d.LootTable = CreateThornshellLoot(items ?? CreateItems());
            d.AggroRange = 6f;
            d.LeashRange = 12f;
            return d;
        }

        /// <summary>Third hunting ground (Lv.12, south of spawn) so growth continues past Lv.8.</summary>
        public static CharacterData CreateCrystalGolem(ItemData[] items = null)
        {
            var d = Body("CrystalGolem", "뒤틀린 수정골렘", hp: 1400f, atk: 48f, def: 35f, crit: 0.05f, critMult: 1.5f,
                move: 2.4f, range: 1.6f, interval: 1.8f, new Color(0.45f, 0.75f, 0.95f), 1.25f);
            d.Level = 12;
            d.ExpReward = 260;
            d.AggroRange = 6f;
            d.LeashRange = 12f;
            d.LootTable = CreateGolemLoot(items ?? CreateItems());
            return d;
        }

        /// <summary>Lv.12 zone: 50% item chance, best field grades, most currency.</summary>
        public static LootTableData CreateGolemLoot(ItemData[] items) =>
            Loot("loot_crystal_golem", items, itemChance: 0.5f, grades: new[] { 25f, 35f, 27f, 10f, 3f },
                goldMin: 40, goldMax: 70, shardChance: 0.8f, shardMin: 4, shardMax: 7);

        // ---------- raid (GDD §9) ----------

        /// <summary>균열군주 모르겐 — tuned for a Lv.5+ party of five.</summary>
        public static CharacterData CreateMorgen()
        {
            var d = Body("Morgen", "균열군주 모르겐", hp: 20000f, atk: 40f, def: 30f, crit: 0.05f, critMult: 1.5f,
                move: 3.2f, range: 2.4f, interval: 1.8f, new Color(0.42f, 0.2f, 0.55f), 1.8f);
            d.Level = 8;
            d.ExpReward = 0; // raid clear grants EXP instead
            d.AggroRange = 60f;
            d.LeashRange = 200f;
            return d;
        }

        /// <summary>분열체 — phase 2 add.</summary>
        public static CharacterData CreateRiftling()
        {
            var d = Body("Riftling", "분열체", hp: 600f, atk: 14f, def: 8f, crit: 0.05f, critMult: 1.5f,
                move: 3.5f, range: 1.4f, interval: 1.2f, new Color(0.7f, 0.45f, 0.9f), 0.9f);
            d.Level = 8;
            d.ExpReward = 20;
            d.AggroRange = 30f;
            d.LeashRange = 60f;
            return d;
        }

        /// <summary>Raid set "균열군주의 잔해" (2: 치명 +5% · 4: 공속 +10%, HP +200).</summary>
        public static ItemData[] CreateRaidSetItems()
        {
            var items = new[]
            {
                Item("set_rift_helm", "균열군주의 투구", "균투", ItemSlotType.Helmet, ItemStat.MaxHealth, 60f, 10f,
                    ItemStat.Vitality, ItemStat.Strength, ItemStat.Intelligence, ItemStat.Defense),
                Item("set_rift_plate", "균열군주의 갑주", "균갑", ItemSlotType.Armor, ItemStat.Defense, 16f, 2.4f,
                    ItemStat.Vitality, ItemStat.MaxHealth, ItemStat.Spirit, ItemStat.Strength),
                Item("set_rift_grip", "균열군주의 손아귀", "균손", ItemSlotType.Gloves, ItemStat.Attack, 8f, 1.2f,
                    ItemStat.Agility, ItemStat.CritPct, ItemStat.AttackSpeedPct, ItemStat.Intelligence),
                Item("set_rift_stride", "균열군주의 발걸음", "균발", ItemSlotType.Boots, ItemStat.MoveSpeedPct, 5f, 0.06f,
                    ItemStat.Agility, ItemStat.Luck, ItemStat.Defense, ItemStat.MaxHealth),
            };
            foreach (var i in items) i.SetId = ItemSets.RiftLord;
            return items;
        }

        // ---------- items & loot (GDD §7) ----------

        public static ItemData[] CreateItems() => new[]
        {
            Item("wpn_shard_blade", "파편날", "파편", ItemSlotType.Weapon, ItemStat.Attack, 8f, 2f,
                ItemStat.Strength, ItemStat.Agility, ItemStat.CritPct, ItemStat.AttackSpeedPct, ItemStat.Attack),
            Item("wpn_star_rod", "별가지 지팡이", "별가", ItemSlotType.Weapon, ItemStat.Attack, 7f, 1.8f,
                ItemStat.Intelligence, ItemStat.Spirit, ItemStat.CritPct, ItemStat.Luck),
            Item("off_tide_shield", "물결 방패", "물결", ItemSlotType.Offhand, ItemStat.Defense, 6f, 1.2f,
                ItemStat.Vitality, ItemStat.MaxHealth, ItemStat.Defense, ItemStat.Strength),
            Item("hlm_moss_hood", "이끼 두건", "두건", ItemSlotType.Helmet, ItemStat.MaxHealth, 30f, 8f,
                ItemStat.Vitality, ItemStat.Spirit, ItemStat.Defense, ItemStat.Intelligence),
            Item("arm_pilgrim_coat", "순례자 외투", "외투", ItemSlotType.Armor, ItemStat.Defense, 8f, 1.6f,
                ItemStat.Vitality, ItemStat.MaxHealth, ItemStat.Strength, ItemStat.Spirit),
            Item("glv_wind_gloves", "바람결 장갑", "장갑", ItemSlotType.Gloves, ItemStat.Attack, 3f, 0.8f,
                ItemStat.Agility, ItemStat.AttackSpeedPct, ItemStat.CritPct, ItemStat.Strength),
            Item("bts_trail_boots", "길잡이 장화", "장화", ItemSlotType.Boots, ItemStat.MoveSpeedPct, 3f, 0.05f,
                ItemStat.Agility, ItemStat.MoveSpeedPct, ItemStat.Defense, ItemStat.Vitality),
            Item("nck_spring_drop", "샘물방울 목걸이", "목걸", ItemSlotType.Necklace, ItemStat.MaxHealth, 20f, 6f,
                ItemStat.Intelligence, ItemStat.Spirit, ItemStat.Luck, ItemStat.MaxHealth),
            Item("rng_ember_ring", "잔불 반지", "반지", ItemSlotType.Ring, ItemStat.CritPct, 1.5f, 0.05f,
                ItemStat.Strength, ItemStat.Agility, ItemStat.Intelligence, ItemStat.Luck, ItemStat.Attack),
        };

        /// <summary>Lv.1 field: 22% item chance, mostly 바랜/단단한.</summary>
        public static LootTableData CreateMossLoot(ItemData[] items) =>
            Loot("loot_moss_blob", items, itemChance: 0.22f, grades: new[] { 70f, 22f, 7f, 1f, 0f },
                goldMin: 3, goldMax: 8, shardChance: 0.3f, shardMin: 1, shardMax: 2);

        /// <summary>Lv.5 outer ring: 40% item chance, better grades, more currency.</summary>
        public static LootTableData CreateThornshellLoot(ItemData[] items) =>
            Loot("loot_thornshell", items, itemChance: 0.4f, grades: new[] { 45f, 32f, 17f, 5f, 1f },
                goldMin: 12, goldMax: 25, shardChance: 0.6f, shardMin: 2, shardMax: 4);

        private static ItemData Item(string id, string name, string shortName, ItemSlotType slot, ItemStat main,
            float mainBase, float perLevel, params ItemStat[] pool)
        {
            var d = ScriptableObject.CreateInstance<ItemData>();
            d.name = id;
            d.Id = id;
            d.DisplayName = name;
            d.ShortName = shortName;
            d.SlotType = slot;
            d.MainStat = main;
            d.MainBase = mainBase;
            d.MainPerLevel = perLevel;
            d.OptionPool = pool;
            return d;
        }

        private static LootTableData Loot(string assetName, ItemData[] items, float itemChance, float[] grades,
            int goldMin, int goldMax, float shardChance, int shardMin, int shardMax)
        {
            var t = ScriptableObject.CreateInstance<LootTableData>();
            t.name = assetName;
            t.ItemRolls = 1;
            t.ItemChance = itemChance;
            t.GradeWeights = grades;
            t.GoldMin = goldMin;
            t.GoldMax = goldMax;
            t.ShardChance = shardChance;
            t.ShardMin = shardMin;
            t.ShardMax = shardMax;
            t.Entries = new LootTableData.Entry[items.Length];
            for (int i = 0; i < items.Length; i++) t.Entries[i] = new LootTableData.Entry { Item = items[i], Weight = 1f };
            return t;
        }

        // ---------- builders ----------

        private static ClassData Class(ClassId id, string displayName, string role, ClassMechanic mechanic, CharacterData body,
            PrimaryStats basePrimary, PrimaryStats growth, float perStr, float perAgi, float perInt, float hpPerLevel, bool ranged,
            SkillData[] skills)
        {
            var c = ScriptableObject.CreateInstance<ClassData>();
            c.name = id.ToString();
            c.Id = id;
            c.DisplayName = displayName;
            c.Role = role;
            c.Mechanic = mechanic;
            c.Body = body;
            c.BasePrimary = basePrimary;
            c.GrowthPerLevel = growth;
            c.AttackPerStrength = perStr;
            c.AttackPerAgility = perAgi;
            c.AttackPerIntelligence = perInt;
            c.HealthPerLevel = hpPerLevel;
            c.RangedBasicAttack = ranged;
            c.Skills = skills;
            return c;
        }

        private static CharacterData Body(string assetName, string displayName, float hp, float atk, float def, float crit,
            float critMult, float move, float range, float interval, Color color, float scale)
        {
            var d = ScriptableObject.CreateInstance<CharacterData>();
            d.name = assetName;
            d.DisplayName = displayName;
            d.Stats = new CombatStats
            {
                MaxHealth = hp, Attack = atk, Defense = def, CritChance = crit, CritMultiplier = critMult,
                MoveSpeed = move, AttackRange = range, AttackInterval = interval,
            };
            d.PlaceholderColor = color;
            d.Scale = scale;
            return d;
        }

        private static SkillData Skill(string id, string displayName, SkillShape shape, int unlock, float cooldown, float mult,
            float range, float radius, Color color, ComboRole combo = ComboRole.None, float bonus = 0f,
            StatusKind status = StatusKind.None, float statusDuration = 0f, float statusMagnitude = 0f,
            float duration = 0f, float tick = 0.5f, bool placesStar = false)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.name = id;
            s.Id = id;
            s.DisplayName = displayName;
            s.Shape = shape;
            s.Combo = combo;
            s.UnlockLevel = unlock;
            s.Cooldown = cooldown;
            s.DamageMultiplier = mult;
            s.BonusMultiplier = bonus;
            s.Range = range;
            s.Radius = radius;
            s.Status = status;
            s.StatusDuration = statusDuration;
            s.StatusMagnitude = statusMagnitude;
            s.Duration = duration;
            s.TickInterval = tick;
            s.PlacesStar = placesStar;
            s.EffectColor = color;
            return s;
        }
    }
}
