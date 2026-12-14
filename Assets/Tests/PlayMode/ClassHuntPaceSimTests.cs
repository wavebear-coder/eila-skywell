using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// 직업 사냥 속도 측정 (시간당 EXP): 게임의 레벨 사냥터(전 지점, 지점당 4마리, 기본 리스폰)를 만들고 해당 레벨 지점에서
    /// 자동 전투 AUTO + 자동 물약으로 계속 사냥한다. 판정 없음(측정만).
    /// 가정: 고급 +3 12칸(아이템 레벨 = 현재 레벨), 레벨 고정, 코스튬·펫·동료·버프 없음, 물약 재고 충분, MP 사용 · 스킬 공통 대기 0.4초.
    /// 명령줄: CHP_LEVELS("1-90" 또는 "1,30,60"), CHP_SECONDS(기본 240), CHP_WARMUP(기본 60), CHP_SEEDS(기본 1),
    /// CHP_CHASE(추적 범위 m, 기본 게임 기본값), CHP_OUT.
    /// </summary>
    [Explicit("class hunting pace measurement (long)")]
    public class ClassHuntPaceSimTests
    {
        private const float Step = 0.05f; // fixed game time per frame
        private const int Enhance = 3, MonstersPerSpot = 4;
        private const float GlobalCooldown = 0.4f; // PrototypeSceneBuilder value

        private HashSet<GameObject> _preexisting;
        private bool _gridBefore;
        private AutoCombatMode _modeBefore;
        private bool _potionBefore;
        private int _potionHpBefore, _chaseBefore, _vSyncBefore, _frameRateBefore;
        private IRandomSource _randomBefore;

        private sealed class Tally
        {
            public int Kills, UncreditedDeaths, OffSpotKills, Deaths, Potions, Casts;
            public long Exp;
            public float Seconds, Combat, Approach, Travel, RespawnWait, OutOfRangeIdle, Rest, Dead, MinMp = 1f;
        }

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _potionBefore = GameSettings.AutoPotion;
            _potionHpBefore = GameSettings.AutoPotionHpPercent;
            _chaseBefore = GameSettings.AutoChaseRange;
            _randomBefore = CombatService.Random;
            _gridBefore = HuntingGrounds.GridLayout;
            HuntingGrounds.GridLayout = Env("CHP_GRID", "0") == "1"; // 1 = the old grid layout (baseline)
            _vSyncBefore = QualitySettings.vSyncCount;
            _frameRateBefore = Application.targetFrameRate;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            QualitySettings.vSyncCount = _vSyncBefore;
            Application.targetFrameRate = _frameRateBefore;
            GameSettings.AutoCombatMode = _modeBefore;
            GameSettings.AutoPotion = _potionBefore;
            GameSettings.AutoPotionHpPercent = _potionHpBefore;
            GameSettings.AutoChaseRange = _chaseBefore;
            CombatService.Random = _randomBefore;
            HuntingGrounds.GridLayout = _gridBefore;
            Clear();
        }

        private void Clear()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        [UnityTest, Timeout(14_400_000)]
        public IEnumerator HuntPace_EveryClass_AutoCombat()
        {
            GameSettings.AutoCombatMode = AutoCombatMode.Full;
            GameSettings.AutoPotion = true;
            GameSettings.AutoPotionHpPercent = GameSettings.AutoPotionHpDefault;
            GameSettings.AutoChaseRange = int.Parse(Env("CHP_CHASE", GameSettings.AutoChaseRangeDefault.ToString())); // 추적 범위
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = Step;

            var levels = ParseLevels(Env("CHP_LEVELS", "1-90"));
            float seconds = float.Parse(Env("CHP_SECONDS", "240"), CultureInfo.InvariantCulture); // 기본값 = 1단계 측정값
            float warmup = float.Parse(Env("CHP_WARMUP", "60"), CultureInfo.InvariantCulture);
            int seeds = int.Parse(Env("CHP_SEEDS", "1"));
            string output = Env("CHP_OUT", "Logs/class-hunt-pace.csv");

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, "level,class,seed,monster,seconds,kills,uncredited,offSpotKills,exp,expPerHour," +
                                      "combatS,approachS,travelS,respawnWaitS,outOfRangeIdleS,restS,deadS,deaths,potions,skillCasts,minMpPct\n");

            // Level first, so an interrupted run still compares all classes on the finished levels.
            foreach (int level in levels)
            {
                for (int seed = 0; seed < seeds; seed++)
                foreach (var cls in DefaultContent.AllClasses.ToArray())
                {
                    var t = new Tally();
                    var wall = System.Diagnostics.Stopwatch.StartNew();
                    yield return Hunt(cls, level, seed, warmup, seconds, t);
                    var data = GearBalance.SpotMonster(level);
                    File.AppendAllText(output, string.Format(CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4:0},{5},{6},{7},{8},{9:0},{10:0.0},{11:0.0},{12:0.0},{13:0.0},{14:0.0},{15:0.0},{16:0.0},{17},{18},{19},{20:0}\n",
                        level, cls, seed, data.DisplayName, t.Seconds, t.Kills, t.UncreditedDeaths, t.OffSpotKills, t.Exp,
                        t.Exp * 3600.0 / t.Seconds, t.Combat, t.Approach, t.Travel, t.RespawnWait, t.OutOfRangeIdle, t.Rest, t.Dead,
                        t.Deaths, t.Potions, t.Casts, t.MinMp * 100f));
                    Debug.Log($"[HuntPace] Lv.{level} {cls} seed {seed}: {t.Kills} kills, {wall.Elapsed.TotalSeconds:0.0}s wall");
                }
            }
        }

        private IEnumerator Hunt(ClassId cls, int level, int seed, float warmup, float seconds, Tally t)
        {
            Vector3 center = HuntingGrounds.PositionOf(level);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = center;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            CombatService.Random = new SystemRandomSource(level * 100 + seed);
            UnityEngine.Random.InitState(level * 100 + seed);

            var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            boot.MonsterCount = 0;
            boot.StartingClass = cls;
            boot.FieldSpecies = DefaultContent.CreateFieldSpecies();
            boot.MonstersPerSpot = MonstersPerSpot;
            boot.UseMana = true;
            boot.SkillGlobalCooldown = GlobalCooldown;
            yield return null;

            var player = PrototypeBootstrap.Player;
            var progression = player.GetComponent<PlayerProgression>();
            while (progression.Level < level) progression.GainExp(LevelCurve.ExpToNext(progression.Level));
            progression.EarnsExp = false; // the level stays fixed; EXP is tallied below with the game's formula
            Wear(boot.Bag, progression, cls, level);
            player.Teleport(center);
            player.SpawnPoint = center;
            yield return null;
            var self = player.Self;
            for (int stage = 1; stage <= CharacterProgress.AwakeningForLevel(level); stage++)
                Assert.IsTrue(progression.Awaken(stage), $"awaken {stage}"); // 측정 조건: Lv.30+ 1차 · Lv.50+ 2차
            self.HealToFull();
            var caster = player.GetComponent<SkillCaster>();
            caster.RefillMana();
            var spot = boot.SpotSpawners[level - 1];

            bool measuring = false;
            Action<Combatant, Combatant> onDied = (victim, killer) =>
            {
                if (!measuring || victim == null || victim.Data == null || victim.Team != Team.Monster) return;
                if (killer != self)
                {
                    t.UncreditedDeaths++;
                    return;
                }
                t.Kills++;
                if (CombatantRegistry.FlatDistance(victim.transform.position, center) > HuntingGrounds.OffSpotDistance(level)) t.OffSpotKills++;
                int exp = ExpReward.Scale(victim.Data.ExpReward, victim.Data.Level, level);
                t.Exp += (long)Math.Round(exp * (1.0 + Mathf.Max(0f, self.Stats.ExpGain)), MidpointRounding.AwayFromZero);
            };
            Action onSelfDied = () => { if (measuring) t.Deaths++; };
            Action<int> onCast = _ => { if (measuring) t.Casts++; };
            Combatant.AnyDied += onDied;
            self.Died += onSelfDied;
            caster.SkillCast += onCast;

            float start = Time.time;
            while (Time.time - start < warmup + seconds)
            {
                if (boot.Bag.CountOf(ConsumableCatalog.HpPotion) < 100)
                    boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, ConsumableStack.MaxStack - boot.Bag.CountOf(ConsumableCatalog.HpPotion));
                int potions = boot.Bag.CountOf(ConsumableCatalog.HpPotion);
                Vector3 from = player.transform.position;
                measuring = Time.time - start >= warmup;
                yield return null;
                if (!measuring) continue;

                float dt = Time.deltaTime;
                t.Seconds += dt;
                t.Potions += Mathf.Max(0, potions - boot.Bag.CountOf(ConsumableCatalog.HpPotion));
                t.MinMp = Mathf.Min(t.MinMp, caster.Mana / caster.MaxMana);
                var target = player.CurrentTarget;
                bool moved = CombatantRegistry.FlatDistance(from, player.transform.position) > 0.01f;
                if (self.IsDead) t.Dead += dt;
                else if (player.IsResting) t.Rest += dt;
                else if (target != null && !target.IsDead)
                {
                    if (moved && CombatantRegistry.FlatDistance(player.transform.position, target.transform.position) > self.Stats.AttackRange)
                        t.Approach += dt;
                    else t.Combat += dt;
                }
                else if (moved) t.Travel += dt;
                else if (spot.Units.All(u => u.unit.IsDead)) t.RespawnWait += dt;
                else t.OutOfRangeIdle += dt; // monsters are alive, but none within the 추적 범위
            }

            Combatant.AnyDied -= onDied;
            self.Died -= onSelfDied;
            caster.SkillCast -= onCast;
            Assert.AreEqual(level, progression.Level, "level changed during measurement");
            Clear();
            yield return null;
        }

        /// <summary>Unity command-line option "name=value" (e.g. CHP_LEVELS=1,60).</summary>
        private static string Env(string name, string fallback)
        {
            var arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal));
            return arg == null ? fallback : arg.Substring(name.Length + 1);
        }

        private static List<int> ParseLevels(string spec)
        {
            var levels = new List<int>();
            foreach (var part in spec.Split(','))
            {
                var range = part.Split('-');
                int from = int.Parse(range[0]), to = int.Parse(range[range.Length - 1]);
                for (int l = from; l <= to; l++) levels.Add(l);
            }
            return levels;
        }

        private static void Wear(Inventory bag, PlayerProgression progression, ClassId cls, int level)
        {
            bag.Items.Clear();
            var loadout = GearBalance.FieldLoadout(cls, level, _ => ItemGrade.Rare, level, Enhance);
            for (int s = 0; s < loadout.Slots.Length; s++)
            {
                var item = loadout.Slots[s];
                if (item == null) continue;
                bag.TryAdd(item);
                Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(bag, item.Uid, level, (EquipSlot)s),
                    $"equip {cls} Lv.{level} slot {(EquipSlot)s}");
            }
            bag.Items.Clear();
        }
    }
}
