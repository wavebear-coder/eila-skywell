using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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
    /// 4마리 사냥 판정 (Lv.1~90 전 직업): 같은 레벨 사냥터 몬스터 4마리가 한꺼번에 덤비는 전투를 실제 게임 코드로 치른다.
    /// 현재 레벨 고급 장비 +3, 자동 전투 AUTO(스킬 슬롯 순서), 자동 물약(HP 물약만, 설정 기본값). 판정: 쓰러지면 초과.
    /// 가정: 그 레벨까지의 스킬북 습득, 시작 시 HP·MP 가득 · 재사용 대기 없음, 물약 재고 충분, 버프 물약·펫·코스튬·동료 없음.
    /// 결과는 Logs/pack-survival.csv. Explicit: run with -testFilter PackSurvivalSimTests.
    /// </summary>
    [Explicit("pack survival simulation (several minutes)")]
    public class PackSurvivalSimTests
    {
        public const string OutputPath = "Logs/pack-survival.csv";

        private const int Pack = 4, Enhance = 3;
        private const int Seeds = 3;
        private const float Step = 0.05f; // fixed game time per frame
        private const float SpawnRadius = 3f, TimeLimit = 180f;

        private HashSet<GameObject> _preexisting;
        private AutoCombatMode _modeBefore;
        private bool _potionBefore;
        private int _potionHpBefore;
        private IRandomSource _randomBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _potionBefore = GameSettings.AutoPotion;
            _potionHpBefore = GameSettings.AutoPotionHpPercent;
            _randomBefore = CombatService.Random;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameSettings.AutoCombatMode = _modeBefore;
            GameSettings.AutoPotion = _potionBefore;
            GameSettings.AutoPotionHpPercent = _potionHpBefore;
            CombatService.Random = _randomBefore;
            Clear();
        }

        private void Clear()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        [UnityTest, Timeout(7_200_000)]
        public IEnumerator FourPack_EveryLevel_AutoCombat()
        {
            GameSettings.AutoCombatMode = AutoCombatMode.Full;
            GameSettings.AutoPotion = true;
            GameSettings.AutoPotionHpPercent = GameSettings.AutoPotionHpDefault;
            Time.captureDeltaTime = Step;

            var csv = new StringBuilder("level,class,seed,monster,died,killed,seconds,minHpPct,takenPct,potions,skillCasts\n");
            foreach (var cls in DefaultContent.AllClasses.ToArray())
            {
                for (int level = 1; level <= LevelCurve.MaxLevel; level++)
                for (int seed = 0; seed < Seeds; seed++)
                {
                    var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    ground.transform.localScale = new Vector3(5f, 1f, 5f);
                    CombatService.Random = new SystemRandomSource(level * 100 + seed);
                    Random.InitState(level * 100 + seed);
                    var boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
                    boot.MonsterCount = 0;
                    boot.StartingClass = cls;
                    boot.UseMana = true; // 게임 씬 값 (PrototypeSceneBuilder)
                    boot.SkillGlobalCooldown = 0.4f;
                    yield return null;

                    var player = PrototypeBootstrap.Player;
                    var progression = player.GetComponent<PlayerProgression>();
                    while (progression.Level < level) progression.GainExp(LevelCurve.ExpToNext(progression.Level));
                    Wear(boot.Bag, progression, cls, level);
                    for (int stage = 1; stage <= CharacterProgress.AwakeningForLevel(level); stage++)
                        Assert.IsTrue(progression.Awaken(stage), $"awaken {stage}"); // 측정 조건: Lv.30+ 1차 · Lv.50+ 2차
                    boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, ConsumableStack.MaxStack - boot.Bag.CountOf(ConsumableCatalog.HpPotion));
                    yield return null;
                    var self = player.Self;
                    self.HealToFull();
                    var caster = player.GetComponent<SkillCaster>();
                    caster.RefillMana();

                    var data = GearBalance.SpotMonster(level);
                    var spawner = new GameObject("Pack").AddComponent<MonsterSpawner>();
                    spawner.Monster = data;
                    spawner.Count = 0;
                    spawner.Passive = false;
                    spawner.RespawnDelay = 100000f;
                    var pack = new List<Combatant>();
                    for (int i = 0; i < Pack; i++)
                    {
                        float angle = i * Mathf.PI * 2f / Pack;
                        var at = player.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * SpawnRadius;
                        pack.Add(spawner.SpawnAt(at));
                    }

                    float taken = 0f, minHp = 1f;
                    int casts = 0;
                    bool died = false;
                    System.Action<DamageResult, Combatant> onDamaged = (r, _) =>
                    {
                        taken += r.Amount;
                        minHp = Mathf.Min(minHp, self.HealthFraction);
                    };
                    System.Action<int> onCast = _ => casts++;
                    self.Damaged += onDamaged;
                    caster.SkillCast += onCast;
                    int potionsBefore = boot.Bag.CountOf(ConsumableCatalog.HpPotion);
                    float start = Time.time;
                    while (Time.time - start < TimeLimit)
                    {
                        if (self.IsDead) { died = true; break; }
                        if (pack.All(m => m.IsDead)) break;
                        yield return null;
                    }
                    self.Damaged -= onDamaged;
                    caster.SkillCast -= onCast;

                    csv.AppendLine($"{level},{cls},{seed},{data.DisplayName},{(died ? 1 : 0)},{pack.Count(m => m.IsDead)},{Time.time - start:0.0}," +
                                   $"{(died ? 0f : minHp * 100f):0},{taken / self.Stats.MaxHealth * 100f:0}," +
                                   $"{potionsBefore - boot.Bag.CountOf(ConsumableCatalog.HpPotion)},{casts}");
                    Clear();
                    yield return null;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
                File.WriteAllText(OutputPath, csv.ToString());
                Debug.Log($"[PackSim] {cls} done");
            }

            // Criterion: nobody dies. Rows are level,class,seed,monster,died,...
            var deaths = csv.ToString().Split('\n').Skip(1).Select(row => row.Split(','))
                .Where(c => c.Length > 4 && c[4] == "1").Select(c => $"Lv.{c[0]} {c[1]} seed {c[2]}").ToList();
            Assert.AreEqual(0, deaths.Count, "died: " + string.Join("; ", deaths));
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
