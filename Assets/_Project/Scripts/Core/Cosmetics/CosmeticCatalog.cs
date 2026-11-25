using System;
using System.Collections.Generic;
using ProjectJ.Core.Items;

namespace ProjectJ.Core.Cosmetics
{
    /// <summary>외형 컬렉션 종류. Int values are stored in saves — append only.</summary>
    public enum CosmeticKind
    {
        /// <summary>무기 코스튬: 공격 속도 · 공격력 계열.</summary>
        WeaponCostume = 0,
        /// <summary>전신 코스튬: 추가 경험치 · 방어력 계열.</summary>
        BodyCostume = 1,
        /// <summary>탈것: 탑승 중 이동 속도(등급별 단계) + 회피(항상).</summary>
        Mount = 2,
        /// <summary>펫: 종마다 다른 능력, 레벨업 · 초월.</summary>
        Pet = 3,
    }

    /// <summary>뽑기 상점의 뽑기 종류 (뽑기권도 종류별로 따로).</summary>
    public enum GachaBanner
    {
        Costume = 0,
        Mount = 1,
        Pet = 2,
    }

    /// <summary>
    /// 펫 종 (세계관: 샘의 파편 곁에서 깨어나 순례단을 따르는 작은 정령·짐승들). Each species keeps its own abilities at
    /// every grade; 초월 moves a pet to the same species one grade up.
    /// </summary>
    public enum PetSpecies
    {
        None = -1,
        ShardFox = 0,
        MossTurtle = 1,
        StarOwl = 2,
        SpringSprite = 3,
        EmberLizard = 4,
    }

    [Serializable]
    public struct StatLine
    {
        public ItemStat Stat;
        public float Value;

        public StatLine(ItemStat stat, float value)
        {
            Stat = stat;
            Value = value;
        }
    }

    /// <summary>One collectible look (a costume / mount design, or a pet species at one grade). Template data, not saved.</summary>
    public sealed class CosmeticDef
    {
        public string Id;
        public string Name;
        public CosmeticKind Kind;
        public ItemGrade Grade;
        public PetSpecies Species = PetSpecies.None;
        /// <summary>Stats. Pets: the first <see cref="CosmeticRules.PetBaseLines"/> lines are Lv.30 (MAX) values scaled by
        /// <see cref="CosmeticRules.PetStatScale"/>; 심화 · 특화 lines are fixed.</summary>
        public StatLine[] Stats = Array.Empty<StatLine>();
        /// <summary>탈것: m/s added to the move speed while riding.</summary>
        public float MountSpeed;
        /// <summary>Short flavour line for the collection window.</summary>
        public string Lore = "";
        /// <summary>Placeholder look: RGB tint (0..1) used by the game layer.</summary>
        public float R = 1f, G = 1f, B = 1f;

        public bool IsPet => Kind == CosmeticKind.Pet;
    }

    /// <summary>
    /// Every costume / mount / pet. Grades reuse <see cref="ItemGrade"/> (노말 · 매직 · 고급 · 영웅 · 전설 · 신화).
    /// Costumes: <see cref="CostumesPerGrade"/> per grade per kind — same 기본 옵션 per grade, 심화 / 특수 fixed per design. Mounts: two per grade. Pets: five species × six grades.
    /// </summary>
    public static class CosmeticCatalog
    {
        public const int GradeCount = 6;

        private static readonly List<CosmeticDef> _all = new List<CosmeticDef>();
        private static readonly Dictionary<string, CosmeticDef> _byId = new Dictionary<string, CosmeticDef>();

        public static IReadOnlyList<CosmeticDef> All
        {
            get
            {
                EnsureBuilt();
                return _all;
            }
        }

        public static CosmeticDef Find(string id)
        {
            EnsureBuilt();
            return id != null && _byId.TryGetValue(id, out var d) ? d : null;
        }

        /// <summary>Every def of <paramref name="kind"/> at <paramref name="grade"/>.</summary>
        public static List<CosmeticDef> Of(CosmeticKind kind, ItemGrade grade)
        {
            EnsureBuilt();
            return _all.FindAll(d => d.Kind == kind && d.Grade == grade);
        }

        /// <summary>The pool a banner draws from at one grade (costume banner = weapon + body costumes).</summary>
        public static List<CosmeticDef> Pool(GachaBanner banner, ItemGrade grade)
        {
            EnsureBuilt();
            return _all.FindAll(d => d.Grade == grade && BannerOf(d.Kind) == banner);
        }

        public static GachaBanner BannerOf(CosmeticKind kind) =>
            kind == CosmeticKind.Mount ? GachaBanner.Mount : kind == CosmeticKind.Pet ? GachaBanner.Pet : GachaBanner.Costume;

        public static CosmeticDef PetOf(PetSpecies species, ItemGrade grade)
        {
            EnsureBuilt();
            return _all.Find(d => d.IsPet && d.Species == species && d.Grade == grade);
        }

        public static string KindName(CosmeticKind kind)
        {
            switch (kind)
            {
                case CosmeticKind.WeaponCostume: return "무기 코스튬";
                case CosmeticKind.BodyCostume: return "전신 코스튬";
                case CosmeticKind.Mount: return "탈것";
                default: return "펫";
            }
        }

        public static string BannerName(GachaBanner banner)
        {
            switch (banner)
            {
                case GachaBanner.Costume: return "코스튬";
                case GachaBanner.Mount: return "탈것";
                default: return "펫";
            }
        }

        public static string SpeciesName(PetSpecies species)
        {
            switch (species)
            {
                case PetSpecies.ShardFox: return "파편여우";
                case PetSpecies.MossTurtle: return "이끼거북";
                case PetSpecies.StarOwl: return "별빛올빼미";
                case PetSpecies.SpringSprite: return "샘물정령";
                case PetSpecies.EmberLizard: return "불씨도마뱀";
                default: return "";
            }
        }

        // ---------------- tables (index = grade 0 노말 … 5 신화) ----------------

        /// <summary>Grade curve, share of the 신화 value: 노말 45 / 매직 55 / 고급 65 / 영웅 75 / 전설 85 / 신화 100%.</summary>
        private static readonly decimal[] Ratios = { 0.45m, 0.55m, 0.65m, 0.75m, 0.85m, 1m };

        public static readonly float[] GradeCurve = Array.ConvertAll(Ratios, r => (float)r);

        /// <summary>신화 value scaled down the <see cref="GradeCurve"/>, rounded to <paramref name="decimals"/>; grades below <paramref name="from"/> get 0.</summary>
        public static float[] Curve(float mythic, int decimals, int from = 0)
        {
            var v = new float[GradeCount];
            for (int g = from; g < GradeCount; g++)
                v[g] = (float)Math.Round((decimal)mythic * Ratios[g], decimals, MidpointRounding.AwayFromZero);
            return v;
        }

        /// <summary>Like <see cref="Curve"/> but rounded UP to a multiple of <paramref name="step"/> (공격력 / 방어력 / HP: 5 단위 올림).</summary>
        public static float[] CurveUp(float mythic, int step, int from = 0)
        {
            var v = new float[GradeCount];
            for (int g = from; g < GradeCount; g++)
                v[g] = (float)(Math.Ceiling((decimal)mythic * Ratios[g] / step) * step);
            return v;
        }

        /// <summary>One costume option: a stat and its value per grade (0 = not on that grade).</summary>
        public struct CostumeOption
        {
            public ItemStat Stat;
            public float[] Values;

            public CostumeOption(ItemStat stat, float[] values)
            {
                Stat = stat;
                Values = values;
            }
        }

        private static CostumeOption Opt(ItemStat stat, float[] values) => new CostumeOption(stat, values);

        // 심화 옵션 values: 고급 / 영웅 / 전설 / 신화 (none below 고급).
        private static readonly float[] Deep150 = { 0, 0, 75, 100, 125, 150 };
        private static readonly float[] Deep110 = { 0, 0, 65, 80, 95, 110 };
        private static readonly float[] DeepPotion = { 0, 0, 36, 44, 52, 60 };
        private static readonly float[] DeepRegen = { 0, 0, 29, 36, 43, 50 };
        /// <summary>특수 옵션 (전설 3% / 신화 7%).</summary>
        private static readonly float[] SpecialPct = { 0, 0, 0, 0, 3, 7 };
        /// <summary>신화 추가 특수 옵션 3%.</summary>
        private static readonly float[] MythicExtra = { 0, 0, 0, 0, 0, 3 };

        // ---- 무기 코스튬 ----
        /// <summary>기본 옵션 1줄: 공격력 · 일반공격력 · 스킬공격력 중 하나 (디자인마다 고정).</summary>
        public static readonly CostumeOption[] WeaponPowerChoice =
        {
            Opt(ItemStat.Attack, CurveUp(250f, 5)),
            Opt(ItemStat.BasicAttackPower, CurveUp(250f, 5)),
            Opt(ItemStat.SkillAttackPower, CurveUp(250f, 5)),
        };
        /// <summary>기본 옵션 (every weapon costume of a grade): 공격 속도 · 치명타 · 관통 · 명중.</summary>
        public static readonly CostumeOption[] WeaponBase =
        {
            Opt(ItemStat.AttackSpeedPct, Curve(120f, 1)),
            Opt(ItemStat.Crit, Curve(200f, 0)),
            Opt(ItemStat.Penetration, Curve(100f, 0)),
            Opt(ItemStat.Accuracy, CurveUp(250f, 5)),
        };
        /// <summary>심화 옵션 후보 (고급부터 2줄, 디자인마다 고정).</summary>
        public static readonly CostumeOption[] WeaponDeep =
        {
            Opt(ItemStat.BasicPenetration, Deep150),
            Opt(ItemStat.BasicCrit, Deep110),
            Opt(ItemStat.SkillPenetration, Deep150),
            Opt(ItemStat.SkillCrit, Deep110),
            Opt(ItemStat.PotionHealFlat, DeepPotion),
            Opt(ItemStat.HpRegenFlat, DeepRegen),
            Opt(ItemStat.MpRegenFlat, DeepRegen),
        };
        /// <summary>특수 옵션 후보 (전설부터 1줄, 디자인마다 고정).</summary>
        public static readonly CostumeOption[] WeaponSpecial =
        {
            Opt(ItemStat.AttackPct, SpecialPct),
            Opt(ItemStat.BasicAttackPowerPct, SpecialPct),
            Opt(ItemStat.SkillAttackPowerPct, SpecialPct),
        };
        /// <summary>신화 추가 특수 옵션.</summary>
        public static readonly CostumeOption WeaponMythicExtra = Opt(ItemStat.MaximizePct, MythicExtra);

        // ---- 전신 코스튬 ----
        /// <summary>기본 옵션 1줄: 방어력 · 일반공격 방어력 · 스킬 방어력 중 하나 (디자인마다 고정).</summary>
        public static readonly CostumeOption[] BodyGuardChoice =
        {
            Opt(ItemStat.Defense, CurveUp(250f, 5)),
            Opt(ItemStat.BasicDefense, CurveUp(250f, 5)),
            Opt(ItemStat.SkillDefense, CurveUp(250f, 5)),
        };
        /// <summary>기본 옵션: 추가 경험치 · 회피 · 치명타 저항 · HP 물약 회복량.</summary>
        public static readonly CostumeOption[] BodyBase =
        {
            Opt(ItemStat.ExpGainPct, Curve(50f, 1)),
            Opt(ItemStat.Evasion, CurveUp(250f, 5)),
            Opt(ItemStat.CritResist, Curve(200f, 0)),
            Opt(ItemStat.PotionHealFlat, CurveUp(60f, 5)),
        };
        public static readonly CostumeOption[] BodyDeep =
        {
            Opt(ItemStat.BasicAttackIgnore, Deep150),
            Opt(ItemStat.BasicCritResist, Deep110),
            Opt(ItemStat.SkillAttackIgnore, Deep150),
            Opt(ItemStat.SkillCritResist, Deep110),
            Opt(ItemStat.PotionHealFlat, DeepPotion),
            Opt(ItemStat.HpRegenFlat, DeepRegen),
            Opt(ItemStat.MpRegenFlat, DeepRegen),
        };
        public static readonly CostumeOption[] BodySpecial =
        {
            Opt(ItemStat.DefensePct, SpecialPct),
            Opt(ItemStat.BasicDefensePct, SpecialPct),
            Opt(ItemStat.SkillDefensePct, SpecialPct),
        };
        public static readonly CostumeOption BodyMythicExtra = Opt(ItemStat.DamageReductionPct, MythicExtra);

        /// <summary>
        /// 코스튬 수 (무기 · 전신 각각). 노말 … 전설 can be changed freely; 신화 is fixed at 3 (hand-picked options below).
        /// </summary>
        public static readonly int[] CostumesPerGrade = { 90, 80, 60, 40, 20, MythicCostumes };
        public const int MythicCostumes = 3;

        /// <summary>The 21 심화 pairs (7 후보 중 2줄), in a fixed order.</summary>
        public static readonly (int a, int b)[] DeepPairs = BuildPairs(7);

        private static (int, int)[] BuildPairs(int n)
        {
            var list = new List<(int, int)>();
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++) list.Add((i, j));
            return list.ToArray();
        }

        /// <summary>
        /// 신화 3종의 (기본 1줄 선택, 심화 a, 심화 b, 특수) — ① 일반 공격 특화 ② 스킬 특화 ③ 무기 만능 / 전신 생존.
        /// Indices into the choice / 심화 / 특수 tables.
        /// </summary>
        private static readonly (int choice, int a, int b, int special)[] WeaponMythicPicks = { (1, 0, 1, 1), (2, 2, 3, 2), (0, 0, 2, 0) };
        private static readonly (int choice, int a, int b, int special)[] BodyMythicPicks = { (1, 0, 1, 1), (2, 2, 3, 2), (0, 4, 5, 0) };

        /// <summary>
        /// What design #<paramref name="index"/> of a grade gets. Below 신화: 특수 cycles 0 / 1 / 2 and the 기본 choice cycles
        /// every three designs ((index / 3) % 3), so the nine choice × 특수 pairs all show up; the 21 심화 pairs are walked in a
        /// stride-8 order (a permutation of 0…20), so they repeat as evenly as possible and the 20 전설 are all different.
        /// </summary>
        public static (int choice, int a, int b, int special) DesignPick(CosmeticKind kind, int grade, int index)
        {
            if (grade >= (int)ItemGrade.Mythic)
                return (kind == CosmeticKind.WeaponCostume ? WeaponMythicPicks : BodyMythicPicks)[index % MythicCostumes];
            var pair = DeepPairs[index * 8 % DeepPairs.Length];
            return (index / 3 % 3, pair.a, pair.b, index % 3);
        }

        /// <summary>Every stat line of costume design #<paramref name="index"/>: 기본, 심화 (고급+), 특수 (전설+), 신화 추가.</summary>
        public static StatLine[] CostumeStats(CosmeticKind kind, int grade, int index)
        {
            bool weapon = kind == CosmeticKind.WeaponCostume;
            var lines = new List<StatLine>();
            void Put(CostumeOption o)
            {
                if (o.Values[grade] > 0f) lines.Add(new StatLine(o.Stat, o.Values[grade]));
            }
            var pick = DesignPick(kind, grade, index);
            Put((weapon ? WeaponPowerChoice : BodyGuardChoice)[pick.choice]);
            foreach (var o in weapon ? WeaponBase : BodyBase) Put(o);
            var deep = weapon ? WeaponDeep : BodyDeep;
            Put(deep[pick.a]);
            Put(deep[pick.b]);
            Put((weapon ? WeaponSpecial : BodySpecial)[pick.special]);
            Put(weapon ? WeaponMythicExtra : BodyMythicExtra);
            return lines.ToArray();
        }

        /// <summary>Base-option line count (the rest of a costume's lines are 심화 / 특수).</summary>
        public static int BaseLineCount(CosmeticKind kind) => (kind == CosmeticKind.WeaponCostume ? WeaponBase : BodyBase).Length + 1; // + the 기본 choice line

        // Name parts per grade: names are 꾸밈말 × 이름 in order (first two per grade are the original designs).
        // ⚠ Ids follow list order (cw_{grade}_{index}) — only append to these lists, never reorder.
        private static readonly string[][] WeaponAdj =
        {
            new[] { "낡은", "투박한", "연습용", "나무꾼의", "견습생의", "들판의", "어부의", "마을 경비의", "떠돌이의", "녹슨" },
            new[] { "푸른 띠", "구리 장식", "바닷바람", "이끼 무늬", "은빛", "산호", "갈대", "조약돌", "해무", "초승달" },
            new[] { "파편날", "물결", "별빛", "수정", "서리", "폭풍", "정령", "등불", "바람결", "심해" },
            new[] { "별무리", "성좌", "월광", "화염", "뇌명", "심연", "은하", "황금" },
            new[] { "새벽불꽃", "황혼", "균열", "용린", "천공" },
        };
        private static readonly string[][] WeaponNoun =
        {
            new[] { "검", "단검", "도끼", "창", "활", "지팡이", "망치", "곤봉", "낫" },
            new[] { "장검", "단검", "전투도끼", "창", "장궁", "마도봉", "철퇴", "쌍검" },
            new[] { "대검", "단도", "할버드", "석궁", "마도서", "전투망치" },
            new[] { "대검", "쌍검", "창", "장궁", "홀" },
            new[] { "검", "창", "활", "지팡이" },
        };
        private static readonly string[][] BodyAdj =
        {
            new[] { "낡은", "투박한", "수수한", "나무꾼의", "견습생의", "들판의", "어부의", "마을 경비의", "떠돌이의", "순례자의" },
            WeaponAdj[1], WeaponAdj[2], WeaponAdj[3], WeaponAdj[4],
        };
        private static readonly string[][] BodyNoun =
        {
            new[] { "망토", "외투", "작업복", "튜닉", "셔츠", "조끼", "가죽옷", "두건옷", "앞치마" },
            new[] { "외투", "셔츠", "로브", "망토", "경갑", "제복", "코트", "튜닉" },
            new[] { "갑주", "로브", "예복", "무희복", "망토", "전투복" },
            new[] { "갑주", "로브", "예복", "망토", "코트" },
            new[] { "예복", "갑주", "코트", "로브" },
        };

        private static readonly string[][] MythicLore =
        {
            new[] { "일반 공격을 극한까지 벼린 신화 무기.", "스킬의 힘을 끌어올리는 신화 무기.", "모든 공격에 힘을 싣는 신화 무기." },
            new[] { "일반 공격을 막아내는 신화 의복.", "스킬을 흘려보내는 신화 의복.", "끝까지 버티게 하는 신화 의복." },
        };

        /// <summary>The <paramref name="count"/> costume names of a grade: the hand-named ones first, then 꾸밈말 × 이름.</summary>
        private static List<string> CostumeNames(int grade, int count, string[] handNamed, string[][] adj, string[][] noun)
        {
            var names = new List<string>(handNamed);
            if (grade < adj.Length)
                foreach (var n in noun[grade])
                    foreach (var a in adj[grade])
                    {
                        if (names.Count >= count) break;
                        string name = $"{a} {n}";
                        if (!names.Contains(name)) names.Add(name);
                    }
            if (names.Count < count) throw new InvalidOperationException($"not enough costume names for grade {grade}");
            names.RemoveRange(count, names.Count - count);
            return names;
        }

        private static string CostumeId(string prefix, int grade, int index) =>
            index == 0 ? $"{prefix}_{grade}_a" : index == 1 ? $"{prefix}_{grade}_b" : $"{prefix}_{grade}_{index:00}"; // _a/_b = the original saves

        /// <summary>탈것 이동 속도, m/s added to the base speed — only while riding.</summary>
        public static readonly float[] MountSpeedByGrade = { 1.0f, 1.4f, 1.8f, 2.3f, 2.9f, 3.5f };
        /// <summary>탈것 회피 (rating, 10 = 1%) — always on while equipped: 1 / 2 / 3.5 / 5 / 7 / 10%.</summary>
        public static readonly float[] MountEvasion = { 10, 20, 35, 50, 70, 100 };

        private static void EnsureBuilt()
        {
            if (_all.Count > 0) return;
            string[][] weaponHand =
            {
                new[] { "견습 순례검", "나무 순례봉" }, new[] { "푸른 띠 단검", "구리 고리 지팡이" }, new[] { "파편날 장검", "물결 마도봉" },
                new[] { "별무리 대검", "성좌의 홀" }, new[] { "새벽불꽃 검", "황혼 수정봉" }, new[] { "샘의 왕검", "태초의 지팡이", "별을 가르는 성창" },
            };
            string[][] bodyHand =
            {
                new[] { "순례자 망토", "들꽃 작업복" }, new[] { "여행자 외투", "바닷바람 셔츠" }, new[] { "군도 경비복", "정령 무희복" },
                new[] { "파편 기사 갑주", "별지기 로브" }, new[] { "달그림자 예복", "균열 사냥꾼 코트" }, new[] { "에일라 수호자 의복", "샘의 사제복", "균열을 닫는 성의" },
            };
            string[] mountA = { "짐 나르는 당나귀", "초원 조랑말", "이끼 사슴", "파편 늑대", "하늘 갈기 말", "샘빛 일각수" };
            string[] mountB = { "통통 멧돼지", "갈대 타조", "줄무늬 표범", "바위 코뿔소", "폭풍 그리폰", "균열 비룡" };
            float[][] tint =
            {
                new[] { 0.78f, 0.78f, 0.78f }, new[] { 0.45f, 0.85f, 0.45f }, new[] { 0.35f, 0.6f, 1f },
                new[] { 0.75f, 0.45f, 1f }, new[] { 1f, 0.7f, 0.25f }, new[] { 1f, 0.35f, 0.35f },
            };

            for (int g = 0; g < GradeCount; g++)
            {
                var grade = (ItemGrade)g;
                var c = tint[g];
                int count = CostumesPerGrade[g];

                var weaponNames = CostumeNames(g, count, weaponHand[g], WeaponAdj, WeaponNoun);
                for (int i = 0; i < count; i++)
                    Add(new CosmeticDef { Id = CostumeId("cw", g, i), Name = weaponNames[i], Kind = CosmeticKind.WeaponCostume, Grade = grade,
                        Stats = CostumeStats(CosmeticKind.WeaponCostume, g, i), Lore = g >= (int)ItemGrade.Mythic ? MythicLore[0][i] : "순례자의 손에 쥐어지는 무기 외형.",
                        R = c[0], G = c[1], B = c[2] });

                var bodyNames = CostumeNames(g, count, bodyHand[g], BodyAdj, BodyNoun);
                for (int i = 0; i < count; i++)
                    Add(new CosmeticDef { Id = CostumeId("cb", g, i), Name = bodyNames[i], Kind = CosmeticKind.BodyCostume, Grade = grade,
                        Stats = CostumeStats(CosmeticKind.BodyCostume, g, i), Lore = g >= (int)ItemGrade.Mythic ? MythicLore[1][i] : "군도를 누비는 순례자의 전신 외형.",
                        R = c[0], G = c[1], B = c[2] });

                var mount = new[] { new StatLine(ItemStat.Evasion, MountEvasion[g]) };
                Add(new CosmeticDef { Id = $"mt_{g}_a", Name = mountA[g], Kind = CosmeticKind.Mount, Grade = grade, Stats = mount,
                    MountSpeed = MountSpeedByGrade[g], Lore = "군도의 길을 함께 달리는 탈것.", R = c[0], G = c[1], B = c[2] });
                Add(new CosmeticDef { Id = $"mt_{g}_b", Name = mountB[g], Kind = CosmeticKind.Mount, Grade = grade, Stats = mount,
                    MountSpeed = MountSpeedByGrade[g], Lore = "거친 땅도 가리지 않는 탈것.", R = c[0], G = c[1], B = c[2] });

                foreach (PetSpecies s in Enum.GetValues(typeof(PetSpecies)))
                {
                    if (s == PetSpecies.None) continue;
                    var (stats, lore, rgb) = PetStats(s, g);
                    Add(new CosmeticDef { Id = $"pet_{(int)s}_{g}", Name = SpeciesName(s), Kind = CosmeticKind.Pet, Grade = grade, Species = s,
                        Stats = stats, Lore = lore, R = rgb[0], G = rgb[1], B = rgb[2] });
                }
            }
        }

        private static void Add(CosmeticDef d)
        {
            _all.Add(d);
            _byId[d.Id] = d;
        }

        // ---- 펫 (GDD §13). 기본 2줄은 펫 레벨에 따라 성장 (아래 값 = 신화 Lv.30 MAX, 낮은 등급은 GradeCurve). ----
        /// <summary>펫 심화 옵션 (고급부터 2줄, 종류마다 고정): 명중 · 회피 rating (10 = 1%).</summary>
        private static readonly float[] PetDeepRating = { 0, 0, 40, 55, 70, 100 };
        /// <summary>펫 특화 옵션 (전설부터 1줄, 종류마다 고정): 전설 3% / 신화 6%.</summary>
        private static readonly float[] PetSpecialPct = { 0, 0, 0, 0, 3, 6 };
        /// <summary>펫 기본 옵션 (일반/스킬 공격력 · 방어력 중 종류마다 2개) 신화 Lv.30 값; 낮은 등급은 GradeCurve.</summary>
        private const float PetBaseMythic = 220f;

        /// <summary>
        /// One species' option table: 기본 2줄 (level-scaled), 심화 2줄 (명중 · 회피 · HP 자연 회복 · MP 자연 회복 중 2개),
        /// 특화 2줄 (종류별 특화 + PvP 공격력 / 방어력 %). Values per grade; 0 = not on that grade.
        /// </summary>
        public static CostumeOption[] PetOptions(PetSpecies s)
        {
            CostumeOption Deep(ItemStat stat) =>
                Opt(stat, stat == ItemStat.Accuracy || stat == ItemStat.Evasion ? PetDeepRating : DeepRegen);
            CostumeOption Base(ItemStat stat) => Opt(stat, CurveUp(PetBaseMythic, 5));
            switch (s)
            {
                case PetSpecies.ShardFox:
                    return new[]
                    {
                        Base(ItemStat.BasicAttackPower), Base(ItemStat.SkillAttackPower),
                        Deep(ItemStat.Evasion), Deep(ItemStat.MpRegenFlat), Opt(ItemStat.ArmorIgnorePct, PetSpecialPct), Opt(ItemStat.PvpAttackPct, PetSpecialPct),
                    };
                case PetSpecies.MossTurtle:
                    return new[]
                    {
                        Base(ItemStat.BasicDefense), Base(ItemStat.SkillDefense),
                        Deep(ItemStat.Evasion), Deep(ItemStat.HpRegenFlat), Opt(ItemStat.AttackIgnorePct, PetSpecialPct), Opt(ItemStat.PvpDefensePct, PetSpecialPct),
                    };
                case PetSpecies.StarOwl:
                    return new[]
                    {
                        Base(ItemStat.SkillAttackPower), Base(ItemStat.SkillDefense),
                        Deep(ItemStat.Accuracy), Deep(ItemStat.MpRegenFlat), Opt(ItemStat.CritDamagePct, PetSpecialPct), Opt(ItemStat.PvpAttackPct, PetSpecialPct),
                    };
                case PetSpecies.SpringSprite:
                    return new[]
                    {
                        Base(ItemStat.SkillAttackPower), Base(ItemStat.BasicDefense),
                        Deep(ItemStat.MpRegenFlat), Deep(ItemStat.Evasion), Opt(ItemStat.SkillDamagePct, PetSpecialPct), Opt(ItemStat.PvpDefensePct, PetSpecialPct),
                    };
                default:
                    return new[]
                    {
                        Base(ItemStat.BasicAttackPower), Base(ItemStat.BasicDefense),
                        Deep(ItemStat.Accuracy), Deep(ItemStat.HpRegenFlat), Opt(ItemStat.BossDamagePct, PetSpecialPct), Opt(ItemStat.PvpAttackPct, PetSpecialPct),
                    };
            }
        }

        /// <summary>Each species' abilities at grade index <paramref name="g"/> (기본 lines = Lv.30 MAX values).</summary>
        private static (StatLine[] stats, string lore, float[] rgb) PetStats(PetSpecies s, int g)
        {
            var stats = new List<StatLine>();
            foreach (var o in PetOptions(s))
                if (o.Values[g] > 0f) stats.Add(new StatLine(o.Stat, o.Values[g]));
            switch (s)
            {
                case PetSpecies.ShardFox:
                    return (stats.ToArray(), "단단한 결정도 꿰뚫는 이빨을 가진 여우. 일반공격력 · 스킬공격력 · 방어력 무시.", new[] { 1f, 0.6f, 0.3f });
                case PetSpecies.MossTurtle:
                    return (stats.ToArray(), "등에 이끼 정원을 지고 다니는 거북. 일반 · 스킬 방어력 · 공격력 무시.", new[] { 0.45f, 0.75f, 0.4f });
                case PetSpecies.StarOwl:
                    return (stats.ToArray(), "밤하늘 별자리를 읽는 올빼미. 스킬공격력 · 스킬 방어력 · 치명타 피해.", new[] { 0.55f, 0.6f, 1f });
                case PetSpecies.SpringSprite:
                    return (stats.ToArray(), "샘물이 모여 태어난 작은 정령. 스킬공격력 · 일반 방어력 · 스킬 피해.", new[] { 0.4f, 0.9f, 1f });
                default:
                    return (stats.ToArray(), "꼬리에 꺼지지 않는 불씨를 단 도마뱀. 일반공격력 · 일반 방어력 · 보스 피해.", new[] { 1f, 0.4f, 0.3f });
            }
        }
    }
}
