using ProjectJ.Core.Growth;
using ProjectJ.Core.Quests;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// GDD §6.4 퀘스트. Main chain = one chapter per hunting region: reach the town before it, then one hunting step for
    /// every level of the region (Lv.1–89), each paying <see cref="QuestRules.MainExp"/>. Sub quests are one-off side
    /// goals (강화 · 분해 · 펫 던전 · 레이드 토벌 · 마을 방문 · 처치) paying gold, 파편 조각, HP 물약 and 뽑기권 — never EXP, so the
    /// pace stays as planned. Built from <see cref="HuntingGrounds"/>, <see cref="RaidCatalog"/> and the text in
    /// <see cref="QuestScript"/>; append-only (saves index sub quests by position).
    /// </summary>
    public static class QuestCatalog
    {
        private static QuestBook _book;

        public static QuestBook Book => _book ?? (_book = Build());

        private static readonly string[] RaidBoss =
        {
            "균열군주 모르겐", "늪안개 마녀 이셀다", "서리불 거인 하르그림", "고대 수호자 아크라온", "심연 군주 벨자르",
        };

        private static readonly string[] RaidStory =
        {
            "첫 번째 큰 파편을 삼킨 군주. 메뉴 ▸ 레이드, 균열의 제단.",
            "거래를 속삭이던 안개의 주인. 메뉴 ▸ 레이드, 안개 저지대.",
            "불과 얼음을 함께 삼킨 거인. 메뉴 ▸ 레이드, 서리불 고원.",
            "옛 순례단의 죄를 지켜본 수호자. 메뉴 ▸ 레이드, 균열 변경.",
            "새 샘을 제 것으로 삼으려는 자. 파편을 돌려놓으세요. 메뉴 ▸ 레이드, 균열의 심연.",
        };

        private static QuestBook Build()
        {
            var book = new QuestBook();
            var regions = HuntingGrounds.Regions;
            var towns = HuntingGrounds.Towns;
            for (int r = 0; r < regions.Length; r++)
            {
                var region = regions[r];
                var script = QuestScript.Chapters[r];
                string chapter = $"{r + 1}장 {script.Title}";
                int town = HuntingGrounds.TownBefore(r);
                string townName = town < towns.Count ? towns[town].Name : "마을";
                book.Main.Add(new QuestDef
                {
                    Id = $"main_r{r}_town",
                    Kind = QuestKind.Main,
                    Chapter = chapter,
                    Title = $"{townName}로",
                    Story = script.TownLine,
                    Goal = QuestGoal.VisitTown,
                    Param = town,
                    Target = 1,
                    Level = region.MinLevel,
                    Objective = $"{townName} 도착",
                    Reward = r == 0 ? default : new QuestReward { HpPotions = 10 }, // 해오름 마을 = the start: nothing to fetch
                });
                int last = System.Math.Min(region.MaxLevel, LevelCurve.MaxLevel - 1);
                int bundle = 0, step = 0;
                for (int lv = region.MinLevel; lv <= last; lv++, step++)
                {
                    if (step == script.Bundles[bundle].Lines.Length)
                    {
                        bundle++;
                        step = 0;
                    }
                    var part = script.Bundles[bundle];
                    int minLevel = System.Math.Max(1, lv - QuestRules.KillLevelSlack);
                    int kills = QuestRules.KillTarget(lv);
                    book.Main.Add(new QuestDef
                    {
                        Id = $"main_lv{lv}",
                        Kind = QuestKind.Main,
                        Chapter = chapter,
                        Title = $"{part.Name} ({step + 1}/{part.Lines.Length})",
                        Story = part.Lines[step],
                        Goal = QuestGoal.KillMonsters,
                        Param = minLevel,
                        Target = kills,
                        StageSize = QuestRules.StageKills,
                        Level = lv,
                        Objective = $"Lv.{minLevel} 이상 몬스터 {kills:N0}마리 처치",
                        Reward = new QuestReward { Exp = QuestRules.MainExp(lv) },
                    });
                }
            }

            Sub(book, "sub_enhance3", 3, "대장장이의 시험", "\"파편은 단련하라고 있는 것일세.\" 강화 창에서 장비를 강화해 보세요.", QuestGoal.Enhance, 0, 3,
                "장비 강화 3회 시도", new QuestReward { Gold = 3000 });
            Sub(book, "sub_dismantle5", 5, "파편 모으기", "낡은 장비에도 파편이 깃들어 있습니다. 쓰지 않는 장비를 분해하세요.", QuestGoal.Dismantle, 0, 5,
                "장비 5개 분해", new QuestReward { Shards = 3 });
            Sub(book, "sub_petdungeon", 15, "작은 동료의 성장", "파편 곁에서 깨어난 작은 동료를 키우세요. 상단 펫 던전에서 결정을 얻습니다.", QuestGoal.PetDungeon, 0, 1,
                "펫 던전 1회 클리어", new QuestReward { PetTickets = 1 });
            Sub(book, "sub_enhance30", 30, "숙련된 강화사", "\"손에 익어야 군주 앞에 선다.\" 장비 강화를 꾸준히 시도하세요.", QuestGoal.Enhance, 0, 30,
                "장비 강화 30회 시도", new QuestReward { Gold = 30000, Shards = 8 });
            var raids = RaidCatalog.All;
            for (int i = 0; i < raids.Length; i++)
            {
                var raid = raids[i];
                string boss = i < RaidBoss.Length ? RaidBoss[i] : "레이드 보스";
                string story = i < RaidStory.Length ? RaidStory[i] : $"메뉴 ▸ 레이드, {raid.Place}.";
                Sub(book, $"sub_raid{raid.Level}", raid.Level, $"{boss} 토벌", story,
                    QuestGoal.ClearRaid, raid.Level, 1, $"Lv.{raid.Level} 이상 레이드 1회 클리어",
                    new QuestReward { Gold = raid.Gold / 2, Shards = raid.Shards / 2, TicketsEach = 1 });
            }
            AddRegionSubs(book);
            return book;
        }

        /// <summary>Story side quests added later: they stay after the raid subs, because saves index subs by position.</summary>
        private static void AddRegionSubs(QuestBook book)
        {
            Visit(book, "sub_z1_towns", 10, "이웃 마을 인사", "가시울 마을에 순례단의 안부를 전하세요.", 2, Potions(20));
            Hunt(book, "sub_z1_hunt", 15, "덤불 길 정비", "마을 사이 길이 짐승으로 막혔습니다.", 12, 100, Shards(3));
            Dismantle(book, "sub_z1_smith", 20, "협곡 채굴 장비", "광부들이 쓸 쇠를 낡은 장비에서 얻으세요.", 20, Shards(5));
            Hunt(book, "sub_z1_end", 30, "제단 앞의 정찰", "제단 주변의 괴물을 줄여 길을 살피세요.", 28, 200,
                new QuestReward { Shards = 8, HpPotions = 30 });
            Visit(book, "sub_z2_camp", 40, "잿바람 마을의 피난민", "황무지를 피해 온 사람들이 잿바람 마을에 모였습니다.", 5, Potions(30));
            Hunt(book, "sub_z2_hunt", 40, "늪길 확보", "뱃길이 막히면 마을이 굶습니다.", 37, 300, Shards(8));
            Enhance(book, "sub_z2_smith", 45, "마녀의 안개에 맞서", "안개를 뚫으려면 장비부터 단련하세요.", 20, Shards(8));
            Sub(book, "sub_z2_pet", 45, "안개 속의 길잡이", "안개 속에서는 작은 동료의 눈이 필요합니다.", QuestGoal.PetDungeon, 0, 5,
                "펫 던전 5회 클리어", Shards(10));
            Visit(book, "sub_z3_camp", 60, "불씨 마을의 구조 요청", "불씨 마을에서 급한 전갈이 왔습니다.", 8, Potions(40));
            Hunt(book, "sub_z3_hunt", 60, "고원의 방어선", "성벽을 지킬 시간을 벌어 주세요.", 57, 500, Shards(12));
            Enhance(book, "sub_z3_smith", 65, "용암에 견디는 장비", "불길 앞에서는 담금질이 전부입니다.", 50, Shards(15));
            Visit(book, "sub_z4_watch", 85, "심연 감시탑", "마지막 감시탑에 올라 균열을 살피세요.", 11, Potions(50));
            Hunt(book, "sub_z4_hunt", 80, "유적 외곽 소탕", "학자들이 비문을 옮길 길을 열어 주세요.", 77, 1000, Shards(20));
            Dismantle(book, "sub_z4_last", 85, "마지막 순례 준비", "가진 것을 파편으로 돌려 마지막 길을 채비하세요.", 200, Shards(25));
        }

        private static QuestReward Shards(int n) => new QuestReward { Shards = n };

        private static QuestReward Potions(int n) => new QuestReward { HpPotions = n };

        private static void Visit(QuestBook book, string id, int level, string title, string story, int town, QuestReward reward) =>
            Sub(book, id, level, title, story, QuestGoal.VisitTown, town, 1, $"{HuntingGrounds.Towns[town].Name} 도착", reward);

        private static void Hunt(QuestBook book, string id, int level, string title, string story, int minLevel, int kills, QuestReward reward) =>
            Sub(book, id, level, title, story, QuestGoal.KillMonsters, minLevel, kills, $"Lv.{minLevel} 이상 몬스터 {kills:N0}마리 처치", reward);

        private static void Dismantle(QuestBook book, string id, int level, string title, string story, int count, QuestReward reward) =>
            Sub(book, id, level, title, story, QuestGoal.Dismantle, 0, count, $"장비 {count}개 분해", reward);

        private static void Enhance(QuestBook book, string id, int level, string title, string story, int tries, QuestReward reward) =>
            Sub(book, id, level, title, story, QuestGoal.Enhance, 0, tries, $"장비 강화 {tries}회 시도", reward);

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
