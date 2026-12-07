using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
    /// PvP 1:1 측정: 서로 다른 직업 10쌍을 같은 레벨 · 고급 +3 으로 맞붙인다. 두 쪽 모두 게임의 PlayerController
    /// (맞서기 → AUTO 스킬 · 평타)와 자동 물약을 쓰고, 판정은 게임 코드(PvpRules 포함) 그대로다. 판정 없음(측정만).
    /// 시작 위치(서 · 동)와 생성 순서(갱신 순서 = 선공)는 판마다 4가지 조합을 돌아가며 쓴다.
    /// 명령줄: PVP_LEVELS(기본 "30,60,90"), PVP_GAMES(쌍 · 레벨당, 기본 40), PVP_OUT(원자료 CSV; 같은 이름 .md 에 표),
    /// PVP_POTIONS(한 판 · 한쪽의 물약 상한, 기본 -1 = 무제한, 0 = 물약 없음). PVP_GAMES 는 4의 배수.
    /// </summary>
    [Explicit("class pvp 1:1 measurement (long)")]
    public class ClassPvpSimTests
    {
        private const float Step = 0.05f;
        private const float TimeLimit = 180f, StartDistance = 10f;
        private const int Enhance = 3;
        private const float GlobalCooldown = 0.4f; // PrototypeSceneBuilder value

        private HashSet<GameObject> _preexisting;
        private AutoCombatMode _modeBefore;
        private bool _potionBefore;
        private int _potionHpBefore, _vSyncBefore, _frameRateBefore;
        private IRandomSource _randomBefore;
        private int _potionCap = -1;

        private sealed class Side
        {
            public ClassId Class;
            public PlayerController Player;
            public SkillCaster Caster;
            public readonly Inventory Bag = new Inventory();
            public int Potions, Casts;
            public float NextPotion;
        }

        private sealed class Game
        {
            public int Level, Index;
            public ClassId A, B;
            public bool AFirst, AWest;
            public string Winner = "draw"; // "A" / "B" / "draw"
            public float Seconds, HpA, HpB;
            public int PotionsA, PotionsB, CastsA, CastsB;
        }

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _potionBefore = GameSettings.AutoPotion;
            _potionHpBefore = GameSettings.AutoPotionHpPercent;
            _randomBefore = CombatService.Random;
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
            CombatService.Random = _randomBefore;
            Clear();
        }

        private void Clear()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        [UnityTest, Timeout(14_400_000)]
        public IEnumerator Pvp_EveryPair_OneOnOne()
        {
            GameSettings.AutoCombatMode = AutoCombatMode.Full;
            GameSettings.AutoPotion = true;
            GameSettings.AutoPotionHpPercent = GameSettings.AutoPotionHpDefault; // 40%
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = Step;

            var levels = Env("PVP_LEVELS", "30,60,90").Split(',').Select(int.Parse).ToList();
            int games = int.Parse(Env("PVP_GAMES", "40"));
            Assert.IsTrue(games > 0 && games % 4 == 0, "PVP_GAMES must be a multiple of 4 (선공 · 위치 조합)");
            _potionCap = int.Parse(Env("PVP_POTIONS", "-1"));
            string output = Env("PVP_OUT", "Logs/class-pvp.csv");
            var classes = DefaultContent.AllClasses.ToArray();

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
            File.WriteAllText(output, "level,a,b,game,aFirst,aWest,winner,seconds,hpA,hpB,potionsA,potionsB,castsA,castsB\n");

            var all = new List<Game>();
            foreach (int level in levels)
            {
                int pair = 0;
                for (int i = 0; i < classes.Length; i++)
                for (int j = i + 1; j < classes.Length; j++, pair++)
                {
                    var wall = System.Diagnostics.Stopwatch.StartNew();
                    for (int n = 0; n < games; n++)
                    {
                        var g = new Game
                        {
                            Level = level, Index = n, A = classes[i], B = classes[j],
                            AFirst = n % 2 == 0, AWest = n / 2 % 2 == 0,
                        };
                        yield return Fight(g, level * 10000 + pair * 100 + n);
                        all.Add(g);
                        File.AppendAllText(output, string.Format(CultureInfo.InvariantCulture,
                            "{0},{1},{2},{3},{4},{5},{6},{7:0.00},{8:0},{9:0},{10},{11},{12},{13}\n",
                            g.Level, g.A, g.B, g.Index, g.AFirst ? 1 : 0, g.AWest ? 1 : 0, g.Winner, g.Seconds, g.HpA * 100f, g.HpB * 100f,
                            g.PotionsA, g.PotionsB, g.CastsA, g.CastsB));
                    }
                    Debug.Log($"[Pvp] Lv.{level} {classes[i]} vs {classes[j]}: {wall.Elapsed.TotalSeconds:0.0}s wall");
                    File.WriteAllText(Path.ChangeExtension(output, ".md"), Summary(all, _potionCap));
                }
            }
        }

        private static Side Spawn(ClassId cls, int level, Team team, Vector3 position)
        {
            var side = new Side { Class = cls };
            var data = DefaultContent.CreateClass(cls);
            var unit = CharacterFactory.Create(data.Body, team, position, team.ToString());
            var progression = unit.gameObject.AddComponent<PlayerProgression>();
            progression.EarnsExp = false;
            progression.Setup(data, new CharacterProgress { Level = level, Awakening = CharacterProgress.AwakeningForLevel(level) },
                GearBalance.FieldLoadout(cls, level, _ => ItemGrade.Rare, level, Enhance));
            side.Player = unit.gameObject.AddComponent<PlayerController>();
            side.Player.Configure(data);
            side.Player.SpawnPoint = position;
            side.Caster = unit.gameObject.AddComponent<SkillCaster>();
            side.Caster.ReadKeyboard = false;
            side.Caster.Mechanic = data.Mechanic;
            side.Caster.SetSkills(data.Skills);
            side.Caster.UsesMana = true;
            side.Caster.GlobalCooldown = GlobalCooldown;
            side.Caster.SkillCast += _ => side.Casts++;
            return side;
        }

        private IEnumerator Fight(Game g, int seed)
        {
            Vector3 center = HuntingGrounds.PositionOf(60); // PvP 구역
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.position = center;
            ground.transform.localScale = new Vector3(20f, 1f, 20f);
            CombatService.Random = new SystemRandomSource(seed);
            UnityEngine.Random.InitState(seed);

            Vector3 west = center + Vector3.left * (StartDistance * 0.5f), east = center + Vector3.right * (StartDistance * 0.5f);
            Vector3 posA = g.AWest ? west : east, posB = g.AWest ? east : west;
            // Creation order is the update order (선공). The team follows the position so neither is tied to a class.
            Team teamA = g.AWest ? Team.Player : Team.Rival, teamB = g.AWest ? Team.Rival : Team.Player;
            Side a, b;
            if (g.AFirst)
            {
                a = Spawn(g.A, g.Level, teamA, posA);
                b = Spawn(g.B, g.Level, teamB, posB);
            }
            else
            {
                b = Spawn(g.B, g.Level, teamB, posB);
                a = Spawn(g.A, g.Level, teamA, posA);
            }
            yield return null;

            var sides = g.AFirst ? new[] { a, b } : new[] { b, a };
            foreach (var s in sides)
            {
                s.Player.Self.HealToFull();
                s.Caster.RefillMana();
            }
            bool over = false;
            a.Player.Self.Died += () => { if (!over) { over = true; g.Winner = "B"; } };
            b.Player.Self.Died += () => { if (!over) { over = true; g.Winner = "A"; } };
            foreach (var s in sides)
                Assert.IsTrue(s.Player.Engage((s == a ? b : a).Player.Self), $"engage {g.A} vs {g.B}");

            float start = Time.time;
            while (!over && Time.time - start < TimeLimit)
            {
                foreach (var s in sides)
                {
                    int stock = s.Bag.CountOf(ConsumableCatalog.HpPotion);
                    if (stock < 100) s.Bag.AddConsumable(ConsumableCatalog.HpPotion, ConsumableStack.MaxStack - stock);
                    if (Time.time < s.NextPotion || (_potionCap >= 0 && s.Potions >= _potionCap)) continue;
                    s.NextPotion = Time.time + 0.2f; // PrototypeBootstrap's auto potion tick
                    if (ConsumableService.TickAuto(s.Player, s.Bag) != null) s.Potions++;
                }
                yield return null;
            }

            g.Seconds = Mathf.Min(TimeLimit, Time.time - start);
            g.HpA = a.Player.Self.HealthFraction;
            g.HpB = b.Player.Self.HealthFraction;
            g.PotionsA = a.Potions;
            g.PotionsB = b.Potions;
            g.CastsA = a.Casts;
            g.CastsB = b.Casts;
            over = true;
            Clear();
            yield return null;
        }

        private static string Summary(List<Game> games, int potionCap)
        {
            var sb = new StringBuilder($"물약 조건: {(potionCap < 0 ? "무제한" : "한 판 " + potionCap + "개")}\n\n");
            sb.Append("## 레벨별 직업 쌍 승률 (▲ = 한쪽 70% 이상, 승률은 무승부 포함 전체 판 대비)\n\n");
            sb.AppendLine("| Lv | A | B | 판 | A 승 | B 승 | 무승부 | 평균 전투(초) | A 선생성 시 A 승 | B 선생성 시 A 승 | A 서쪽 시 A 승 | A 동쪽 시 A 승 | 쏠림 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
            foreach (var m in games.GroupBy(g => (g.Level, g.A, g.B)))
            {
                int n = m.Count(), aw = m.Count(g => g.Winner == "A"), bw = m.Count(g => g.Winner == "B");
                string Rate(IEnumerable<Game> set) => set.Any() ? $"{set.Count(g => g.Winner == "A") * 100.0 / set.Count():0}%" : "-";
                string skew = aw >= n * 0.7 ? $"▲ {m.Key.A}" : bw >= n * 0.7 ? $"▲ {m.Key.B}" : "";
                sb.AppendLine($"| {m.Key.Level} | {m.Key.A} | {m.Key.B} | {n} | {aw * 100.0 / n:0}% | {bw * 100.0 / n:0}% | {n - aw - bw} | " +
                              $"{m.Average(g => g.Seconds):0.0} | {Rate(m.Where(g => g.AFirst))} | {Rate(m.Where(g => !g.AFirst))} | {Rate(m.Where(g => g.AWest))} | {Rate(m.Where(g => !g.AWest))} | {skew} |");
            }

            sb.AppendLine("\n## 직업별 합계 (상대 4직업 전체)\n");
            sb.AppendLine("| Lv | 직업 | 승률 | 패율 | 무승부 | 평균 물약 | 평균 시전 |\n|---|---|---|---|---|---|---|");
            foreach (var level in games.Select(g => g.Level).Distinct())
            foreach (var c in DefaultContent.AllClasses)
            {
                var mine = games.Where(g => g.Level == level && (g.A == c || g.B == c)).ToList();
                if (mine.Count == 0) continue;
                int win = mine.Count(g => g.Winner == (g.A == c ? "A" : "B"));
                int draw = mine.Count(g => g.Winner == "draw");
                sb.AppendLine($"| {level} | {c} | {win * 100.0 / mine.Count:0}% | {(mine.Count - win - draw) * 100.0 / mine.Count:0}% | {draw} | " +
                              $"{mine.Average(g => g.A == c ? g.PotionsA : g.PotionsB):0.0} | {mine.Average(g => g.A == c ? g.CastsA : g.CastsB):0.0} |");
            }
            return sb.ToString();
        }

        /// <summary>Unity command-line option "name=value".</summary>
        private static string Env(string name, string fallback)
        {
            var arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal));
            return arg == null ? fallback : arg.Substring(name.Length + 1);
        }
    }
}
