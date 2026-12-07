using System;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Items;
using ProjectJ.Core.Quests;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>메인 · 서브 퀘스트: event forwarding, rewards and 퀘스트 자동 이동.</summary>
    public sealed partial class PrototypeBootstrap
    {
        private float _nextQuestTownCheck;

        /// <summary>Off = quests ignore every event (tests that count exact rewards of other systems).</summary>
        [Tooltip("메인 · 서브 퀘스트 진행 (끄면 이벤트를 세지 않음)")]
        public bool QuestsEnabled = true;

        /// <summary>The character's quest progress (saved in its own file).</summary>
        public QuestLog Quests => SaveState.Quests ?? (SaveState.Quests = new QuestLog());

        public QuestBook QuestBook => QuestCatalog.Book;

        /// <summary>A quest finished and was paid (HUD toast).</summary>
        public event Action<QuestDef> QuestCompleted;

        /// <summary>Level of the playing character (1 before it spawns).</summary>
        public int PlayerLevel => CurrentClass != null ? ProgressOf(CurrentClass.Id).Level : 1;

        private void OnQuestEvent(QuestGoal goal, int param, int amount) => RecordQuest(goal, param, amount);

        private void ForwardMissionToQuests(Core.Missions.MissionGoal goal, int amount)
        {
            switch (goal)
            {
                case Core.Missions.MissionGoal.Enhance: RecordQuest(QuestGoal.Enhance, 0, amount); break;
                case Core.Missions.MissionGoal.Dismantle: RecordQuest(QuestGoal.Dismantle, 0, amount); break;
                case Core.Missions.MissionGoal.PetDungeon: RecordQuest(QuestGoal.PetDungeon, 0, amount); break;
            }
        }

        /// <summary>Counts an event toward the character's quests and pays whatever it finished.</summary>
        public void RecordQuest(QuestGoal goal, int param, int amount = 1)
        {
            if (Player == null || !QuestsEnabled) return;
            var finished = Quests.Record(QuestBook, goal, param, amount, PlayerLevel);
            foreach (var def in finished) GrantQuest(def);
            // 1차 각성: counted only while its quest is open, so a raid cleared before Lv.30 or this update doesn't count.
            if (goal == QuestGoal.ClearRaid && param >= Core.Growth.AwakeningRules.LevelOf(1)) TryAwaken(1);
        }

        private void GrantQuest(QuestDef def)
        {
            var r = def.Reward;
            if (r.Gold > 0 || r.Shards > 0) Bag.AddCurrency(r.Gold, r.Shards);
            if (r.HpPotions > 0) Bag.AddConsumable(ConsumableCatalog.HpPotion, r.HpPotions);
            if (r.TicketsEach > 0)
                foreach (GachaBanner b in Enum.GetValues(typeof(GachaBanner))) Cosmetics.AddTickets(b, r.TicketsEach);
            if (r.PetTickets > 0) Cosmetics.AddTickets(GachaBanner.Pet, r.PetTickets);
            string kind = def.Kind == QuestKind.Main ? "메인" : "서브";
            string head = def.IsStagePayout ? $"[{kind}] {def.Title} 구간 {def.StageCleared}/{def.Stages} 달성!" : $"[{kind}] {def.Title} 완료!";
            Notice?.Invoke(r.IsEmpty ? head : $"{head} {QuestCatalog.RewardText(r)}", new Color(1f, 0.85f, 0.4f));
            if (!def.IsStagePayout) QuestCompleted?.Invoke(def);
            // EXP last: a level-up can unlock the next step, and its toast should follow the completion.
            if (r.Exp > 0 && Player != null && Player.TryGetComponent<PlayerProgression>(out var progression)) progression.GainExp(r.Exp);
            MarkDirty();
        }

        /// <summary>
        /// 퀘스트 자동 이동: walks to where the current main step happens — its town, or the hunting spot of the
        /// character's level (any monster at or above the step's level counts). False with a reason otherwise.
        /// </summary>
        private bool MoveToQuest(out string message)
        {
            var def = Quests.CurrentMain(QuestBook);
            if (def == null)
            {
                message = "모든 메인 퀘스트를 완료했습니다";
                return false;
            }
            if (PlayerLevel < def.Level)
            {
                message = $"Lv.{def.Level}이 되면 진행할 수 있습니다";
                return false;
            }
            switch (def.Goal)
            {
                case QuestGoal.VisitTown:
                    if (UseWorldTowns && def.Param >= 0 && def.Param < _towns.Count)
                    {
                        var town = _towns[def.Param];
                        if (Player != null && TownAt(Player.transform.position) == town)
                        {
                            RecordQuest(QuestGoal.VisitTown, def.Param);
                            message = $"이미 {town.DisplayName}에 있습니다";
                            return true;
                        }
                        return BeginTravel(TownArrivalPoint(town), town.DisplayName, out message);
                    }
                    break;
                case QuestGoal.KillMonsters:
                    if (HasHuntingGrounds)
                    {
                        int level = Mathf.Clamp(PlayerLevel, Mathf.Max(def.Param, HuntingGrounds.MinLevel), HuntingGrounds.MaxLevel);
                        if (Player != null && HuntingGrounds.TryFindSpot(Player.transform.position, out var here) && here.Level >= def.Param)
                        {
                            message = "이곳에서 사냥하면 됩니다";
                            return true;
                        }
                        return BeginTravel(SpotArrivalPoint(level), HuntingGrounds.SpotName(level), out message);
                    }
                    break;
            }
            message = "이 퀘스트는 자동 이동이 없습니다";
            return false;
        }
    }
}
