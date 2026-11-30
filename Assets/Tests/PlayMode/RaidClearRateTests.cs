using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Items;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// 레이드 클리어율: the entry grades (전설 2 + 영웅) at +0 / +5 / +8, many real fights each, on a fixed frame step so a
    /// fight runs as fast as the machine allows. Rows are appended to Logs/{out}.tsv (방식 · 직업 · 레이드 · 시행 · 결과).
    /// out (default raid-rate), trials and filters come from Logs/raid-rate.cfg.
    /// </summary>
    [Explicit("raid clear-rate simulation (long)")]
    public class RaidClearRateTests
    {
        private const float FrameStep = 1f / 30f;
        private const float HumanReaction = 0.4f;

        /// <summary>P0/P5/P8 = 0.4초 지연 회피, Bot0 = +0 즉시 회피, Idle0 = +0 공격 없이 회피만 (동료에게 업혀 가기).</summary>
        private static readonly (string name, int enhance, float reaction, bool attacks)[] Modes =
        {
            ("P0", 0, HumanReaction, true), ("P5", 5, HumanReaction, true), ("P8", 8, HumanReaction, true),
            ("Bot0", 0, 0f, true), ("Idle0", 0, 0f, false),
            // 즉사 끔 (비교용): N = 사냥터 장비, S = 해당 레이드 전설 풀세트.
            ("N0", 0, HumanReaction, true), ("N5", 5, HumanReaction, true), ("S0", 0, HumanReaction, true), ("S5", 5, HumanReaction, true),
        };

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore, _autoPotionBefore;
        private float _dangerSince = -1f, _reaction;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            _autoPotionBefore = GameSettings.AutoPotion;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameSettings.AutoCombat = _autoCombatBefore;
            GameSettings.AutoPotion = _autoPotionBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private static PlayerController Player => PrototypeBootstrap.Player;

        /// <summary>Optional Logs/raid-rate.cfg lines: trials=N (default 1), modes=P0,P8 · raids=30,90 (default all).</summary>
        private static string Config(string key)
        {
            if (!File.Exists("Logs/raid-rate.cfg")) return null;
            foreach (var line in File.ReadAllLines("Logs/raid-rate.cfg"))
                if (line.StartsWith(key + "=")) return line.Substring(key.Length + 1).Trim();
            return null;
        }

        private static string Output(string suffix) => "Logs/" + (Config("out") ?? "raid-rate") + suffix;

        private static bool Selected(string key, string value)
        {
            var list = Config(key);
            return string.IsNullOrEmpty(list) || Array.IndexOf(list.Split(','), value) >= 0;
        }

        [UnityTest, Timeout(36_000_000)]
        public IEnumerator ClearRate([Values(ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper)] ClassId cls)
        {
            if (!int.TryParse(Config("trials"), out int trials)) trials = 1;
            Directory.CreateDirectory("Logs");
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
            var store = new MemoryLockoutStore { WeekKey = WeeklyLockout.WeekKeyFor(DateTime.Now), Clears = 0 };
            var raid = _boot.Raid;
            raid.Setup(_boot, store, () => DateTime.Now);
            raid.CountdownSeconds = 0.1f;
            GameSettings.AutoPotion = true;
            Time.captureDeltaTime = FrameStep;
            var progression = Player.GetComponent<PlayerProgression>();

            for (int i = 0; i < RaidCatalog.Count; i++)
            {
                var def = RaidCatalog.All[i];
                if (!Selected("raids", def.Level.ToString())) continue;
                while (progression.Level < def.Level) progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(progression.Level));
                foreach (var mode in Modes)
                {
                    if (!Selected("modes", mode.name)) continue;
                    Wear(progression, cls, def.Level, mode.enhance, mode.name[0] == 'S' ? i : -1);
                    bool noExecute = "NS".IndexOf(mode.name[0]) >= 0;
                    for (int t = 0; t < trials; t++)
                    {
                        _reaction = mode.reaction;
                        _dangerSince = -1f;
                        GameSettings.AutoCombat = mode.attacks;
                        // 승리 · 처치 EXP가 다음 판의 레벨(전투력)에 쌓이지 않게 판마다 되돌린다.
                        progression.Progress.Level = def.Level;
                        progression.Progress.Exp = 0;
                        progression.Setup(progression.Class, progression.Progress, progression.Equipment);
                        _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, ConsumableStack.MaxStack - _boot.Bag.CountOf(ConsumableCatalog.HpPotion));
                        Player.Self.HealToFull();
                        store.Clears = 0;
                        raid.Select(i);
                        Assert.IsTrue(raid.Begin(), $"raid {i} begins");
                        if (noExecute) raid.BossAI.PulseExecutes = null;
                        // 사망 원인: damage taken by label (pattern name, or the attacker for plain hits) and the last one.
                        var taken = new Dictionary<string, int>();
                        string pending = null, last = "-";
                        int pendingAmount = 0;
                        void Flush()
                        {
                            if (pending == null) return;
                            taken.TryGetValue(pending, out int sum);
                            taken[pending] = sum + pendingAmount;
                            last = pending;
                            pending = null;
                        }
                        Action<ProjectJ.Core.Combat.DamageResult, Combatant> onDamaged = (result, source) =>
                        {
                            Flush();
                            pending = source != null ? source.name : "?";
                            pendingAmount = result.Amount;
                        };
                        // Raised right after Damaged for hazard hits: replaces the attacker with the pattern name.
                        Action<Combatant, int, string> onHazard = (victim, amount, label) =>
                        {
                            if (victim == Player.Self && pending != null) pending = label;                        };
                        Player.Self.Damaged += onDamaged;
                        RaidHazard.Hit += onHazard;
                        float until = Time.time + raid.TimeLimit + 10f, start = Time.time;
                        while ((raid.State == RaidState.Countdown || raid.State == RaidState.Fighting) && Time.time < until)
                        {
                            Player.InputOverride = DodgeInput();
                            yield return null;
                        }
                        Player.InputOverride = null;
                        float bossLeft = raid.Boss != null ? raid.Boss.Health / raid.Boss.Stats.MaxHealth : 0f;
                        string why = raid.State == RaidState.Victory ? "win" : Player.Self.IsDead ? "death" : "timeout";
                        Player.Self.Damaged -= onDamaged;
                        RaidHazard.Hit -= onHazard;
                        Flush();
                        var damage = new List<string>();
                        foreach (var pair in taken) damage.Add($"{pair.Key}={pair.Value * 100f / Player.Self.Stats.MaxHealth:0}");
                        File.AppendAllText(Output(".tsv"), string.Format(CultureInfo.InvariantCulture,
                            "{0}\t{1}\t{2}\t{3}\t{4}\t{5:0}\t{6:0}\t{7}\t{8}\n", mode.name, cls, def.Level, t, why, Time.time - start, bossLeft * 100f,
                            last, string.Join(";", damage)));
                        if (raid.State == RaidState.Countdown || raid.State == RaidState.Fighting) raid.Abandon();
                        raid.Leave();
                        yield return null;
                        if (Player.Self.IsDead) Player.Self.HealToFull();
                        // Let the player's skill cooldowns run out before the next fight.
                        GameSettings.AutoCombat = false;
                        float rest = Time.time + 60f;
                        Time.captureDeltaTime = 1f;
                        while (Time.time < rest) yield return null;
                        Time.captureDeltaTime = FrameStep;
                    }
                }
            }
        }

        /// <summary>Logs/{out}.tsv → Logs/{out}-summary.md: clear counts, mean fight time, entry-gear power by enhancement.</summary>
        [Test]
        public void Summarize()
        {
            var cells = new Dictionary<(string mode, string cls, string raid), (int wins, int n)>();
            var modes = new Dictionary<(string mode, string raid), (int wins, int n, float winSeconds)>();
            foreach (var line in File.ReadAllLines(Output(".tsv")))
            {
                var f = line.Split('\t');
                if (f.Length < 7) continue;
                int win = f[4] == "win" ? 1 : 0;
                var key = (f[0], f[1], f[2]);
                cells.TryGetValue(key, out var c);
                cells[key] = (c.wins + win, c.n + 1);
                var total = (f[0], f[2]);
                modes.TryGetValue(total, out var m);
                modes[total] = (m.wins + win, m.n + 1, m.winSeconds + win * float.Parse(f[5], CultureInfo.InvariantCulture));
            }

            var text = new System.Text.StringBuilder("| 방식 | 직업 | 30 | 45 | 60 | 75 | 90 |\n|---|---|---|---|---|---|---|\n");
            var classes = new[] { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper };
            foreach (var mode in Modes)
                foreach (var cls in classes)
                {
                    text.Append($"| {mode.name} | {cls} |");
                    foreach (var def in RaidCatalog.All)
                        text.Append(cells.TryGetValue((mode.name, cls.ToString(), def.Level.ToString()), out var c) ? $" {c.wins}/{c.n} |" : " - |");
                    text.Append('\n');
                }

            text.Append("\n| 방식 (전 직업 합계 · 클리어 평균 초) | 30 | 45 | 60 | 75 | 90 |\n|---|---|---|---|---|---|\n");
            foreach (var mode in Modes)
            {
                text.Append($"| {mode.name} |");
                foreach (var def in RaidCatalog.All)
                    text.Append(modes.TryGetValue((mode.name, def.Level.ToString()), out var m) ? $" {m.wins}/{m.n} · {m.winSeconds / Mathf.Max(1, m.wins):0}s |" : " - |");
                text.Append('\n');
            }

            text.Append("\n| 전투력 (+8 입장 기준 = 100%) +0 / +5 | 30 | 45 | 60 | 75 | 90 |\n|---|---|---|---|---|---|\n");
            foreach (var cls in classes)
            {
                text.Append($"| {cls} |");
                var profile = DefaultContent.CreateClass(cls).ToProfile();
                foreach (var def in RaidCatalog.All)
                {
                    float entry = GearBalance.RaidReferencePower(cls, def.Level, false);
                    float p0 = GearBalance.CombatPower(profile, def.Level, GearBalance.RaidEntryLoadout(cls, def.Level, 0).Slots);
                    float p5 = GearBalance.CombatPower(profile, def.Level, GearBalance.RaidEntryLoadout(cls, def.Level, 5).Slots);
                    float mythic0 = GearBalance.CombatPower(profile, def.Level,
                        GearBalance.FieldLoadout(cls, def.Level, _ => ItemGrade.Mythic, def.Level, 0).Slots);
                    text.Append($" {p0 / entry * 100f:0} / {p5 / entry * 100f:0} (전신화+0 {mythic0 / entry * 100f:0}) |");
                }
                text.Append('\n');
            }
            // 상위 레벨 +0: a character 15 levels above the raid, in that level's recommended grades at +0.
            text.Append("\n| 레이드+15 레벨 +0 전투력 (아래 레이드 +8 입장 기준 = 100%) | 30 | 45 | 60 | 75 |\n|---|---|---|---|---|\n");
            foreach (var cls in classes)
            {
                text.Append($"| {cls} |");
                var profile = DefaultContent.CreateClass(cls).ToProfile();
                for (int i = 0; i + 1 < RaidCatalog.Count; i++)
                {
                    int higher = RaidCatalog.All[i + 1].Level;
                    float power = GearBalance.CombatPower(profile, higher, GearBalance.RaidEntryLoadout(cls, higher, 0).Slots);
                    text.Append($" {power / GearBalance.RaidReferencePower(cls, RaidCatalog.All[i].Level, false) * 100f:0} |");
                }
                text.Append('\n');
            }
            File.WriteAllText(Output("-summary.md"), text.ToString());
        }

        private Vector2? DodgeInput()
        {
            if (!RaidHazard.FindEscape(Player.transform.position, out var escape)) { _dangerSince = -1f; return null; }
            if (_dangerSince < 0f) _dangerSince = Time.time;
            if (Time.time - _dangerSince < _reaction) return null;
            CameraFacing.GroundAxes(out var right, out var forward);
            return new Vector2(Vector3.Dot(escape, right), Vector3.Dot(escape, forward)).normalized;
        }

        private sealed class MidRoll : ProjectJ.Core.Combat.IRandomSource
        {
            public float NextFloat() => 0.5f;
        }

        /// <summary>Entry loadout with the 6 armour + 3 accessory slots replaced by <paramref name="setRaid"/>'s 전설 set.</summary>
        private static ItemInstance[] FullSet(ClassId cls, int level, int setRaid, int enhance)
        {
            var items = DefaultContent.CreateRaidSetItems();
            var worn = (ItemInstance[])GearBalance.RaidEntryLoadout(cls, level, enhance).Slots.Clone();
            string classSet = ItemSets.ClassSetsOf(setRaid)[(int)cls], accessorySet = ItemSets.AccessorySetOf(setRaid);
            var replaced = new HashSet<ItemSlotType>();
            for (int s = 0; s < worn.Length; s++)
            {
                if (worn[s] == null) continue;
                var slot = worn[s].SlotType;
                var data = Array.Find(items, d => d.SlotType == slot && (d.SetId == classSet || d.SetId == accessorySet));
                if (data == null || !replaced.Add(slot)) continue;
                var item = ItemGenerator.Generate(data.ToTemplate(), ItemGrade.Legendary, RaidCatalog.All[setRaid].Level, new MidRoll());
                item.Enhance = enhance;
                worn[s] = item;
            }
            Assert.AreEqual(9, replaced.Count);
            return worn;
        }

        private void Wear(PlayerProgression progression, ClassId cls, int level, int enhance, int setRaid)
        {
            var bag = _boot.Bag;
            bag.Items.Clear();
            var slots = setRaid < 0 ? GearBalance.RaidEntryLoadout(cls, level, enhance).Slots : FullSet(cls, level, setRaid, enhance);
            for (int s = 0; s < slots.Length; s++)
            {
                var item = slots[s];
                if (item == null) continue;
                bag.TryAdd(item);
                progression.Equipment.Equip(bag, item.Uid, level, (EquipSlot)s);
            }
            bag.Items.Clear();
        }
    }
}
