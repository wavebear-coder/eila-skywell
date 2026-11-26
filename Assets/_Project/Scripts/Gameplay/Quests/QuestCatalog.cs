using ProjectJ.Core.Growth;
using ProjectJ.Core.Quests;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// GDD §6.4 퀘스트. Main chain = one chapter per hunting region: reach the town before it, then one hunting step for
    /// every level of the region (Lv.1–89), each paying <see cref="QuestRules.MainExp"/>. Sub quests are one-off side
    /// goals (강화 · 분해 · 펫 던전 · 레이드 토벌) paying gold, 파편 조각 and 뽑기권 — never EXP, so the pace stays as planned.
    /// Built from <see cref="HuntingGrounds"/> and <see cref="RaidCatalog"/>; append-only (saves index sub quests by position).
    /// </summary>
    public static class QuestCatalog
    {
        private static QuestBook _book;

        public static QuestBook Book => _book ?? (_book = Build());

        /// <summary>Chapter flavour, one per hunting region.</summary>
        private static readonly string[] ChapterStory =
        {
            "해오름 마을 촌장: 들판의 이끼 괴물들이 마을 울타리까지 내려왔네. 길을 터 주게.",
            "이끼골 마을 경비대: 가시 덤불 너머에서 짐승들이 사나워졌습니다. 원인을 찾아 주세요.",
            "가시울 마을 광부: 수정 협곡의 빛이 탁해졌어요. 균열의 기운이 스며든 것 같습니다.",
            "물안개 나루 뱃사공: 늪의 안개가 강까지 번졌소. 안개 속 무리를 흩어 주시오.",
            "늪지기 마을 약초꾼: 황무지의 잿바람이 약초밭을 덮칩니다. 바람을 부르는 것들을 막아 주세요.",
            "서리꽃 마을 파수꾼: 고원의 얼음이 녹지 않고 번져 갑니다. 서리 짐승들을 몰아내 주게.",
            "얼음샘 마을 대장장이: 용암 균열에서 불씨가 튀어 마을을 위협하네. 균열 주변을 정리해 주게.",
            "옛돌 마을 학자: 고대 유적의 수호자들이 깨어났습니다. 유적 깊은 곳을 조사해 주세요.",
            "유적지기 마을 감시자: 심연의 균열이 열렸다. 마지막 땅에서 균열의 근원을 끊어라.",
        };

        private static readonly string[] RaidBoss =
        {
            "균열군주 모르겐", "늪안개 마녀 이셀다", "서리불 거인 하르그림", "고대 수호자 아크라온", "심연 군주 벨자르",
        };

        private static QuestBook Build()
        {
            var book = new QuestBook();
            var regions = HuntingGrounds.Regions;
            var towns = HuntingGrounds.Towns;
            for (int r = 0; r < regions.Length; r++)
            {
                var region = regions[r];
                string chapter = $"{r + 1}장 {region.Name}";
                int town = HuntingGrounds.TownBefore(r);
                string townName = town < towns.Count ? towns[town].Name : "마을";
                book.Main.Add(new QuestDef
                {
                    Id = $"main_r{r}_town",
                    Kind = QuestKind.Main,
                    Chapter = chapter,
                    Title = $"{townName}로",
                    Story = r < ChapterStory.Length ? ChapterStory[r] : "",
                    Goal = QuestGoal.VisitTown,
                    Param = town,
                    Target = 1,
                    Level = region.MinLevel,
                    Objective = $"{townName} 도착",
                    Reward = r == 0 ? default : new QuestReward { HpPotions = 10 }, // 해오름 마을 = the start: nothing to fetch
                });
                int last = System.Math.Min(region.MaxLevel, LevelCurve.MaxLevel - 1);
                for (int lv = region.MinLevel; lv <= last; lv++)
                {
                    int minLevel = System.Math.Max(1, lv - QuestRules.KillLevelSlack);
                    int kills = QuestRules.KillTarget(lv);
                    book.Main.Add(new QuestDef
                    {
                        Id = $"main_lv{lv}",
                        Kind = QuestKind.Main,
                        Chapter = chapter,
                        Title = $"{region.Name} 토벌 ({lv - region.MinLevel + 1}/{last - region.MinLevel + 1})",
                        Story = $"{HuntingGrounds.SpotName(lv)} 근처의 몬스터를 처치하세요.",
                        Goal = QuestGoal.KillMonsters,
                        Param = minLevel,
                        Target = kills,
                        Level = lv,
                        Objective = $"Lv.{minLevel} 이상 몬스터 {kills:N0}마리 처치",
                        Reward = new QuestReward { Exp = QuestRules.MainExp(lv) },
                    });
                }
            }

            Sub(book, "sub_enhance3", 3, "대장장이의 시험", "강화 창에서 장비를 강화해 보세요.", QuestGoal.Enhance, 0, 3,
                "장비 강화 3회 시도", new QuestReward { Gold = 3000 });
            Sub(book, "sub_dismantle5", 5, "파편 모으기", "쓰지 않는 장비를 분해하면 파편 조각을 얻습니다.", QuestGoal.Dismantle, 0, 5,
                "장비 5개 분해", new QuestReward { Shards = 3 });
            Sub(book, "sub_petdungeon", 15, "작은 동료의 성장", "상단 펫 던전에서 펫 경험치 결정을 얻으세요.", QuestGoal.PetDungeon, 0, 1,
                "펫 던전 1회 클리어", new QuestReward { PetTickets = 1 });
            Sub(book, "sub_enhance30", 30, "숙련된 강화사", "강화 주문서와 골드로 장비를 꾸준히 강화하세요.", QuestGoal.Enhance, 0, 30,
                "장비 강화 30회 시도", new QuestReward { Gold = 30000, Shards = 8 });
            var raids = RaidCatalog.All;
            for (int i = 0; i < raids.Length; i++)
            {
                var raid = raids[i];
                string boss = i < RaidBoss.Length ? RaidBoss[i] : "레이드 보스";
                Sub(book, $"sub_raid{raid.Level}", raid.Level, $"{boss} 토벌", $"메뉴 ▸ 레이드에서 {raid.Place}의 {boss}을(를) 쓰러뜨리세요.",
                    QuestGoal.ClearRaid, raid.Level, 1, $"Lv.{raid.Level} 이상 레이드 1회 클리어",
                    new QuestReward { Gold = raid.Gold / 2, Shards = raid.Shards / 2, TicketsEach = 1 });
            }
            return book;
        }

        private static void Sub(QuestBook book, string id, int level, string title, string story, QuestGoal goal, int param, int target,
            string objective, QuestReward reward)
        {
            book.Sub.Add(new QuestDef
            {
                Id = id,
                Kind = QuestKind.Sub,
                Title = title,
                Story = story,
                Goal = goal,
                Param = param,
                Target = target,
                Level = level,
                Objective = objective,
                Reward = reward,
            });
        }

        /// <summary>Reward line for the UI, e.g. "EXP 1,234 · HP 물약 10".</summary>
        public static string RewardText(QuestReward r)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (r.Exp > 0) parts.Add($"EXP {r.Exp:N0}");
            if (r.Gold > 0) parts.Add($"골드 {r.Gold:N0}");
            if (r.Shards > 0) parts.Add($"파편 조각 {r.Shards}");
            if (r.HpPotions > 0) parts.Add($"HP 물약 {r.HpPotions}");
            if (r.TicketsEach > 0) parts.Add($"코스튬 · 탈것 · 펫 뽑기권 {r.TicketsEach}장씩");
            if (r.PetTickets > 0) parts.Add($"펫 뽑기권 {r.PetTickets}장");
            return parts.Count == 0 ? "없음" : string.Join(" · ", parts);
        }
    }
}
