using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>각성 · 스킬 확장 ②: new skill shapes, statuses and effects (runtime-made skills, no class asset involved).</summary>
    public class AwakeningSkillTests
    {
        /// <summary>Never misses, never crits.</summary>
        private sealed class NoLuck : IRandomSource
        {
            public float NextFloat() => 0.999999f;
        }

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private AutoCombatMode _modeBefore;
        private int _chaseBefore;
        private IRandomSource _randomBefore;
        private readonly List<Object> _made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _modeBefore = GameSettings.AutoCombatMode;
            _chaseBefore = GameSettings.AutoChaseRange;
            _randomBefore = CombatService.Random;
            GameSettings.AutoCombatMode = AutoCombatMode.Off; // the player stays still unless a test turns auto on
            CombatService.Random = new NoLuck();
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            RaidHazard.SetArena(Vector3.zero, -1f);
            GameSettings.AutoCombatMode = _modeBefore;
            GameSettings.AutoChaseRange = _chaseBefore;
            CombatService.Random = _randomBefore;
            foreach (var o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot(ClassId cls = ClassId.Tracker)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null;
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static SkillCaster Caster => Player.GetComponent<SkillCaster>();
        private static Vector3 P => Player.transform.position;

        private SkillData Make(SkillShape shape, float mult = 1f, float range = 8f, float radius = 2f, float cooldown = 1f)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.Id = $"test_{shape}_{_made.Count}";
            s.DisplayName = shape.ToString();
            s.Shape = shape;
            s.DamageMultiplier = mult;
            s.Range = range;
            s.Radius = radius;
            s.Cooldown = cooldown;
            _made.Add(s);
            return s;
        }

        private static void Equip(params SkillData[] skills) => Caster.SetSkills(skills);

        private Combatant Monster(Vector3 offset, float health = 1000000f)
        {
            var m = _boot.Spawner.SpawnAt(P + offset);
            m.GetComponent<MonsterController>().enabled = false;
            var stats = m.Stats;
            stats.MaxHealth = health;
            m.SetStats(stats);
            return m;
        }

        /// <summary>Counts non-miss hits on a combatant from now on.</summary>
        private sealed class HitCounter
        {
            public int Hits;
            public readonly List<(float time, int amount)> Log = new List<(float, int)>();

            public HitCounter(Combatant c)
            {
                c.Damaged += (r, _) =>
                {
                    if (r.IsMiss || r.Amount <= 0) return;
                    Hits++;
                    Log.Add((Time.time, r.Amount));
                };
            }
        }

        private static float Flat(Vector3 a, Vector3 b) => CombatantRegistry.FlatDistance(a, b);

        // ---------- 연속 돌진 ----------

        [UnityTest]
        public IEnumerator ChainDash_DashesThreeTimes_EachTurningToTheNearestEnemy()
        {
            yield return Boot();
            var dash = Make(SkillShape.ChainDash, 2f, range: 4f, radius: 1.5f);
            dash.Count = 3;
            Equip(dash);
            var first = Monster(new Vector3(0f, 0f, 4.5f), health: 1f);       // north: dash 1
            var second = Monster(new Vector3(4.5f, 0f, 3.5f), health: 1f);    // east of where dash 1 ends: dash 2
            var third = Monster(new Vector3(4.5f, 0f, -1.5f));                // south of where dash 2 ends: dash 3
            var thirdHits = new HitCounter(third);
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            yield return new WaitForSeconds(1.2f);

            Assert.IsTrue(first.IsDead, "dash 1 reached the north monster");
            Assert.IsTrue(second.IsDead, "dash 2 turned east");
            Assert.AreEqual(1, thirdHits.Hits, "dash 3 turned south and hit once");
            Assert.Greater(Flat(start, P), 1f, "the caster ended up elsewhere");
        }

        // ---------- 다단 낙하 ----------

        [UnityTest]
        public IEnumerator MultiFall_HitsFourTimesOverDuration_OnAPointFixedAtCast()
        {
            yield return Boot();
            var fall = Make(SkillShape.MultiFall, 1f, range: 8f, radius: 2f);
            fall.Count = 4;
            fall.Duration = 2f;
            Equip(fall);
            var stayer = Monster(new Vector3(0f, 0f, 5f));
            var leaver = Monster(new Vector3(1f, 0f, 5f));
            var stayerHits = new HitCounter(stayer);
            var leaverHits = new HitCounter(leaver);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(1, stayerHits.Hits, "first hit lands at once");
            SkillMovement.Place(leaver.GetComponent<CharacterController>(), P + new Vector3(15f, 0f, 5f)); // walks away from the fixed circle
            yield return new WaitForSeconds(0.3f);
            Assert.Less(stayerHits.Hits, 3, "the rest are spread out, not instant");
            yield return new WaitForSeconds(2.2f);

            Assert.AreEqual(4, stayerHits.Hits, "4 hits in all");
            Assert.AreEqual(1, leaverHits.Hits, "the point stays where it was cast");
            float span = stayerHits.Log[3].time - stayerHits.Log[0].time;
            Assert.AreEqual(2f, span, 0.25f, "first to last = Duration");
        }

        // ---------- 순간이동 ----------

        private SkillData BlinkSkill()
        {
            var blink = Make(SkillShape.Blink, 0.15f, range: 4f, radius: 0f);
            blink.MoveDistance = 6f;
            blink.Duration = 4f;
            return blink;
        }

        [UnityTest]
        public IEnumerator Blink_JumpsAwayFromTheNearEnemy_AndShieldsFifteenPercent()
        {
            yield return Boot();
            Equip(BlinkSkill());
            Monster(new Vector3(0f, 0f, 2f));
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.AreEqual(6f, Flat(start, P), 0.3f, "6 m at once");
            Assert.Less(P.z, start.z - 5.5f, "away from the enemy (north), i.e. south");
            Assert.AreEqual(Player.Self.Stats.MaxHealth * 0.15f, Player.Self.ShieldAmount, 1f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_NeverCrossesAWall()
        {
            yield return Boot();
            Equip(BlinkSkill());
            Monster(new Vector3(0f, 0f, 2f));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = P + new Vector3(0f, 1.5f, -3f);
            wall.transform.localScale = new Vector3(12f, 3f, 0.5f);
            _made.Add(wall);
            Physics.SyncTransforms(); // the cast below must see the wall where it now stands
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.Less(Flat(start, P), 3f, "stops in front of the wall (3 m away)");
            Assert.Greater(P.z, start.z - 3f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_NeverLeavesTheRaidArena()
        {
            yield return Boot();
            Equip(BlinkSkill());
            Monster(new Vector3(0f, 0f, 2f));
            RaidHazard.SetArena(P, 4.5f);
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.LessOrEqual(Flat(start, P), 4.5f - 0.6f + 0.01f, "inside the wall");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_WithNoRoom_FailsWithoutCooldown()
        {
            yield return Boot();
            Equip(BlinkSkill());
            Monster(new Vector3(0f, 0f, 2f));
            RaidHazard.SetArena(P, 1.2f); // nowhere to go
            Vector3 start = P;

            Assert.AreEqual(CastResult.Unavailable, Caster.TryCast(0));
            Assert.AreEqual(0f, Caster.CooldownFraction(0), 1e-4);
            Assert.AreEqual(0f, Flat(start, P), 0.01f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_WithoutAnEnemy_GoesWhereTheCharacterFaces()
        {
            yield return Boot();
            Equip(BlinkSkill());
            Player.Self.Facing = Vector3.right;
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.AreEqual(6f, P.x - start.x, 0.3f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Blink_AutoCombat_EscapesAdjacentEnemy_ButStaysInsideTheHuntingRange()
        {
            yield return Boot();
            GameSettings.AutoChaseRange = 1; // effective range = attack range + 3
            Equip(BlinkSkill());
            var monster = Monster(new Vector3(0f, 0f, 1.2f));
            GameSettings.AutoCombatMode = AutoCombatMode.Full;

            float until = Time.time + 3f;
            while (Player.Self.ShieldAmount <= 0f && Time.time < until) yield return null;

            Assert.Greater(Player.Self.ShieldAmount, 0f, "자동 전투 cast 순간이동 with the enemy in the face");
            Assert.IsTrue(Player.AutoAnchor.HasValue);
            Assert.LessOrEqual(Flat(Player.AutoAnchor.Value, P), Player.EffectiveChaseRange + 0.05f, "never beyond 사냥 기준점 range");
            Assert.Greater(Flat(monster.transform.position, P), 2.5f, "and it did get away");
        }

        [UnityTest]
        public IEnumerator Blink_IsOnlyUsefulWithAnEnemyClose_AndRoomToRetreat()
        {
            yield return Boot();
            Equip(BlinkSkill()); // Range 4 = 자동 사용 trigger distance
            var near = Monster(new Vector3(0f, 0f, 2f));
            var far = Monster(new Vector3(0f, 0f, 9f));
            Assert.IsTrue(Caster.IsUsefulAgainst(0, near));
            Assert.IsFalse(Caster.IsUsefulAgainst(0, far));
            Assert.IsFalse(Caster.IsUsefulAgainst(0, null));
            RaidHazard.SetArena(P, 1.2f);
            Assert.IsFalse(Caster.IsUsefulAgainst(0, near), "boxed in");
            yield return null;
        }

        // ---------- 연쇄 ----------

        [UnityTest]
        public IEnumerator Chain_HitsTheTargetAndTwoMore_OneHitEach()
        {
            yield return Boot();
            var chain = Make(SkillShape.Chain, 1.6f, range: 6f, radius: 4f);
            chain.Count = 2;
            Equip(chain);
            var a = Monster(new Vector3(3f, 0f, 0f));
            var b = Monster(new Vector3(3f, 0f, 3f));
            var c = Monster(new Vector3(3f, 0f, 6f));
            var d = Monster(new Vector3(3f, 0f, 11f)); // beyond the last jump
            var hits = new[] { new HitCounter(a), new HitCounter(b), new HitCounter(c), new HitCounter(d) };

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.AreEqual(1, hits[0].Hits);
            Assert.AreEqual(1, hits[1].Hits);
            Assert.AreEqual(1, hits[2].Hits);
            Assert.AreEqual(0, hits[3].Hits, "only target + 2");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Chain_WithNobodyInRange_FailsWithoutCooldown()
        {
            yield return Boot();
            var chain = Make(SkillShape.Chain, 1.6f, range: 6f, radius: 4f);
            Equip(chain);
            Monster(new Vector3(0f, 0f, 14f));
            Assert.AreEqual(CastResult.NoTarget, Caster.TryCast(0));
            Assert.AreEqual(0f, Caster.CooldownFraction(0), 1e-4);
            yield return null;
        }

        // ---------- 밀쳐내기 ----------

        private SkillData PushSkill(float distance = 3f)
        {
            var s = Make(SkillShape.Circle, 0.1f, radius: 5f);
            s.Status = StatusKind.Knockback;
            s.StatusMagnitude = distance;
            return s;
        }

        [UnityTest]
        public IEnumerator Knockback_PushesThreeMetresAwayFromTheCaster()
        {
            yield return Boot();
            Equip(PushSkill());
            var monster = Monster(new Vector3(2f, 0f, 0f));
            Vector3 from = monster.transform.position;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(3f, Flat(from, monster.transform.position), 0.3f);
            Assert.Greater(monster.transform.position.x, from.x + 2.5f, "away from the caster");
        }

        [UnityTest]
        public IEnumerator Knockback_StopsAtAWall()
        {
            yield return Boot();
            Equip(PushSkill());
            var monster = Monster(new Vector3(2f, 0f, 0f));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = P + new Vector3(4f, 1.5f, 0f);
            wall.transform.localScale = new Vector3(0.5f, 3f, 12f);
            _made.Add(wall);
            Physics.SyncTransforms(); // the cast below must see the wall where it now stands
            Vector3 from = monster.transform.position;

            Caster.TryCast(0);
            yield return new WaitForSeconds(0.5f);

            Assert.Less(monster.transform.position.x, P.x + 4f - 0.25f, "never inside the wall");
            Assert.Less(Flat(from, monster.transform.position), 2f);
        }

        [UnityTest]
        public IEnumerator Knockback_NeverLeavesTheRaidArena()
        {
            yield return Boot();
            Equip(PushSkill());
            var monster = Monster(new Vector3(2f, 0f, 0f));
            RaidHazard.SetArena(P, 4f);

            Caster.TryCast(0);
            yield return new WaitForSeconds(0.5f);

            Assert.LessOrEqual(Flat(P, monster.transform.position), 4f - 0.6f + 0.3f);
        }

        [UnityTest]
        public IEnumerator Knockback_RaidBossIsImmune_AndStatusResistStopsIt()
        {
            yield return Boot();
            Equip(PushSkill());
            var boss = Monster(new Vector3(2f, 0f, 0f));
            boss.IsBoss = true;
            var resistant = Monster(new Vector3(0f, 0f, 2f));
            var stats = resistant.Stats;
            stats.StatusResist = 1f;
            resistant.SetStats(stats);
            var normal = Monster(new Vector3(-2f, 0f, 0f));
            Vector3 bossAt = boss.transform.position, resistAt = resistant.transform.position, normalAt = normal.transform.position;

            Caster.TryCast(0);
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(0f, Flat(bossAt, boss.transform.position), 0.05f, "보스 면역");
            Assert.AreEqual(0f, Flat(resistAt, resistant.transform.position), 0.05f, "상태이상 저항 applies");
            Assert.Greater(Flat(normalAt, normal.transform.position), 2.5f, "the others fly");
        }

        // ---------- 지연 재타격 ----------

        [UnityTest]
        public IEnumerator Echo_StrikesTheSameLineAgainHalfASecondLaterForThirtyPercent()
        {
            yield return Boot();
            var slash = Make(SkillShape.Line, 3f, range: 6f, radius: 1.5f);
            slash.EchoDelay = 0.5f;
            slash.EchoMultiplier = 0.3f;
            Equip(slash);
            var monster = Monster(new Vector3(3f, 0f, 0f));
            var hits = new HitCounter(monster);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(1, hits.Hits);
            yield return new WaitForSeconds(0.9f);

            Assert.AreEqual(2, hits.Hits);
            Assert.AreEqual(0.5f, hits.Log[1].time - hits.Log[0].time, 0.15f);
            Assert.AreEqual(0.3f, hits.Log[1].amount / (float)hits.Log[0].amount, 0.08f);
        }

        [UnityTest]
        public IEnumerator Echo_HitsWhatIsOnTheLineThen_NotWhoWasThereBefore()
        {
            yield return Boot();
            var slash = Make(SkillShape.Line, 3f, range: 6f, radius: 1.5f);
            slash.EchoDelay = 0.5f;
            slash.EchoMultiplier = 0.3f;
            Equip(slash);
            var leaver = Monster(new Vector3(3f, 0f, 0f));
            var late = Monster(new Vector3(3f, 0f, 9f));
            var leaverHits = new HitCounter(leaver);
            var lateHits = new HitCounter(late);

            Caster.TryCast(0);
            SkillMovement.Place(leaver.GetComponent<CharacterController>(), P + new Vector3(3f, 0f, 9f));
            SkillMovement.Place(late.GetComponent<CharacterController>(), P + new Vector3(3f, 0f, 0f));
            yield return new WaitForSeconds(0.8f);

            Assert.AreEqual(1, leaverHits.Hits, "left the line: only the first strike");
            Assert.AreEqual(1, lateHits.Hits, "stepped in: only the echo");
        }

        // ---------- 후방 돌진 ----------

        private SkillData RetreatShot()
        {
            var s = Make(SkillShape.BackDash, 1.2f, range: 8f, radius: 4f);
            s.MoveDistance = 5f;
            return s;
        }

        [UnityTest]
        public IEnumerator BackDash_ShootsThenRetreatsFiveMetres()
        {
            yield return Boot();
            Equip(RetreatShot());
            var monster = Monster(new Vector3(4f, 0f, 0f));
            var hits = new HitCounter(monster);
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(1, hits.Hits, "the shot");
            yield return new WaitForSeconds(0.6f);

            Assert.AreEqual(5f, Flat(start, P), 0.4f);
            Assert.Less(P.x, start.x - 4.5f, "backwards, away from the target");
        }

        [UnityTest]
        public IEnumerator BackDash_NeedsATarget()
        {
            yield return Boot();
            Equip(RetreatShot());
            Vector3 start = P;
            Assert.AreEqual(CastResult.NoTarget, Caster.TryCast(0));
            Assert.AreEqual(0f, Caster.CooldownFraction(0), 1e-4);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual(0f, Flat(start, P), 0.01f);
        }

        [UnityTest]
        public IEnumerator BackDash_StopsAtAWall_ButStillShoots()
        {
            yield return Boot();
            Equip(RetreatShot());
            var monster = Monster(new Vector3(4f, 0f, 0f));
            var hits = new HitCounter(monster);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = P + new Vector3(-2.5f, 1.5f, 0f);
            wall.transform.localScale = new Vector3(0.5f, 3f, 12f);
            _made.Add(wall);
            Physics.SyncTransforms(); // the cast below must see the wall where it now stands
            Vector3 start = P;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            yield return new WaitForSeconds(0.6f);

            Assert.AreEqual(1, hits.Hits);
            Assert.Less(Flat(start, P), 2.3f, "the wall stops the retreat");
            Assert.Greater(P.x, start.x - 2.3f);
        }

        // ---------- 단일 + 폭발 ----------

        [UnityTest]
        public IEnumerator SingleBlast_HitsTheTarget_AndEveryoneWithinTwoMetresOfIt()
        {
            yield return Boot();
            var arrow = Make(SkillShape.SingleBlast, 1f, range: 8f, radius: 2f);
            arrow.BonusMultiplier = 0.5f;
            Equip(arrow);
            var target = Monster(new Vector3(4f, 0f, 0f));
            var near = Monster(new Vector3(4f, 0f, 1.5f)); // 1.5 m from the target; the target is the closer to the player
            var far = Monster(new Vector3(4f, 0f, 5f));
            var targetHits = new HitCounter(target);
            var nearHits = new HitCounter(near);
            var farHits = new HitCounter(far);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));

            Assert.AreEqual(1, targetHits.Hits, "the arrow");
            Assert.AreEqual(1, nearHits.Hits, "the blast");
            Assert.AreEqual(0, farHits.Hits, "outside 2 m");
            Assert.AreEqual(0.5f, nearHits.Log[0].amount / (float)targetHits.Log[0].amount, 0.1f);
            yield return null;
        }

        // ---------- 자기 강화 ----------

        private SkillData BuffSkill(StatusKind kind, float duration, float magnitude)
        {
            var s = Make(SkillShape.SelfBuff, 0f, cooldown: 30f);
            s.Status = kind;
            s.StatusDuration = duration;
            s.StatusMagnitude = magnitude;
            return s;
        }

        [UnityTest]
        public IEnumerator SelfBuff_DamageDown_CutsIncomingDamageByTwentyPercent_ForEightSeconds()
        {
            yield return Boot();
            Equip(BuffSkill(StatusKind.DamageDown, 8f, 0.2f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(8f, Player.Self.Status.Remaining(StatusKind.DamageDown, Time.time), 0.1f);
            float before = Player.Self.Health;

            Player.Self.ReceiveDamage(new DamageResult(100, false), null);

            Assert.AreEqual(80f, before - Player.Self.Health, 0.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_DamageDown_DoesNotSoftenInstantDeath()
        {
            yield return Boot();
            Equip(BuffSkill(StatusKind.DamageDown, 8f, 0.2f));
            Caster.TryCast(0);
            var monster = Monster(new Vector3(2f, 0f, 0f));
            Player.Self.Execute(monster);
            Assert.IsTrue(Player.Self.IsDead);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_Reflect_ReturnsTwentyPercentOfTheDamageToTheAttacker()
        {
            yield return Boot();
            Equip(BuffSkill(StatusKind.Reflect, 6f, 0.2f));
            Caster.TryCast(0);
            Assert.AreEqual(6f, Player.Self.Status.Remaining(StatusKind.Reflect, Time.time), 0.1f);
            var attacker = Monster(new Vector3(2f, 0f, 0f));
            float playerBefore = Player.Self.Health, attackerBefore = attacker.Health;

            Player.Self.ReceiveDamage(new DamageResult(100, false), attacker);

            Assert.AreEqual(100f, playerBefore - Player.Self.Health, 0.5f);
            Assert.AreEqual(20f, attackerBefore - attacker.Health, 0.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_Reflect_BetweenTwoReflectors_DoesNotPingPong()
        {
            yield return Boot();
            var buff = BuffSkill(StatusKind.Reflect, 6f, 0.5f);
            Equip(buff);
            Caster.TryCast(0);
            var other = Monster(new Vector3(2f, 0f, 0f));
            other.Status.Apply(StatusKind.Reflect, Time.time, 6f, 0.5f);
            float playerBefore = Player.Self.Health, otherBefore = other.Health;

            Player.Self.ReceiveDamage(new DamageResult(100, false), other);

            Assert.AreEqual(100f, playerBefore - Player.Self.Health, 0.5f, "no reflection of the reflection");
            Assert.AreEqual(50f, otherBefore - other.Health, 0.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_AttackSpeed_ShortensTheBasicAttackInterval()
        {
            yield return Boot();
            float plain = CombatService.AttackInterval(Player.Self);
            Equip(BuffSkill(StatusKind.AttackSpeedUp, 10f, 0.2f));
            Caster.TryCast(0);
            Assert.AreEqual(plain / 1.2f, CombatService.AttackInterval(Player.Self), 1e-4);
            Assert.AreEqual(10f, Player.Self.Status.Remaining(StatusKind.AttackSpeedUp, Time.time), 0.1f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_CooldownDown_ShortensCooldownsStartedAfterIt()
        {
            yield return Boot();
            var probe = Make(SkillShape.Circle, 1f, cooldown: 10f);
            Equip(BuffSkill(StatusKind.CooldownDown, 10f, 0.3f), probe);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(30f, Caster.CooldownRemaining(0), 0.2f, "the buff skill's own cooldown is not shortened");
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(7f, Caster.CooldownRemaining(1), 0.2f, "10 s × (1 − 30%)");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_CritUp_AddsFifteenPercentCritChance()
        {
            yield return Boot();
            float plain = CombatService.EffectiveAttack(Player.Self, null).CritChance;
            Equip(BuffSkill(StatusKind.CritUp, 10f, 0.15f));
            Caster.TryCast(0);
            Assert.AreEqual(plain + 0.15f, CombatService.EffectiveAttack(Player.Self, null).CritChance, 1e-4);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_AffectsOnlyTheCaster()
        {
            yield return Boot();
            Equip(BuffSkill(StatusKind.DamageDown, 8f, 0.2f));
            var monster = Monster(new Vector3(2f, 0f, 0f));
            Caster.TryCast(0);
            Assert.IsFalse(monster.Status.Has(StatusKind.DamageDown, Time.time));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SelfBuff_AutoCombat_CastsOnceAnEnemyIsNear_AndNotWhileItRuns()
        {
            yield return Boot();
            Equip(BuffSkill(StatusKind.DamageDown, 8f, 0.2f));
            Monster(new Vector3(0f, 0f, 6f));
            Assert.IsTrue(Caster.IsUsefulAgainst(0, CombatantRegistry.FindNearestEnemy(Player.Self)));
            GameSettings.AutoCombatMode = AutoCombatMode.Full;
            Player.Self.Facing = Vector3.forward;

            float until = Time.time + 4f;
            while (!Player.Self.Status.Has(StatusKind.DamageDown, Time.time) && Time.time < until) yield return null;

            Assert.IsTrue(Player.Self.Status.Has(StatusKind.DamageDown, Time.time), "자동 사용 cast it");
            Assert.IsFalse(Caster.IsUsefulAgainst(0, CombatantRegistry.FindNearestEnemy(Player.Self)), "already running");
        }

        [UnityTest]
        public IEnumerator FollowingWell_StaysUnderItsCaster_ForItsDuration()
        {
            yield return Boot(ClassId.Wellkeeper);
            var well = Make(SkillShape.HealingWell, 0.1f, radius: 3f, cooldown: 20f);
            well.Duration = 12f;
            well.FollowOwner = true;
            var fixedWell = Make(SkillShape.HealingWell, 0.1f, radius: 3f, cooldown: 20f);
            fixedWell.Duration = 12f;
            Equip(well, fixedWell);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Player.Teleport(P + new Vector3(10f, 0f, 0f));
            yield return null;
            yield return null;

            var zones = Object.FindObjectsByType<HealingWellZone>(FindObjectsSortMode.None);
            Assert.AreEqual(2, zones.Length);
            int following = 0;
            foreach (var z in zones) if (Flat(z.transform.position, P) < 0.1f) following++;
            Assert.AreEqual(1, following, "one well came along, the other stayed");
        }

        // ---------- 부가 효과 ----------

        [UnityTest]
        public IEnumerator AllyHeal_CircleAndGroundCircle_RestoreAShareOfMaxHealth()
        {
            yield return Boot(ClassId.Wellkeeper);
            var wave = Make(SkillShape.Circle, 0.5f, radius: 5f);
            wave.AllyHealFraction = 0.15f;
            var tide = Make(SkillShape.GroundCircle, 0.5f, range: 5f, radius: 5f);
            tide.AllyHealFraction = 0.2f;
            Equip(wave, tide);
            Monster(new Vector3(2f, 0f, 0f));
            float max = Player.Self.Stats.MaxHealth;
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(max * 0.6f), false), null);
            float hurt = Player.Self.Health;

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(hurt + max * 0.15f, Player.Self.Health, 1.5f);
            float afterWave = Player.Self.Health;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(afterWave + max * 0.2f, Player.Self.Health, 1.5f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Taunt_PullsMonsters_ButNeverTauntsACharacter()
        {
            yield return Boot(ClassId.Bulwark);
            var roar = Make(SkillShape.Circle, 0.3f, radius: 6f);
            roar.Status = StatusKind.Taunt;
            roar.StatusDuration = 4f;
            Equip(roar);
            var monster = Monster(new Vector3(2f, 0f, 0f));
            var ally = new GameObject("Ally").AddComponent<Combatant>();
            ally.Initialize(null, Team.Player);
            ally.transform.position = P + new Vector3(0f, 0f, 2f);
            _made.Add(ally.gameObject);

            Caster.TryCast(0);
            Assert.IsTrue(monster.Status.Has(StatusKind.Taunt, Time.time));
            CombatService.ApplyStatus(roar, ally, Player.Self);
            Assert.IsFalse(ally.Status.Has(StatusKind.Taunt, Time.time), "도발 is PvE only");
            yield return null;
        }

        // ---------- 자동 사용 판단 ----------

        [UnityTest]
        public IEnumerator IsUsefulAgainst_CoversTheNewShapes()
        {
            yield return Boot();
            var dash = Make(SkillShape.ChainDash, 2f, range: 4f, radius: 1.5f);
            var fall = Make(SkillShape.MultiFall, 1f, range: 8f);
            var chain = Make(SkillShape.Chain, 1.6f, range: 6f, radius: 4f);
            var blast = Make(SkillShape.SingleBlast, 1f, range: 8f, radius: 2f);
            Equip(dash, fall, chain, blast);
            var near = Monster(new Vector3(0f, 0f, 3f));
            var far = Monster(new Vector3(0f, 0f, 20f));
            for (int i = 0; i < 4; i++) Assert.IsTrue(Caster.IsUsefulAgainst(i, near), $"slot {i} near");
            for (int i = 0; i < 4; i++) Assert.IsFalse(Caster.IsUsefulAgainst(i, far), $"slot {i} far");
            yield return null;
        }
    }
}
