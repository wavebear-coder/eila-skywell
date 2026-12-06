using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    public class ClassGrowthTests
    {
        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private bool _autoCombatBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _autoCombatBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false; // keep the player still so tests control every action
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(5f, 1f, 5f);
        }

        [TearDown]
        public void TearDown()
        {
            GameSettings.AutoCombat = _autoCombatBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
        }

        private IEnumerator Boot(ClassId cls)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = 0;
            _boot.StartingClass = cls;
            yield return null; // Start runs
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();
        private static SkillCaster Caster => Player.GetComponent<SkillCaster>();
        private static Vector3 PlayerPos => Player.transform.position;
        /// <summary>Lv.20: every skill (Lv.1/5/10/15/20) except the Lv.40 crowd-control one and the Bulwark's Lv.60 taunt.</summary>
        private static void UnlockAllSkills() => ReachLevel(20);

        private static void ReachLevel(int level)
        {
            while (Progression.Level < level) Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(Progression.Level));
        }

        /// <summary>A still monster that survives high-level hits (status checks need it alive).</summary>
        private Combatant TankyMonster(Vector3 offset)
        {
            var m = StillMonster(offset);
            var stats = m.Stats;
            stats.MaxHealth = 1000000f;
            m.SetStats(stats);
            return m;
        }

        private Combatant StillMonster(Vector3 offset)
        {
            var m = _boot.Spawner.SpawnAt(PlayerPos + offset);
            m.GetComponent<MonsterController>().enabled = false;
            return m;
        }

        // ---------- 지정 대상 (근처 탐지 탭) ----------

        [UnityTest]
        public IEnumerator Engage_ChasesAndAttacks_WithAutoCombatOff_JoystickCancels()
        {
            yield return Boot(ClassId.BladeDancer);
            var monster = TankyMonster(new Vector3(12f, 0f, 0f));
            Assert.IsTrue(Player.Engage(monster));
            Assert.AreSame(monster, Player.EngageTarget);
            Assert.IsFalse(Player.Engage(Player.Self), "can't target yourself");

            float start = Vector3.Distance(PlayerPos, monster.transform.position);
            float until = Time.time + 8f;
            while (monster.Health >= monster.Stats.MaxHealth && Time.time < until) yield return null;
            Assert.Less(Vector3.Distance(PlayerPos, monster.transform.position), start, "walks to the target");
            Assert.Less(monster.Health, monster.Stats.MaxHealth, "attacks it with 자동 전투 off");

            Player.InputOverride = new Vector2(-1f, 0f);
            yield return null;
            Player.InputOverride = null;
            Assert.IsNull(Player.EngageTarget, "the joystick drops the target");
        }

        // ---------- growth ----------

        [UnityTest]
        public IEnumerator KillingMonster_GrantsExp()
        {
            yield return Boot(ClassId.BladeDancer);
            var monster = StillMonster(new Vector3(2f, 0f, 0f));
            CombatService.Hit(Player.Self, monster, 1000f);
            Assert.IsTrue(monster.IsDead);
            Assert.AreEqual(1, Progression.Level);
            Assert.AreEqual(monster.Data.ExpReward, Progression.Progress.Exp);
        }

        [UnityTest]
        public IEnumerator LevelUp_RaisesStats_HealsAndGrantsPoints()
        {
            yield return Boot(ClassId.BladeDancer);
            var before = Player.Self.Stats;
            Player.Self.ReceiveDamage(new DamageResult(100, false), null);
            int levelsUp = 0;
            Progression.LevelUp += _ => levelsUp++;

            Progression.GainExp(LevelCurve.ExpToNext(1));

            Assert.AreEqual(2, Progression.Level);
            Assert.AreEqual(1, levelsUp);
            Assert.Greater(Player.Self.Stats.MaxHealth, before.MaxHealth);
            Assert.Greater(Player.Self.Stats.Attack, before.Attack);
            Assert.AreEqual(Player.Self.Stats.MaxHealth, Player.Self.Health);
            Assert.Greater(Player.Self.Stats.Defense, before.Defense, "방어력 grows by level too");
            Assert.AreEqual(before.CritChance, Player.Self.Stats.CritChance, 1e-5, "치명타 comes from gear, not levels");
        }

        [UnityTest]
        public IEnumerator LockedSkill_ReturnsLocked_WithoutCooldown()
        {
            yield return Boot(ClassId.BladeDancer);
            StillMonster(new Vector3(1.5f, 0f, 0f));
            Assert.IsFalse(Caster.IsUnlocked(2));
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(2));
            Assert.AreEqual(0f, Caster.CooldownFraction(2));
        }

        [UnityTest]
        public IEnumerator SwitchClass_SpawnsNewClass_AndKeepsEachClassLevel()
        {
            yield return Boot(ClassId.BladeDancer);
            Progression.GainExp(LevelCurve.ExpToNext(1)); // BD → Lv.2
            var oldPlayer = Player;
            PlayerController spawned = null;
            PrototypeBootstrap.PlayerSpawned += p => spawned = p;

            _boot.SwitchClass(ClassId.Tracker);
            yield return null;

            Assert.AreSame(Player, spawned);
            Assert.AreNotSame(oldPlayer, Player);
            Assert.IsTrue(oldPlayer == null, "old player destroyed");
            Assert.AreEqual(ClassId.Tracker, Progression.Class.Id);
            Assert.AreEqual(1, Progression.Level);
            Assert.IsTrue(Player.RangedBasicAttack);
            Assert.AreEqual(1, CountPlayers());

            _boot.SwitchClass(ClassId.BladeDancer);
            yield return null;
            Assert.AreEqual(2, Progression.Level);
        }

        private static int CountPlayers()
        {
            int n = 0;
            foreach (var c in CombatantRegistry.Combatants) if (c.Team == Team.Player) n++;
            return n;
        }

        // ---------- 방벽수 ----------

        [UnityTest]
        public IEnumerator Bulwark_ShieldBash_NoStun_Lv40SubjugateStuns()
        {
            yield return Boot(ClassId.Bulwark);
            var monster = TankyMonster(new Vector3(1.5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.IsFalse(monster.Status.Has(StatusKind.Stun, Time.time), "Lv.1 방패강타 has no stun any more");
            Assert.Less(monster.Health, monster.Stats.MaxHealth);

            // slots: 5 = 성채 강림 (Lv.30 각성), 6 = 성채 진압 (Lv.40), 7 = 수호신의 심판 (Lv.50 각성), 8 = 도발의 함성 (Lv.60)
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(6), "성채 진압 needs Lv.40");
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(8), "도발의 함성 needs Lv.60");
            ReachLevel(40);
            yield return new WaitForSeconds(0.5f); // global cooldown
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(5), "성채 강림 needs the 1차 각성 as well");
            Assert.AreEqual(CastResult.Success, Caster.TryCast(6));
            Assert.IsTrue(monster.Status.Has(StatusKind.Stun, Time.time));
            Assert.IsFalse(monster.Status.Has(StatusKind.Taunt, Time.time));
            ReachLevel(60);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(8));
            Assert.AreSame(Player.Self, monster.Status.Source(StatusKind.Taunt, Time.time), "도발의 함성 taunts");
        }

        [UnityTest]
        public IEnumerator Bulwark_Shield_AbsorbsDamage()
        {
            yield return Boot(ClassId.Bulwark);
            UnlockAllSkills();
            var monster = StillMonster(new Vector3(1.5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            float shield = Player.Self.ShieldAmount;
            Assert.Greater(shield, 0f);

            float hp = Player.Self.Health;
            // Direct damage: CombatService.Hit rolls accuracy and can miss, leaving the shield untouched.
            Player.Self.ReceiveDamage(new DamageResult(5, false), monster);
            Assert.AreEqual(hp, Player.Self.Health, "shield should soak a small hit");
            Assert.Less(Player.Self.ShieldAmount, shield);
        }

        [UnityTest]
        public IEnumerator Bulwark_DamageFillsGuard_RetributionConsumesIt()
        {
            yield return Boot(ClassId.Bulwark);
            UnlockAllSkills();
            var monster = StillMonster(new Vector3(1.5f, 0f, 0f));
            Player.Self.ReceiveDamage(new DamageResult(60, false), monster);
            Assert.Greater(Caster.Guard.Value, 0f);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.AreEqual(0f, Caster.Guard.Value);
            Assert.Less(monster.Health, monster.Stats.MaxHealth);
        }

        // ---------- 별자리술사 ----------

        [UnityTest]
        public IEnumerator Astromancer_Constellation_IsAStraightLine_NeedsNoStars()
        {
            yield return Boot(ClassId.Astromancer);
            UnlockAllSkills();
            Assert.AreEqual(ClassMechanic.None, Caster.Mechanic, "별 설치 삭제: 고유 자원 없음");
            var constellation = Caster.SkillAt(2);
            Assert.AreEqual(SkillShape.Line, constellation.Shape);
            Assert.AreEqual(7f, constellation.Range, 1e-3f);
            Assert.AreEqual(1f, constellation.Radius, 1e-3f);
            Assert.AreEqual(1.4f, constellation.DamageMultiplier, 1e-3f);
            Assert.AreEqual(0f, constellation.BonusMultiplier, 1e-3f, "면 보너스 삭제");

            // No stars needed: the first cast hits everything on the line, in front of and beyond the aimed enemy.
            var near = StillMonster(new Vector3(3f, 0f, 0f));
            var far = StillMonster(new Vector3(6f, 0f, 0f));
            var beside = StillMonster(new Vector3(3f, 0f, 3f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.Less(near.Health, near.Stats.MaxHealth);
            Assert.Less(far.Health, far.Stats.MaxHealth);
            Assert.AreEqual(beside.Stats.MaxHealth, beside.Health, "선 밖(반폭 1m 밖)은 맞지 않는다");
        }

        [UnityTest]
        public IEnumerator Astromancer_StarSkills_HitAtOnce()
        {
            yield return Boot(ClassId.Astromancer);
            UnlockAllSkills();
            foreach (int slot in new[] { 0, 1, 4 })
            {
                var target = TankyMonster(new Vector3(4f, 0f, 0f));
                Assert.AreEqual(CastResult.Success, Caster.TryCast(slot), $"slot {slot}");
                Assert.Less(target.Health, target.Stats.MaxHealth, $"slot {slot}: 즉시 피해");
                Object.Destroy(target.gameObject);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator Astromancer_SetEffect_ThreeDifferentSkillsWithinSixSeconds()
        {
            yield return Boot(ClassId.Astromancer);
            UnlockAllSkills();
            var set = Player.gameObject.AddComponent<SetEffectController>();
            set.Apply(new List<(ProjectJ.Core.Items.SetEffect, float)> { (ProjectJ.Core.Items.SetEffect.StarAlignment, 1f) });
            yield return null; // Start hooks SkillCast
            Assert.IsFalse(set.SequenceActive);

            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.IsFalse(set.SequenceActive, "서로 다른 스킬 2종은 부족");
            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.IsTrue(set.SequenceActive, "3종 → 활성");
            Assert.AreEqual(SetEffectController.StarAlignmentBonus, set.OutgoingBonus(null, HitKind.Skill), 1e-4f);
            Assert.AreEqual(0f, set.OutgoingBonus(null, HitKind.Basic), 1e-4f, "일반 공격에는 적용 안 됨");
        }

        // ---------- 추적자 ----------

        [UnityTest]
        public IEnumerator Tracker_Mark_IsAppliedBySelf()
        {
            yield return Boot(ClassId.Tracker);
            var monster = StillMonster(new Vector3(5f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreSame(Player.Self, monster.Status.Source(StatusKind.Mark, Time.time));
            float baseCrit = Player.Self.Stats.CritChance;
            Assert.Greater(CombatService.EffectiveAttack(Player.Self, monster).CritChance, baseCrit);
        }

        [UnityTest]
        public IEnumerator Tracker_Trap_Springs_OnlyLv40SnareRoots()
        {
            yield return Boot(ClassId.Tracker);
            UnlockAllSkills();
            var monster = TankyMonster(new Vector3(4f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            Assert.AreEqual(1, Caster.ActiveTraps);
            yield return new WaitForSeconds(0.5f); // arm delay 0.3s
            Assert.Less(monster.Health, monster.Stats.MaxHealth);
            Assert.IsFalse(monster.Status.Has(StatusKind.Root, Time.time), "가시 덫 only damages");
            Assert.AreEqual(0, Caster.ActiveTraps);

            ReachLevel(40);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(6)); // slot 5 = 사냥꾼의 직감 (각성)
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(monster.Status.Has(StatusKind.Root, Time.time), "속박 올가미 roots");
        }

        [UnityTest]
        public IEnumerator Tracker_PiercingShot_HitsMonstersInLine()
        {
            yield return Boot(ClassId.Tracker);
            UnlockAllSkills();
            var near = StillMonster(new Vector3(2f, 0f, 0f));
            var far = StillMonster(new Vector3(6f, 0f, 0f));
            Assert.AreEqual(CastResult.Success, Caster.TryCast(2));
            Assert.Less(near.Health, near.Stats.MaxHealth);
            Assert.Less(far.Health, far.Stats.MaxHealth);
        }

        // ---------- 샘지기 ----------

        [UnityTest]
        public IEnumerator Wellkeeper_Well_HealsAllyInside()
        {
            yield return Boot(ClassId.Wellkeeper);
            UnlockAllSkills();
            Player.Self.ReceiveDamage(new DamageResult(150, false), null);
            float hp = Player.Self.Health;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(1));
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(Player.Self.Health, hp);
            Assert.AreEqual(1, Caster.ActiveWells);
        }

        [UnityTest]
        public IEnumerator Wellkeeper_Blessing_HealsAndBuffsAttack()
        {
            yield return Boot(ClassId.Wellkeeper);
            UnlockAllSkills();
            Player.Self.ReceiveDamage(new DamageResult(100, false), null);
            float hp = Player.Self.Health;
            int blessing = -1;
            for (int i = 0; i < Caster.Skills.Count; i++) if (Caster.Skills[i].Id == "wk_blessing") blessing = i;
            Assert.GreaterOrEqual(blessing, 0);
            Assert.AreEqual(CastResult.Success, Caster.TryCast(blessing));
            Assert.Greater(Player.Self.Health, hp);
            Assert.IsTrue(Player.Self.Status.Has(StatusKind.AttackUp, Time.time));
            Assert.Greater(CombatService.EffectiveAttack(Player.Self, null).Attack, Player.Self.Stats.Attack);
        }

        // ---------- shared ----------

        [UnityTest]
        public IEnumerator RootedMonster_DoesNotMove()
        {
            yield return Boot(ClassId.BladeDancer);
            var monster = _boot.Spawner.SpawnAt(PlayerPos + new Vector3(4f, 0f, 0f)); // AI on: would chase
            monster.Status.Apply(StatusKind.Root, Time.time, 5f);
            Vector3 start = monster.transform.position;
            yield return new WaitForSeconds(0.5f);
            Assert.Less(CombatantRegistry.FlatDistance(start, monster.transform.position), 0.05f);
        }

        // ---------- 스킬 창: HUD 5칸 · 자동 사용 ----------

        [UnityTest]
        public IEnumerator Hotbar_DefaultsToFirstFive_AndTheSkillWindowRearrangesIt()
        {
            yield return Boot(ClassId.Bulwark); // 7 skills
            var p = Progression;
            for (int s = 0; s < PlayerProgression.HotbarSize; s++) Assert.AreEqual(s, p.HotbarSkill(s));
            Assert.IsFalse(p.IsOnHotbar(5), "성채 진압 starts off the HUD");
            Assert.IsFalse(p.IsOnHotbar(6), "도발의 함성 starts off the HUD");

            p.SetHotbar(4, 6);
            Assert.AreEqual(6, p.HotbarSkill(4));
            Assert.IsFalse(p.IsOnHotbar(4), "a skill from outside pushes the slot's skill off the HUD");
            p.SetHotbar(0, 6); // already on the HUD: swaps with slot 1's skill
            Assert.AreEqual(6, p.HotbarSkill(0));
            Assert.AreEqual(0, p.HotbarSkill(4), "방패강타 moved to slot 5");
            p.ClearHotbar(0);
            Assert.AreEqual(-1, p.HotbarSkill(0));
            CollectionAssert.Contains(p.Progress.Hotbar, "bw_retribution", "layout lives in the saved progress");

            ReachLevel(10);
            Assert.AreEqual(CastResult.Unavailable, Caster.CastHotbar(0), "empty slot");
            Assert.AreNotEqual(CastResult.Unavailable, Caster.CastHotbar(2), "slot 3 = 응징");
        }

        [UnityTest]
        public IEnumerator AutoUse_OffHudSkillsAlways_HudSkillsOnlyInAuto()
        {
            yield return Boot(ClassId.Bulwark);
            var p = Progression;
            Assert.IsTrue(p.ShouldAutoCast(8, autoMode: false), "HUD 밖 + 자동 ON: any mode (8 = 도발의 함성)");
            Assert.IsFalse(p.ShouldAutoCast(0, autoMode: false), "HUD skill: not in 평타 mode");
            Assert.IsTrue(p.ShouldAutoCast(0, autoMode: true), "HUD skill: AUTO mode");
            p.SetAutoUse(8, false);
            p.SetAutoUse(0, false);
            Assert.IsFalse(p.ShouldAutoCast(8, false));
            Assert.IsFalse(p.ShouldAutoCast(0, true), "자동 OFF wins even in AUTO");
            CollectionAssert.AreEquivalent(new[] { "bw_taunt", "bw_shield_bash" }, p.Progress.AutoOff);
            p.SetAutoUse(8, true);
            Assert.IsTrue(p.ShouldAutoCast(8, false));
        }

        [UnityTest]
        public IEnumerator BasicOnlyMode_StillCastsOffHudSkills_WithAutoUseOn()
        {
            var before = GameSettings.AutoCombatMode;
            try
            {
                yield return Boot(ClassId.Bulwark);
                ReachLevel(60);
                GameSettings.AutoCombatMode = AutoCombatMode.BasicOnly;
                var monster = TankyMonster(new Vector3(1.5f, 0f, 0f));
                yield return new WaitForSeconds(1.5f);
                Assert.Greater(Caster.CooldownFraction(8), 0f, "도발의 함성 (HUD 밖, 자동 ON) was cast");
                for (int s = 0; s < 5; s++) Assert.AreEqual(0f, Caster.CooldownFraction(s), 1e-4, $"HUD skill {s} stays manual in 평타 mode");
                Assert.IsTrue(monster.Status.Has(StatusKind.Taunt, Time.time));
            }
            finally
            {
                GameSettings.AutoCombatMode = before;
            }
        }
    }
}
