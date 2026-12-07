using System.Collections;
using System.Collections.Generic;
using System.Text;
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
    /// 레이드 실전 밸런스: every raid fought for real at its entry level — the player on 자동 전투 with 자동 물약, wearing the
    /// raid-entry gear (<see cref="GearBalance.RaidEntryLoadout"/>: 전설 2부위 + 영웅), plus the four AI companions (the game's
    /// own party). Run twice: standing in patterns (pure 자동 전투 — should fail) and stepping out of every telegraphed
    /// circle like a player would (should clear). Logs "[RaidSim]" lines. Explicit: run with -testFilter RaidBalanceSimTests.
    /// </summary>
    [Explicit("raid balance simulation (several minutes)")]
    public class RaidBalanceSimTests
    {
        /// <summary>자동 = 권장 장비 · 패턴 안 피함 (실패해야 함), 회피 = 권장 장비 · 피함 (클리어), 신화 자동 = 신화 2 + 전설 +8 · 안 피함 (압도로 클리어),
        /// DodgeDelayed5 / DodgeDelayed0 = 권장 장비와 같은 등급의 +5 / +0 · 0.4초 지연 회피.</summary>
        public enum SimMode { Auto, Dodge, DodgeDelayed, MythicAuto, DodgeDelayed5, DodgeDelayed0 }

        private static int EnhanceOf(SimMode mode) =>
            mode == SimMode.DodgeDelayed5 ? 5 : mode == SimMode.DodgeDelayed0 ? 0 : GearBalance.RaidEntryEnhance;

        private static string LabelOf(SimMode mode)
        {
            switch (mode)
            {
                case SimMode.Auto: return "자동";
                case SimMode.Dodge: return "회피";
                case SimMode.MythicAuto: return "신화2+전설 +8 자동";
                default: return $"회피(0.4초 지연) +{EnhanceOf(mode)}";
            }
        }

        /// <summary>회피(반응 지연): seconds between a circle appearing under the player and the player starting to move.</summary>
        private const float ReactionDelay = 0.4f;
        private float _reaction, _dangerSince = -1f;

        private const float SimSpeed = 4f;

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private MemoryLockoutStore _store;
        private bool _autoCombatBefore, _autoPotionBefore;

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
            Time.timeScale = 1f;
            GameSettings.AutoCombat = _autoCombatBefore;
            GameSettings.AutoPotion = _autoPotionBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();
        private RaidController Raid => _boot.Raid;

        [UnityTest, Timeout(3_000_000)]
        public IEnumerator EveryRaid_AtEntryLevel_WithFieldGear([Values(ClassId.BladeDancer, ClassId.Bulwark, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper)] ClassId cls,
            [Values(SimMode.Auto, SimMode.Dodge, SimMode.DodgeDelayed, SimMode.MythicAuto, SimMode.DodgeDelayed5, SimMode.DodgeDelayed0)] SimMode mode)
        {
            bool delayed = mode == SimMode.DodgeDelayed || mode == SimMode.DodgeDelayed5 || mode == SimMode.DodgeDelayed0;
            bool dodge = delayed || mode == SimMode.Dodge;
            _reaction = delayed ? ReactionDelay : 0f;
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
            _store = new MemoryLockoutStore { WeekKey = WeeklyLockout.WeekKeyFor(System.DateTime.Now), Clears = 0 };
            Raid.Setup(_boot, _store, () => System.DateTime.Now);
            Raid.CountdownSeconds = 0.1f;
            GameSettings.AutoCombat = true;
            GameSettings.AutoPotion = true;

            var report = new StringBuilder();
            for (int i = 0; i < RaidCatalog.Count; i++)
            {
                var def = RaidCatalog.All[i];
                while (Progression.Level < def.Level) Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(Progression.Level));
                Wear(cls, def.Level, mode == SimMode.MythicAuto, EnhanceOf(mode));
                for (int stage = Progression.Progress.Awakening + 1; stage <= ProjectJ.Core.Growth.CharacterProgress.AwakeningForLevel(def.Level); stage++)
                    Assert.IsTrue(Progression.Awaken(stage), $"awaken {stage}"); // 측정 조건: Lv.30+ 1차 · Lv.50+ 2차
                _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, ConsumableStack.MaxStack - _boot.Bag.CountOf(ConsumableCatalog.HpPotion));
                Player.Self.HealToFull();
                _store.Clears = 0;

                Raid.Select(i);
                Assert.IsTrue(Raid.Begin(), $"raid {i} begins");
                // Damage tally: by pattern (hazard label) for the player and for companions; the rest = boss melee / adds.
                var byPattern = new Dictionary<string, float>();
                float playerTaken = 0f, partyTaken = 0f;
                var cause = new Dictionary<Combatant, string>();
                var deadAtFrame = new Dictionary<Combatant, int>();
                void Tally(string key, float v) => byPattern[key] = (byPattern.TryGetValue(key, out var o) ? o : 0f) + v;
                System.Action<Combatant, int, string> onHazard = (victim, amount, label) =>
                {
                    bool me = victim == Player.Self;
                    Tally((me ? "나:" : "동료:") + label, amount);
                    if (victim.IsDead && deadAtFrame.TryGetValue(victim, out int f) && f == Time.frameCount) cause[victim] = label;
                };
                RaidHazard.Hit += onHazard;
                var members = new List<Combatant>(Raid.Companions) { Player.Self };
                var handlers = new List<(Combatant, System.Action<ProjectJ.Core.Combat.DamageResult, Combatant>)>();
                foreach (var m in members)
                {
                    var victim = m;
                    System.Action<ProjectJ.Core.Combat.DamageResult, Combatant> h = (r, src) =>
                    {
                        if (victim == Player.Self) playerTaken += r.Amount; else partyTaken += r.Amount;
                        if (victim.IsDead && !cause.ContainsKey(victim))
                        {
                            deadAtFrame[victim] = Time.frameCount;
                            cause[victim] = src == Raid.Boss ? "보스 평타" : "소환수";
                        }
                    };
                    victim.Damaged += h;
                    handlers.Add((victim, h));
                }
                Time.timeScale = SimSpeed;
                int potionsBefore = _boot.Bag.CountOf(ConsumableCatalog.HpPotion);
                float until = Time.time + Raid.TimeLimit + 10f;
                float fightStart = -1f, fightEnd = -1f;
                var dead = new HashSet<Combatant>();
                bool playerDied = false;
                float playerLow = 1f, partyLow = 1f;
                while ((Raid.State == RaidState.Countdown || Raid.State == RaidState.Fighting) && Time.time < until)
                {
                    if (Raid.State == RaidState.Fighting && fightStart < 0f) fightStart = Time.time;
                    foreach (var c in Raid.Companions)
                    {
                        if (c == null) continue;
                        if (c.IsDead) dead.Add(c);
                        partyLow = Mathf.Min(partyLow, c.Health / c.Stats.MaxHealth);
                    }
                    playerLow = Mathf.Min(playerLow, Player.Self.Health / Player.Self.Stats.MaxHealth);
                    if (Player.Self.IsDead) playerDied = true;
                    Player.InputOverride = dodge ? DodgeInput() : (Vector2?)null;
                    yield return null;
                }
                fightEnd = Time.time;
                Time.timeScale = 1f;
                Player.InputOverride = null;
                var boss = Raid.BossOf(i);
                float bossLeft = Raid.Boss != null ? Raid.Boss.Health / Raid.Boss.Stats.MaxHealth : 0f;
                int potions = potionsBefore - _boot.Bag.CountOf(ConsumableCatalog.HpPotion);
                string line = $"[RaidSim] {LabelOf(mode)} {cls} Lv.{def.Level} {boss.DisplayName}: {Raid.State} (패턴 ×{Raid.PlayerHazardScale:0.00}) {fightEnd - Mathf.Max(0f, fightStart):0}s · " +
                              $"보스 HP {bossLeft * 100f:0}% 남음 · 동료 사망 {dead.Count}/4 · 플레이어 사망 {(playerDied ? "예" : "아니오")} · " +
                              $"물약 {potions}개 · 최저 HP 나 {playerLow * 100f:0}% 동료 {partyLow * 100f:0}% · 보스 HP {boss.Stats.MaxHealth:N0} 공격 {boss.Stats.Attack:0} 방어 {boss.Stats.Defense:0} · " +
                              $"플레이어 공격 {Player.Self.Stats.Attack:0} 방어 {Player.Self.Stats.Defense:0} HP {Player.Self.Stats.MaxHealth:0}";
                RaidHazard.Hit -= onHazard;
                foreach (var (m, h) in handlers) if (m != null) m.Damaged -= h;
                var detail = new StringBuilder($"\n    받은 피해 나 {playerTaken:N0} · 동료 {partyTaken:N0} | ");
                foreach (var kv in byPattern) detail.Append($"{kv.Key} {kv.Value:N0} · ");
                detail.Append("| 사망 원인 ");
                foreach (var kv in cause) detail.Append($"{(kv.Key == Player.Self ? "나" : kv.Key.Data.DisplayName)}={kv.Value} ");
                line += detail.ToString();
                Debug.Log(line);
                report.AppendLine(line);
                if (Raid.State == RaidState.Countdown || Raid.State == RaidState.Fighting) Raid.Abandon();
                Raid.Leave();
                yield return null;
                if (Player.Self.IsDead) Player.Self.HealToFull();
                yield return null;
            }
            Debug.Log("[RaidSim] summary\n" + report);
            Assert.Pass(report.ToString());
        }

        /// <summary>A player stepping out of telegraphed circles (camera-relative joystick, like the real input).</summary>
        private Vector2? DodgeInput()
        {
            if (!RaidHazard.FindEscape(Player.transform.position, out var escape)) { _dangerSince = -1f; return null; }
            if (_dangerSince < 0f) _dangerSince = Time.time;
            if (Time.time - _dangerSince < _reaction) return null; // still reacting
            CameraFacing.GroundAxes(out var right, out var forward);
            return new Vector2(Vector3.Dot(escape, right), Vector3.Dot(escape, forward)).normalized;
        }

        /// <summary>Replaces everything worn with the recommended gear (전설 2부위 + 영웅, the level's region, item level = level)
        /// at <paramref name="enhance"/>; <paramref name="mythic"/> = the mastery gear instead.</summary>
        private void Wear(ClassId cls, int level, bool mythic, int enhance)
        {
            var bag = _boot.Bag;
            bag.Items.Clear();
            var loadout = mythic ? GearBalance.RaidMasteryLoadout(cls, level) : GearBalance.RaidEntryLoadout(cls, level, enhance);
            for (int s = 0; s < loadout.Slots.Length; s++)
            {
                var item = loadout.Slots[s];
                if (item == null) continue;
                bag.TryAdd(item);
                Progression.Equipment.Equip(bag, item.Uid, level, (EquipSlot)s); // same slot: both rings get replaced
            }
            bag.Items.Clear(); // the replaced pieces
        }
    }
}
