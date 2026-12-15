using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Town NPCs end to end: potions (shop + use + buffs), MP, skill books, storage, teleport, miss rule.</summary>
    public class TownFlowTests
    {
        private sealed class FixedRandom : IRandomSource
        {
            private readonly float _v;
            public FixedRandom(float v) => _v = v;
            public float NextFloat() => _v;
        }

        private HashSet<GameObject> _preexisting;
        private PrototypeBootstrap _boot;
        private string _path;
        private bool _autoBefore, _potionBefore;
        private IRandomSource _randomBefore;

        [SetUp]
        public void SetUp()
        {
            _preexisting = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            _path = Path.Combine(Application.temporaryCachePath, $"town-test-{System.Guid.NewGuid():N}.json");
            _autoBefore = GameSettings.AutoCombat;
            _potionBefore = GameSettings.AutoPotion;
            _randomBefore = CombatService.Random;
            GameSettings.AutoCombat = false;
            GameSettings.AutoPotion = false;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = new Vector3(8f, 1f, 8f);
        }

        [TearDown]
        public void TearDown()
        {
            CombatService.Random = _randomBefore;
            GameSettings.AutoCombat = _autoBefore;
            GameSettings.AutoPotion = _potionBefore;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!_preexisting.Contains(go)) Object.Destroy(go);
            foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_path), Path.GetFileName(_path) + "*")) File.Delete(f);
        }

        /// <summary>Town (r=5) at z=20, field rings around the origin; the player starts in town.</summary>
        private IEnumerator Boot(bool mana = false, bool books = false, bool save = false, int monsters = 0)
        {
            _boot = new GameObject("Boot").AddComponent<PrototypeBootstrap>();
            _boot.MonsterCount = monsters;
            _boot.TownRadius = 5f;
            _boot.TownCenter = new Vector3(0f, 0f, 20f);
            _boot.PlayerSpawn = new Vector3(0f, 0f, 18f);
            _boot.UseMana = mana;
            _boot.RequireSkillBooks = books;
            _boot.UseSaveFile = save;
            _boot.SavePathOverride = _path;
            yield return null;
        }

        private static PlayerController Player => PrototypeBootstrap.Player;
        private static PlayerProgression Progression => Player.GetComponent<PlayerProgression>();
        private static SkillCaster Caster => Player.GetComponent<SkillCaster>();

        [UnityTest]
        public IEnumerator Town_HasFourNpcs_AndTheNearestOneIsFound()
        {
            yield return Boot();
            Assert.AreEqual(4, TownNpc.All.Count);
            var shop = System.Linq.Enumerable.First(TownNpc.All, n => n.Role == NpcRole.Shop);
            Assert.IsNull(TownNpc.NearestTo(shop.transform.position + new Vector3(0f, 0f, -10f)));
            Assert.AreSame(shop, TownNpc.NearestTo(shop.transform.position + new Vector3(0.5f, 0f, -1f)));
            Assert.IsTrue(SafeZone.IsSafe(shop.transform.position), "NPCs stand inside the safe zone");
        }

        [UnityTest]
        public IEnumerator Shop_SellsPotions_ForGold()
        {
            yield return Boot();
            _boot.Bag.AddCurrency(100, 0);
            Assert.IsTrue(TownServices.BuyConsumable(_boot, ConsumableCatalog.HpPotion, 3, out _));
            int price = ConsumableCatalog.Find(ConsumableCatalog.HpPotion).Price;
            Assert.AreEqual(100 - 3 * price, _boot.Bag.Gold);
            Assert.AreEqual(3, _boot.Bag.CountOf(ConsumableCatalog.HpPotion));

            string grade3 = ConsumableCatalog.BuffId(ConsumableKind.Strength, 3);
            Assert.IsFalse(TownServices.BuyConsumable(_boot, grade3, 1, out var msg), "3등급 costs more than what is left");
            StringAssert.Contains("골드", msg);
            Assert.AreEqual(0, _boot.Bag.CountOf(grade3));

            // Grades 2 and 1 are never sold, even with plenty of gold.
            _boot.Bag.AddCurrency(100000, 0);
            foreach (int grade in new[] { 2, 1 })
            {
                string id = ConsumableCatalog.BuffId(ConsumableKind.Strength, grade);
                long gold = _boot.Bag.Gold;
                Assert.IsFalse(TownServices.BuyConsumable(_boot, id, 1, out msg));
                StringAssert.Contains("판매하지 않는", msg);
                Assert.AreEqual(gold, _boot.Bag.Gold);
                Assert.AreEqual(0, _boot.Bag.CountOf(id));
            }
            Assert.IsTrue(TownServices.BuyConsumable(_boot, grade3, 1, out _));
        }

        [UnityTest]
        public IEnumerator HpPotion_HealsAFixedAmount_OnePerSecond()
        {
            yield return Boot();
            Player.Teleport(new Vector3(0f, 0f, 0f)); // out of town (no free regen)
            _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, 2);
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.8f), false), null);
            float hurt = Player.Self.Health;

            Assert.AreEqual(UseResult.Used, ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag));
            Assert.AreEqual(hurt + ConsumableCatalog.HpPotionHeal * (1f + Player.Self.Stats.PotionHeal), Player.Self.Health, 1f, "fixed amount, not % of max HP");
            Assert.AreEqual(UseResult.OnCooldown, ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag));
            Assert.AreEqual(1, _boot.Bag.CountOf(ConsumableCatalog.HpPotion));
            yield return new WaitForSeconds(ConsumableService.PotionCooldown + 0.1f);
            Assert.AreEqual(UseResult.Used, ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag));
            Assert.AreEqual(UseResult.NoneLeft, ConsumableService.Use(ConsumableCatalog.HpPotion, Player, _boot.Bag));
        }

        [UnityTest]
        public IEnumerator HpRegenOption_HealsInOneBurstEveryFiveSeconds()
        {
            yield return Boot();
            Player.Teleport(Vector3.zero); // out of town (no free regen)
            Player.OutOfCombatRegenEnabled = false; // measure only the HP 재생 option
            var stats = Player.Self.Stats;
            stats.HpRegen = 0.1f; // 10% of max HP every 5 s
            Player.Self.SetStats(stats);
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(stats.MaxHealth * 0.5f), false), null);
            float hurt = Player.Self.Health;

            yield return new WaitForSeconds(ItemStats.RegenPeriodSeconds * 0.6f);
            Assert.AreEqual(hurt, Player.Self.Health, 1e-3, "nothing trickles in between ticks");
            yield return new WaitForSeconds(ItemStats.RegenPeriodSeconds * 0.5f);
            Assert.AreEqual(hurt + stats.MaxHealth * 0.1f, Player.Self.Health, 1f, "one burst after 5 s");
        }

        /// <summary>설정의 자동 물약 HP 기준: drinks below the chosen percent only.</summary>
        [UnityTest]
        public IEnumerator AutoPotion_UsesTheHpThresholdFromSettings()
        {
            yield return Boot();
            int before = GameSettings.AutoPotionHpPercent;
            try
            {
                GameSettings.AutoPotion = true;
                GameSettings.AutoPotionHpPercent = 74; // snaps to 10% steps
                Assert.AreEqual(70, GameSettings.AutoPotionHpPercent);
                GameSettings.AutoPotionHpPercent = 5;
                Assert.AreEqual(GameSettings.AutoPotionHpMin, GameSettings.AutoPotionHpPercent);
                GameSettings.AutoPotionHpPercent = 70;
                Assert.AreEqual(0.7f, ConsumableService.AutoHpBelow, 1e-5);

                Player.Teleport(Vector3.zero);
                _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, 2);
                Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.25f), false), null);
                yield return new WaitForSeconds(0.5f);
                Assert.AreEqual(2, _boot.Bag.CountOf(ConsumableCatalog.HpPotion), "75% HP: above the 70% line");
                Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.1f), false), null);
                yield return new WaitForSeconds(0.5f);
                Assert.AreEqual(1, _boot.Bag.CountOf(ConsumableCatalog.HpPotion), "65% HP: drinks");
            }
            finally
            {
                GameSettings.AutoPotionHpPercent = before;
            }
        }

        /// <summary>장착 알림: only items that make the current class stronger count, in their best slot.</summary>
        [UnityTest]
        public IEnumerator UpgradeGain_PrefersStrongerWearableItems()
        {
            yield return Boot();
            var progression = Player.GetComponent<PlayerProgression>(); // 칼날무희
            var ring = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Rare, 1, new SystemRandomSource(3));
            _boot.Bag.TryAdd(ring);
            Assert.Greater(GearBalance.UpgradeGain(progression, ring, out var slot), 0.005f, "empty ring slot: upgrade");
            Assert.IsTrue(slot == EquipSlot.Ring1 || slot == EquipSlot.Ring2);
            Assert.AreEqual(EquipResult.Success, progression.Equipment.Equip(_boot.Bag, ring.Uid, progression.Level, slot, (int)ClassId.BladeDancer));
            Assert.LessOrEqual(GearBalance.UpgradeGain(progression, ring, out _), 0f, "already worn");

            var worse = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Normal, 1, new SystemRandomSource(4));
            var better = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Mythic, 1, new SystemRandomSource(5));
            Assert.Greater(GearBalance.UpgradeGain(progression, worse, out _), 0f, "second ring slot is still empty");
            var second = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Legendary, 1, new SystemRandomSource(6));
            _boot.Bag.TryAdd(second);
            progression.Equipment.Equip(_boot.Bag, second.Uid, progression.Level, slot == EquipSlot.Ring1 ? EquipSlot.Ring2 : EquipSlot.Ring1, (int)ClassId.BladeDancer);
            Assert.LessOrEqual(GearBalance.UpgradeGain(progression, worse, out _), 0f, "노말 ring is worse than both");
            Assert.Greater(GearBalance.UpgradeGain(progression, better, out var betterSlot), 0f, "신화 beats the 고급 ring");
            Assert.AreEqual(progression.Equipment.Slots[(int)EquipSlot.Ring1] == ring ? EquipSlot.Ring1 : EquipSlot.Ring2, betterSlot,
                "replaces the weaker ring");

            var otherClass = ItemGenerator.Generate(ItemCatalog.FindTemplate("wpn_star_rod"), ItemGrade.Mythic, 1, new SystemRandomSource(7));
            Assert.AreEqual(0f, GearBalance.UpgradeGain(progression, otherClass, out _), "별자리술사 weapon can't be worn");
            var deep = ItemGenerator.Generate(ItemCatalog.FindTemplate("hlm_t9"), ItemGrade.Mythic, 1, new SystemRandomSource(8));
            Assert.Greater(GearBalance.UpgradeGain(progression, deep, out _), 0f, "no level limit: a 9구간 투구 is an upgrade at Lv.1");
        }

        [UnityTest]
        public IEnumerator AutoPotion_DrinksWhenLow()
        {
            yield return Boot();
            GameSettings.AutoPotion = true;
            Player.Teleport(Vector3.zero);
            _boot.Bag.AddConsumable(ConsumableCatalog.HpPotion, 1);
            Player.Self.ReceiveDamage(new DamageResult(Mathf.RoundToInt(Player.Self.Stats.MaxHealth * 0.7f), false), null);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(0, _boot.Bag.CountOf(ConsumableCatalog.HpPotion));
            Assert.Greater(Player.Self.HealthFraction, ConsumableService.AutoHpBelow);
        }

        [UnityTest]
        public IEnumerator BuffPotions_RaiseAttackAndDefense_AndAccuracyBeatsEvasion()
        {
            yield return Boot(monsters: 1);
            Player.Teleport(new Vector3(0f, 0f, -10f));
            var monster = _boot.Spawner.Units[0].unit;
            float attackBefore = CombatService.EffectiveAttack(Player.Self, monster).Attack;
            float defenseBefore = CombatService.EffectiveDefense(Player.Self, Time.time).Defense;

            foreach (var kind in new[] { ConsumableKind.Strength, ConsumableKind.Defense, ConsumableKind.Accuracy })
            {
                string id = ConsumableCatalog.BuffId(kind, 1);
                _boot.Bag.AddConsumable(id, 1);
                Assert.AreEqual(UseResult.Used, ConsumableService.Use(id, Player, _boot.Bag));
            }
            Assert.AreEqual(attackBefore * 1.25f, CombatService.EffectiveAttack(Player.Self, monster).Attack, 1e-3);
            Assert.AreEqual(defenseBefore * 1.35f, CombatService.EffectiveDefense(Player.Self, Time.time).Defense, 1e-3);
            Assert.Greater(Player.Self.Status.Remaining(StatusKind.StrengthUp, Time.time), 200f);

            // A slippery monster: 30% evasion. Roll 0.15 → miss without accuracy, hit with +20% accuracy.
            monster.Data.Evasion = 0.3f;
            CombatService.Random = new FixedRandom(0.15f);
            Player.Self.Status.Clear();
            Assert.IsTrue(CombatService.Hit(Player.Self, monster, 1f).IsMiss);
            float hp = monster.Health;
            Player.Self.Status.Apply(StatusKind.AccuracyUp, Time.time, 10f, 0.2f);
            var hit = CombatService.Hit(Player.Self, monster, 1f);
            Assert.IsFalse(hit.IsMiss);
            Assert.Less(monster.Health, hp);
        }

        [UnityTest]
        public IEnumerator Skills_CostMana_AndFailWithoutIt()
        {
            yield return Boot(mana: true, monsters: 1);
            var monster = _boot.Spawner.Units[0].unit;
            Player.Teleport(monster.transform.position + new Vector3(1f, 0f, 0f));
            yield return null;
            Assert.IsTrue(Caster.UsesMana);
            Assert.Greater(Caster.MaxMana, 0f);
            Assert.AreEqual(Caster.MaxMana, Caster.Mana, 1e-3);

            int cost = Caster.ManaCost(0);
            Assert.Greater(cost, 0);
            float before = Caster.Mana;
            Assert.AreEqual(CastResult.Success, Caster.TryCast(0));
            Assert.AreEqual(before - cost, Caster.Mana, 0.5f);

            yield return new WaitForSeconds(Caster.Skills[0].Cooldown + 0.1f);
            Caster.SetMana(cost - 1);
            Assert.AreEqual(CastResult.NoMana, Caster.TryCast(0));
            Assert.IsNull(ConsumableCatalog.Find("pot_mp"), "MP 물약 was removed");
            float low = Caster.Mana;
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(low, Caster.Mana, 1e-3, "no per-second trickle: 자연 재생 is one pulse every 30 s");
        }

        [UnityTest]
        public IEnumerator SkillBooks_GateSkillsAboveLevelOne_AndCanBeBoughtForAnyClass()
        {
            yield return Boot(books: true);
            Progression.GainExp(ProjectJ.Core.Growth.LevelCurve.ExpToNext(1) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(2) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(3) + ProjectJ.Core.Growth.LevelCurve.ExpToNext(4)); // Lv.5
            Assert.GreaterOrEqual(Progression.Level, 5);
            Assert.IsTrue(Caster.IsUnlocked(0), "Lv.1 skill is innate");
            Assert.IsFalse(Caster.IsUnlocked(1), "needs its book");
            Assert.AreEqual(CastResult.Locked, Caster.TryCast(1));

            var skill = Caster.Skills[1];
            int price = TownServices.SkillBookPrice(skill);
            Assert.IsFalse(TownServices.BuySkillBook(_boot, Progression.Class.Id, skill, out _), "no gold yet");
            _boot.Bag.AddCurrency(price, 0);
            Assert.IsTrue(TownServices.BuySkillBook(_boot, Progression.Class.Id, skill, out _));
            Assert.AreEqual(0, _boot.Bag.Gold);
            Assert.IsTrue(Caster.IsUnlocked(1));
            Assert.IsFalse(TownServices.BuySkillBook(_boot, Progression.Class.Id, skill, out _), "already known");

            // Another class's book is learned by that class (even while playing this one).
            var other = _boot.FindClass(ClassId.Tracker);
            _boot.Bag.AddCurrency(9999, 0);
            Assert.IsTrue(TownServices.BuySkillBook(_boot, ClassId.Tracker, other.Skills[2], out var msg));
            StringAssert.Contains("Lv.", msg, "low-level class: usable later");
            Assert.IsTrue(_boot.ProgressOf(ClassId.Tracker).Knows(other.Skills[2].Id));
        }

        [UnityTest]
        public IEnumerator SkillBookShop_LargestPrice_FitsItsColumn()
        {
            yield return Boot(books: true);
            new GameObject("HUD").AddComponent<ProjectJ.UI.PrototypeHud>();
            yield return null;
            var skill = Caster.Skills[1];
            int level = skill.UnlockLevel;
            try
            {
                skill.UnlockLevel = 70; // the dearest book (10,000,000)
                const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance |
                                                           System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                var hud = Object.FindAnyObjectByType<ProjectJ.UI.PrototypeHud>();
                var panel = typeof(ProjectJ.UI.PrototypeHud).GetField("_bookPanel", Any).GetValue(hud);
                panel.GetType().GetMethod("SetOpen", Any).Invoke(panel, new object[] { true });
                var price = System.Array.Find(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None),
                    t => t.text.Contains("10,000,000"));
                Assert.IsNotNull(price, "price row is listed");
                Assert.LessOrEqual(price.preferredWidth, price.rectTransform.rect.width, price.text);
            }
            finally { skill.UnlockLevel = level; }
        }

        [UnityTest]
        public IEnumerator OldSave_KeepsSkillsAlreadyUnlockedByLevel()
        {
            File.WriteAllText(_path, "{\"Version\":1,\"LastClass\":" + (int)ClassId.BladeDancer +
                                     ",\"Classes\":[{\"ClassId\":" + (int)ClassId.BladeDancer + ",\"Progress\":{\"Level\":5}}]}");
            yield return Boot(books: true, save: true);
            Assert.AreEqual(5, Progression.Level);
            Assert.IsTrue(Caster.IsUnlocked(1));
            Assert.IsTrue(Caster.IsUnlocked(2));
            Assert.IsTrue(_boot.SaveState.SkillsGrandfathered);
            Assert.IsTrue(_boot.SaveState.SkillUnlocksMoved);
            CollectionAssert.AreEqual(new[] { "bd_falling_petal" }, Progression.Progress.LevelExempt, "Lv.5: 낙화일섬 now needs Lv.10");
        }

        [UnityTest]
        public IEnumerator UnlockMove_KeepsLearnedSkills_OnceAndAcrossRestarts()
        {
            // v5 save from before the move: Lv.4 with 회오리춤 (old 3) usable and 낙화일섬 (old 5) bought early.
            File.WriteAllText(_path, "{\"Version\":5,\"SkillsGrandfathered\":true,\"LastClass\":" + (int)ClassId.BladeDancer +
                                     ",\"Classes\":[{\"ClassId\":" + (int)ClassId.BladeDancer +
                                     ",\"Progress\":{\"Level\":4,\"LearnedSkills\":[\"bd_whirl_dance\",\"bd_falling_petal\"]}}]}");
            yield return Boot(books: true, save: true);
            Assert.IsTrue(Caster.IsUnlocked(1), "kept below the new Lv.5");
            Assert.IsFalse(Caster.IsUnlocked(2), "never usable before: new level applies");
            Assert.IsTrue(_boot.SaveNow());

            Object.Destroy(_boot.gameObject);
            Object.Destroy(Player.gameObject);
            yield return null;
            yield return Boot(books: true, save: true);
            Assert.IsTrue(Caster.IsUnlocked(1), "exemption is stored");
            Assert.IsFalse(Caster.IsUnlocked(2));
            CollectionAssert.AreEqual(new[] { "bd_whirl_dance" }, Progression.Progress.LevelExempt);
        }

        [UnityTest]
        public IEnumerator Storage_KeepsItemsAcrossRestarts()
        {
            yield return Boot(save: true);
            var item = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Rare, 2, new SystemRandomSource(5));
            _boot.Bag.TryAdd(item);
            Assert.IsTrue(TownServices.Deposit(_boot, item.Uid, out _));
            Assert.IsNull(_boot.Bag.Find(item.Uid));
            Assert.IsTrue(_boot.SaveNow());

            Object.Destroy(_boot.gameObject);
            Object.Destroy(Player.gameObject);
            yield return null;
            yield return Boot(save: true);
            Assert.IsNotNull(_boot.Storage.Find(item.Uid), "stored item survives a restart");
            Assert.IsTrue(TownServices.Withdraw(_boot, item.Uid, out _));
            Assert.IsNotNull(_boot.Bag.Find(item.Uid));
        }

        [UnityTest]
        public IEnumerator Storage_DepositAndWithdrawSelected_StopsWhenFull()
        {
            yield return Boot();
            var items = new List<ItemInstance>();
            for (int i = 0; i < 4; i++)
            {
                var item = ItemGenerator.Generate(ItemCatalog.FindTemplate("rng_ember_ring"), ItemGrade.Rare, 2, new SystemRandomSource(10 + i));
                _boot.Bag.TryAdd(item);
                items.Add(item);
            }
            int before = _boot.Storage.Items.Count;
            var pick = new HashSet<long> { items[0].Uid, items[2].Uid };
            Assert.AreEqual(2, TownServices.DepositMany(_boot, pick, out _), "only the selected ones");
            Assert.IsNull(_boot.Bag.Find(items[0].Uid));
            Assert.IsNotNull(_boot.Bag.Find(items[1].Uid));
            Assert.AreEqual(before + 2, _boot.Storage.Items.Count);

            Assert.AreEqual(1, TownServices.WithdrawMany(_boot, new HashSet<long> { items[2].Uid }, out _));
            Assert.IsNotNull(_boot.Bag.Find(items[2].Uid));
            Assert.IsNotNull(_boot.Storage.Find(items[0].Uid));

            _boot.Storage.Capacity = _boot.Storage.Items.Count + 1; // room for one
            int moved = TownServices.DepositMany(_boot, new HashSet<long> { items[1].Uid, items[3].Uid }, out var msg);
            Assert.AreEqual(1, moved);
            StringAssert.Contains("가득", msg);
        }

        [UnityTest]
        public IEnumerator Teleporter_MovesToHuntingGround_ForGold()
        {
            yield return Boot(monsters: 2);
            var dests = _boot.TeleportDestinations();
            Assert.GreaterOrEqual(dests.Count, 1);
            var to = dests[0];
            Assert.IsFalse(TownServices.Teleport(_boot, to, out _), "no gold");
            Assert.IsTrue(SafeZone.IsSafe(Player.Self));
            _boot.Bag.AddCurrency(to.Price, 0);
            Assert.IsTrue(TownServices.Teleport(_boot, to, out _));
            Assert.AreEqual(0, _boot.Bag.Gold);
            Assert.Less(CombatantRegistry.FlatDistance(Player.transform.position, to.Position), 0.5f);
            Assert.IsFalse(SafeZone.IsSafe(Player.Self), "teleported out into the danger zone");
        }
    }
}
