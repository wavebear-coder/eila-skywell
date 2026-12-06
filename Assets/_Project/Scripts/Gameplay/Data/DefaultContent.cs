using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Default tuning. Single source of truth for both the editor scene builder (saved as assets on first build)
    /// and runtime fallbacks (tests, missing references). Lv.1 targets per class are noted on each body.
    /// </summary>
    public static class DefaultContent
    {
        public static readonly ClassId[] AllClasses =
            { ClassId.Bulwark, ClassId.BladeDancer, ClassId.Astromancer, ClassId.Tracker, ClassId.Wellkeeper };

        public static ClassData[] CreateAllClasses()
        {
            var result = new ClassData[AllClasses.Length];
            for (int i = 0; i < AllClasses.Length; i++) result[i] = CreateClass(AllClasses[i]);
            return result;
        }

        public static ClassData CreateClass(ClassId id)
        {
            // GDD §5: Lv.1 stats (no equipment) + automatic growth per level (공격 / 방어 / HP / MP / 명중 / 회피 / 회복량).
            // Growth folds in what the old stat points gave, so Lv.30 power matches the old "all points into attack" build.
            switch (id)
            {
                case ClassId.Bulwark:
                    return Class(id, "방벽수", "탱커 · 근접", ClassMechanic.Guard,
                        Body("Bulwark", "방벽수", hp: 420f, atk: 20f, def: 20f, crit: 0.08f, critMult: 1.5f,
                            move: 4.5f, range: 1.7f, interval: 0.9f, new Color(0.45f, 0.6f, 0.85f), 1.1f),
                        atk: 6.8f, def: 5.0f, hp: 36f, mana: 70f, manaPer: 7f, acc: 2.5f, eva: 2.5f, heal: 1.08f, healPer: 0.005f,
                        ranged: false, CreateBulwarkSkills());
                case ClassId.BladeDancer:
                    return Class(id, "칼날무희", "근접 딜러", ClassMechanic.None,
                        Body("BladeDancer", "칼날무희", hp: 320f, atk: 28f, def: 10f, crit: 0.15f, critMult: 1.6f,
                            move: 4.75f, range: 1.6f, interval: 0.9f, new Color(0.86f, 0.32f, 0.38f), 1f),
                        atk: 7.5f, def: 4.2f, hp: 23f, mana: 67f, manaPer: 7f, acc: 2.8f, eva: 2.8f, heal: 1.06f, healPer: 0.005f,
                        ranged: false, CreateBladeDancerSkills());
                case ClassId.Astromancer:
                    return Class(id, "별자리술사", "원거리 마법 딜러", ClassMechanic.None,
                        Body("Astromancer", "별자리술사", hp: 240f, atk: 30f, def: 6f, crit: 0.1f, critMult: 1.5f,
                            move: 4.5f, range: 6f, interval: 1f, new Color(0.62f, 0.45f, 0.9f), 1f),
                        atk: 7.8f, def: 3.8f, hp: 18f, mana: 123f, manaPer: 20f, acc: 2.5f, eva: 2.5f, heal: 1.14f, healPer: 0.005f,
                        ranged: true, CreateAstromancerSkills());
                case ClassId.Tracker:
                    return Class(id, "추적자", "원거리 물리 딜러", ClassMechanic.Traps,
                        Body("Tracker", "추적자", hp: 270f, atk: 26f, def: 8f, crit: 0.2f, critMult: 1.7f,
                            move: 4.75f, range: 7f, interval: 0.9f, new Color(0.4f, 0.7f, 0.45f), 1f),
                        atk: 7.7f, def: 3.8f, hp: 20f, mana: 71f, manaPer: 7f, acc: 2.8f, eva: 2.8f, heal: 1.06f, healPer: 0.005f,
                        ranged: true, CreateTrackerSkills());
                case ClassId.Wellkeeper:
                    return Class(id, "샘지기", "힐러 · 버퍼", ClassMechanic.Wells,
                        Body("Wellkeeper", "샘지기", hp: 280f, atk: 25f, def: 10f, crit: 0.08f, critMult: 1.5f,
                            move: 4.75f, range: 5.5f, interval: 1f, new Color(0.35f, 0.8f, 0.8f), 1f),
                        atk: 7.3f, def: 4.2f, hp: 23f, mana: 122f, manaPer: 18f, acc: 2.5f, eva: 2.5f, heal: 1.24f, healPer: 0.037f,
                        ranged: true, CreateWellkeeperSkills());
                default:
                    throw new System.ArgumentOutOfRangeException(nameof(id), id, null);
            }
        }


        // ---------- skills (slot order = unlock order; Lv 1 / 5 / 10 / 15 / 20 / 30 / 40 / 50 / 60 / 70; 30 · 50 = 각성 스킬, 방벽수 60 = 도발의 함성) ----------
        // 상태이상(기절·둔화·속박)은 Lv.40 스킬에만 붙는다. 예외: 추적자 약점 표식(Lv.1).

        public static SkillData[] CreateBulwarkSkills() => new[]
        {
            Skill("bw_shield_bash", "방패강타", SkillShape.Circle, unlock: 1, cooldown: 5f, mult: 1.55f, range: 0f, radius: 2.2f,
                new Color(0.6f, 0.75f, 1f)),
            Skill("bw_bastion", "수호의 벽", SkillShape.ShieldSelf, unlock: 5, cooldown: 12f, mult: 0.15f, range: 0f, radius: 0f,
                new Color(0.55f, 0.85f, 1f), bonus: 0.25f, duration: 6f),
            Skill("bw_retribution", "응징", SkillShape.GuardRelease, unlock: 10, cooldown: 9f, mult: 1.76f, range: 0f, radius: 3f,
                new Color(1f, 0.85f, 0.45f), bonus: 2.0f),
            Skill("bw_earthquake", "대지 울림", SkillShape.Circle, unlock: 15, cooldown: 10f, mult: 1.82f, range: 0f, radius: 3.5f,
                new Color(0.8f, 0.65f, 0.4f)),
            Skill("bw_rampart_charge", "성채 돌진", SkillShape.Dash, unlock: 20, cooldown: 12f, mult: 2.43f, range: 5f, radius: 1.5f,
                new Color(0.45f, 0.7f, 1f)),
            Skill("bw_castle_descent", "성채 강림", SkillShape.Circle, unlock: 30, cooldown: 25f, mult: 4.0f, range: 0f, radius: 4f,
                new Color(0.5f, 0.8f, 1f), status: StatusKind.Taunt, statusDuration: 4f, awakening: 1,
                selfStatus: StatusKind.DamageDown, selfDuration: 8f, selfMagnitude: 0.2f),
            Skill("bw_subjugate", "성채 진압", SkillShape.Circle, unlock: 40, cooldown: 15f, mult: 2.16f, range: 0f, radius: 3.2f,
                new Color(0.5f, 0.7f, 1f), status: StatusKind.Stun, statusDuration: 1.5f),
            Skill("bw_guardian_judgement", "수호신의 심판", SkillShape.Circle, unlock: 50, cooldown: 30f, mult: 5.5f, range: 0f, radius: 5f,
                new Color(1f, 0.85f, 0.5f), awakening: 2, selfStatus: StatusKind.Reflect, selfDuration: 6f, selfMagnitude: 0.2f),
            Skill("bw_taunt", "도발의 함성", SkillShape.Circle, unlock: 60, cooldown: 12f, mult: 1.2f, range: 0f, radius: 6f,
                new Color(1f, 0.55f, 0.35f), status: StatusKind.Taunt, statusDuration: 4f),
            Skill("bw_earth_rift", "대지 균열", SkillShape.Line, unlock: 70, cooldown: 12f, mult: 3.0f, range: 7f, radius: 1.0f,
                new Color(0.75f, 0.6f, 0.35f)),
        };

        public static SkillData[] CreateBladeDancerSkills() => new[]
        {
            Skill("bd_gale_slash", "질풍베기", SkillShape.Dash, unlock: 1, cooldown: 4f, mult: 1.4f, range: 4f, radius: 1.2f,
                new Color(0.55f, 0.85f, 1f)),
            Skill("bd_whirl_dance", "회오리춤", SkillShape.Circle, unlock: 5, cooldown: 6f, mult: 1.1f, range: 0f, radius: 2.5f,
                new Color(1f, 0.8f, 0.35f)),
            Skill("bd_falling_petal", "낙화일섬", SkillShape.SingleTarget, unlock: 10, cooldown: 8f, mult: 2.2f, range: 3f, radius: 0f,
                new Color(1f, 0.45f, 0.6f)),
            Skill("bd_wind_cleave", "바람가르기", SkillShape.Line, unlock: 15, cooldown: 5f, mult: 1.5f, range: 6f, radius: 0.8f,
                new Color(0.6f, 1f, 0.9f)),
            Skill("bd_heaven_storm", "천풍난무", SkillShape.Circle, unlock: 20, cooldown: 14f, mult: 3.0f, range: 0f, radius: 3f,
                new Color(1f, 0.55f, 0.85f)),
            Skill("bd_bloom", "만개", SkillShape.Circle, unlock: 30, cooldown: 25f, mult: 4.0f, range: 0f, radius: 3f,
                new Color(1f, 0.7f, 0.85f), awakening: 1, selfStatus: StatusKind.AttackSpeedUp, selfDuration: 10f, selfMagnitude: 0.2f),
            Skill("bd_blade_prison", "칼날 감옥", SkillShape.Circle, unlock: 40, cooldown: 14f, mult: 1.8f, range: 0f, radius: 2.8f,
                new Color(1f, 0.6f, 0.7f), status: StatusKind.Root, statusDuration: 1.5f),
            Skill("bd_petal_dance", "천화난무", SkillShape.ChainDash, unlock: 50, cooldown: 30f, mult: 2.0f, range: 4f, radius: 1.2f,
                new Color(1f, 0.55f, 0.75f), awakening: 2, count: 3),
            Skill("bd_afterimage", "잔영 베기", SkillShape.Line, unlock: 60, cooldown: 9f, mult: 2.6f, range: 8f, radius: 0.8f,
                new Color(0.7f, 0.85f, 1f), echoDelay: 0.5f, echoMult: 0.3f),
            Skill("bd_storm_dance", "폭풍 검무", SkillShape.Circle, unlock: 70, cooldown: 16f, mult: 3.8f, range: 0f, radius: 3.5f,
                new Color(0.6f, 1f, 0.9f)),
        };

        public static SkillData[] CreateAstromancerSkills() => new[]
        {
            Skill("as_etch_star", "별 새기기", SkillShape.GroundCircle, unlock: 1, cooldown: 2.5f, mult: 0.8f, range: 7f, radius: 1.2f,
                new Color(1f, 0.92f, 0.55f), starFlash: true),
            Skill("as_meteor", "유성 낙하", SkillShape.GroundCircle, unlock: 5, cooldown: 7f, mult: 1.6f, range: 7f, radius: 2.2f,
                new Color(1f, 0.6f, 0.35f)),
            Skill("as_constellation", "성좌 잇기", SkillShape.Line, unlock: 10, cooldown: 6f, mult: 1.4f, range: 7f, radius: 1.0f,
                new Color(0.75f, 0.6f, 1f), starFlash: true),
            Skill("as_comet_tail", "혜성 꼬리", SkillShape.Line, unlock: 15, cooldown: 7f, mult: 1.7f, range: 9f, radius: 0.8f,
                new Color(0.55f, 0.85f, 1f)),
            Skill("as_supernova", "초신성", SkillShape.GroundCircle, unlock: 20, cooldown: 16f, mult: 2.6f, range: 7f, radius: 3f,
                new Color(1f, 0.95f, 0.75f)),
            Skill("as_star_eye", "별의 눈", SkillShape.GroundCircle, unlock: 30, cooldown: 25f, mult: 3.5f, range: 7f, radius: 3f,
                new Color(0.85f, 0.8f, 1f), awakening: 1, selfStatus: StatusKind.CooldownDown, selfDuration: 10f, selfMagnitude: 0.3f),
            Skill("as_gravity_nebula", "중력 성운", SkillShape.GroundCircle, unlock: 40, cooldown: 15f, mult: 1.6f, range: 7f, radius: 2.8f,
                new Color(0.6f, 0.5f, 1f), status: StatusKind.Slow, statusDuration: 3f, statusMagnitude: 0.5f),
            Skill("as_meteor_shower", "유성우", SkillShape.MultiFall, unlock: 50, cooldown: 30f, mult: 1.5f, range: 7f, radius: 4f,
                new Color(1f, 0.65f, 0.4f), duration: 2f, awakening: 2, count: 4),
            Skill("as_starlight_veil", "별빛 장막", SkillShape.Blink, unlock: 60, cooldown: 18f, mult: 0.15f, range: 4f, radius: 0f,
                new Color(0.7f, 0.85f, 1f), duration: 4f, move: 6f),
            Skill("as_galaxy_burst", "은하 폭발", SkillShape.Circle, unlock: 70, cooldown: 15f, mult: 3.5f, range: 0f, radius: 3.5f,
                new Color(0.7f, 0.55f, 1f), status: StatusKind.Knockback, statusDuration: 0.2f, statusMagnitude: 3f),
        };

        public static SkillData[] CreateTrackerSkills() => new[]
        {
            Skill("tr_weak_mark", "약점 표식", SkillShape.SingleTarget, unlock: 1, cooldown: 6f, mult: 0.7f, range: 8f, radius: 0f,
                new Color(1f, 0.4f, 0.3f), status: StatusKind.Mark, statusDuration: 8f, statusMagnitude: 0.3f),
            Skill("tr_snare", "가시 덫", SkillShape.Trap, unlock: 5, cooldown: 8f, mult: 1.4f, range: 6f, radius: 1.8f,
                new Color(0.85f, 0.7f, 0.35f), duration: 15f),
            Skill("tr_pierce", "관통 사격", SkillShape.Line, unlock: 10, cooldown: 7f, mult: 1.9f, range: 9f, radius: 0.7f,
                new Color(0.6f, 1f, 0.6f)),
            Skill("tr_rapid_fire", "연발 사격", SkillShape.SingleTarget, unlock: 15, cooldown: 6f, mult: 2.35f, range: 9f, radius: 0f,
                new Color(1f, 0.8f, 0.4f)),
            Skill("tr_arrow_rain", "화살비", SkillShape.GroundCircle, unlock: 20, cooldown: 14f, mult: 2.0f, range: 8f, radius: 3f,
                new Color(0.7f, 0.9f, 0.5f)),
            Skill("tr_hunter_instinct", "사냥꾼의 직감", SkillShape.SingleTarget, unlock: 30, cooldown: 25f, mult: 3.2f, range: 9f, radius: 0f,
                new Color(1f, 0.85f, 0.4f), awakening: 1, selfStatus: StatusKind.CritUp, selfDuration: 10f, selfMagnitude: 0.15f),
            Skill("tr_binding_snare", "속박 올가미", SkillShape.Trap, unlock: 40, cooldown: 12f, mult: 1.4f, range: 6f, radius: 2f,
                new Color(0.95f, 0.75f, 0.3f), status: StatusKind.Root, statusDuration: 2.5f, duration: 15f),
            Skill("tr_sky_barrage", "천공 폭격", SkillShape.GroundCircle, unlock: 50, cooldown: 30f, mult: 5.0f, range: 8f, radius: 4f,
                new Color(1f, 0.6f, 0.3f), status: StatusKind.Slow, statusDuration: 3f, statusMagnitude: 0.3f, awakening: 2),
            Skill("tr_retreat_shot", "후퇴 사격", SkillShape.BackDash, unlock: 60, cooldown: 12f, mult: 1.6f, range: 9f, radius: 4f,
                new Color(0.7f, 0.95f, 0.6f), move: 5f),
            Skill("tr_blast_arrow", "폭발 화살", SkillShape.SingleBlast, unlock: 70, cooldown: 10f, mult: 2.8f, range: 9f, radius: 2f,
                new Color(1f, 0.5f, 0.3f)),
        };

        public static SkillData[] CreateWellkeeperSkills() => new[]
        {
            Skill("wk_purify", "정화의 빛", SkillShape.SingleTarget, unlock: 1, cooldown: 3f, mult: 1.5f, range: 7f, radius: 0f,
                new Color(1f, 1f, 0.7f)),
            Skill("wk_well", "치유의 샘", SkillShape.HealingWell, unlock: 5, cooldown: 14f, mult: 0.25f, range: 0f, radius: 3f,
                new Color(0.4f, 1f, 0.7f), duration: 6f, tick: 0.5f),
            Skill("wk_tide_spear", "물살 창", SkillShape.Line, unlock: 10, cooldown: 6f, mult: 1.6f, range: 7f, radius: 0.7f,
                new Color(0.35f, 0.75f, 1f), wellEmpowered: true),
            Skill("wk_blessing", "샘의 축복", SkillShape.Blessing, unlock: 15, cooldown: 16f, mult: 1.5f, range: 0f, radius: 6f,
                new Color(0.6f, 0.95f, 1f), status: StatusKind.AttackUp, statusDuration: 8f, statusMagnitude: 0.25f),
            Skill("wk_abyss_whirl", "심연의 소용돌이", SkillShape.GroundCircle, unlock: 20, cooldown: 14f, mult: 2.4f, range: 7f, radius: 2.5f,
                new Color(0.25f, 0.5f, 0.9f), wellEmpowered: true),
            Skill("wk_well_avatar", "샘의 화신", SkillShape.Circle, unlock: 30, cooldown: 25f, mult: 3.0f, range: 0f, radius: 3.5f,
                new Color(0.4f, 1f, 0.8f), duration: 12f, tick: 0.5f, awakening: 1, wellHeal: 0.25f, follow: true),
            Skill("wk_judgement_chain", "심판의 사슬", SkillShape.SingleTarget, unlock: 40, cooldown: 14f, mult: 1.8f, range: 7f, radius: 0f,
                new Color(0.8f, 0.95f, 1f), status: StatusKind.Stun, statusDuration: 1.2f, wellEmpowered: true),
            Skill("wk_tidal_wave", "대해일", SkillShape.Line, unlock: 50, cooldown: 30f, mult: 5.5f, range: 9f, radius: 2f,
                new Color(0.3f, 0.7f, 1f), awakening: 2, healFraction: 0.15f),
            Skill("wk_droplet_chain", "물방울 연쇄", SkillShape.Chain, unlock: 60, cooldown: 10f, mult: 1.6f, range: 7f, radius: 5f,
                new Color(0.5f, 0.9f, 1f), count: 2),
            Skill("wk_life_wave", "생명의 물결", SkillShape.Circle, unlock: 70, cooldown: 18f, mult: 2.8f, range: 0f, radius: 4f,
                new Color(0.5f, 1f, 0.7f), healFraction: 0.2f),
        };

        // ---------- monsters ----------

        /// <summary>이끼 들판 Lv.1~3 — the standard monster at Lv.1.</summary>
        public static CharacterData CreateMossBlob(ItemData[] items = null) =>
            Species("MossBlob", "이끼방울", 1, 1f, 1f, 1f, move: 2.85f, range: 1.3f, interval: 1.4f,
                new Color(0.42f, 0.72f, 0.36f), 0.8f, CreateMossLoot(items ?? CreateItems()));

        /// <summary>가시 덤불 Lv.10~13.</summary>
        public static CharacterData CreateThornshell(ItemData[] items = null) =>
            Species("Thornshell", "가시껍질", 10, 1f, 1f, 1.1f, move: 2.6f, range: 1.4f, interval: 1.6f,
                new Color(0.78f, 0.5f, 0.3f), 1.05f, CreateThornshellLoot(items ?? CreateItems()));

        /// <summary>수정 협곡 Lv.24~26: slow, tanky, hits hard.</summary>
        public static CharacterData CreateCrystalGolem(ItemData[] items = null) =>
            Species("CrystalGolem", "뒤틀린 수정골렘", 24, 1.15f, 1.05f, 1.15f, move: 2.4f, range: 1.6f, interval: 1.8f,
                new Color(0.45f, 0.75f, 0.95f), 1.25f, CreateGolemLoot(items ?? CreateItems()));

        /// <summary>
        /// GDD §6: the 27 field species in level order — 3 per region, each covering a third of its levels
        /// (<see cref="HuntingGrounds.SpeciesIndex"/>, base level = <see cref="HuntingGrounds.SpeciesBaseLevel"/>). Stats sit
        /// on <see cref="MonsterCurve"/> × a per-species shape and are rescaled to each spot's level at runtime.
        /// </summary>
        public static CharacterData[] CreateFieldSpecies(ItemData[] items = null)
        {
            items = items ?? CreateItems();
            var loot = CreateRegionLoots(items);
            int L(int index) => HuntingGrounds.SpeciesBaseLevel(index);
            var all = new[]
            {
                // 1구역 해오름 평원
                CreateMossBlob(items),
                Species("GrassRat", "풀숲 들쥐", L(1), 0.85f, 0.85f, 0.8f, move: 3.2f, range: 1.2f, interval: 1.1f,
                    new Color(0.62f, 0.52f, 0.36f), 0.7f, loot[0]),
                Species("MossTortoise", "이끼 거북", L(2), 0.86f, 0.64f, 1.15f, move: 2.2f, range: 1.4f, interval: 1.8f,
                    new Color(0.33f, 0.55f, 0.34f), 1.0f, loot[0]),
                CreateThornshell(items),
                Species("BrambleWolf", "덤불 늑대", L(4), 0.9f, 1.0f, 0.85f, move: 3.4f, range: 1.5f, interval: 1.2f,
                    new Color(0.55f, 0.45f, 0.4f), 0.95f, loot[1]),
                Species("ThornSprite", "가시 정령", L(5), 0.8f, 1.05f, 0.9f, move: 3f, range: 1.6f, interval: 1.3f,
                    new Color(0.85f, 0.42f, 0.56f), 0.85f, loot[1]),
                Species("CrystalBeetle", "수정 갑충", L(6), 1f, 1f, 1.15f, move: 2.7f, range: 1.4f, interval: 1.5f,
                    new Color(0.5f, 0.8f, 0.9f), 0.9f, loot[2]),
                CreateCrystalGolem(items),
                Species("CanyonWarden", "협곡 파수꾼", L(8), 1.1f, 1.15f, 1.05f, move: 2.8f, range: 1.8f, interval: 1.6f,
                    new Color(0.6f, 0.5f, 0.85f), 1.15f, loot[2]),
                // 2구역 안개 저지대
                Species("MarshToad", "늪 두꺼비", L(9), 1.1f, 0.9f, 1f, move: 2.6f, range: 1.4f, interval: 1.5f,
                    new Color(0.45f, 0.6f, 0.4f), 0.95f, loot[3]),
                Species("MistWraith", "안개 망령", L(10), 0.8f, 1.15f, 0.85f, move: 3.3f, range: 1.7f, interval: 1.3f,
                    new Color(0.75f, 0.85f, 0.9f), 1f, loot[3]),
                Species("BogSerpent", "수렁 뱀", L(11), 0.95f, 1.1f, 0.95f, move: 3.1f, range: 1.8f, interval: 1.4f,
                    new Color(0.3f, 0.5f, 0.45f), 1.05f, loot[3]),
                Species("AshHyena", "잿빛 하이에나", L(12), 0.85f, 1.05f, 0.85f, move: 3.6f, range: 1.4f, interval: 1.1f,
                    new Color(0.6f, 0.55f, 0.5f), 0.9f, loot[4]),
                Species("CinderScorpion", "잿불 전갈", L(13), 1f, 1.1f, 1.1f, move: 2.9f, range: 1.6f, interval: 1.4f,
                    new Color(0.8f, 0.45f, 0.3f), 1f, loot[4]),
                Species("AshGolem", "재 골렘", L(14), 1.2f, 1.05f, 1.2f, move: 2.3f, range: 1.7f, interval: 1.8f,
                    new Color(0.45f, 0.42f, 0.4f), 1.25f, loot[4]),
                // 3구역 서리불 고원
                Species("FrostWolf", "서리 늑대", L(15), 0.9f, 1.05f, 0.9f, move: 3.5f, range: 1.5f, interval: 1.2f,
                    new Color(0.8f, 0.88f, 0.95f), 1f, loot[5]),
                Species("BlizzardSprite", "눈보라 정령", L(16), 0.8f, 1.15f, 0.85f, move: 3.2f, range: 1.9f, interval: 1.3f,
                    new Color(0.6f, 0.8f, 1f), 0.9f, loot[5]),
                Species("GlacierGiant", "빙하 거인", L(17), 0.99f, 1.1f, 1.2f, move: 2.3f, range: 2f, interval: 1.9f,
                    new Color(0.55f, 0.75f, 0.9f), 1.35f, loot[5]),
                Species("LavaSalamander", "용암 도롱뇽", L(18), 0.95f, 1.1f, 0.95f, move: 3f, range: 1.5f, interval: 1.3f,
                    new Color(0.95f, 0.4f, 0.2f), 0.95f, loot[6]),
                Species("FlameBat", "화염 박쥐", L(19), 0.8f, 1.15f, 0.8f, move: 3.6f, range: 1.6f, interval: 1.1f,
                    new Color(0.9f, 0.3f, 0.25f), 0.8f, loot[6]),
                Species("ObsidianGolem", "흑요석 골렘", L(20), 1f, 1.1f, 1.25f, move: 2.2f, range: 1.8f, interval: 1.9f,
                    new Color(0.2f, 0.18f, 0.25f), 1.3f, loot[6]),
                // 4구역 균열 변경
                Species("RuinSentinel", "유적 수호병", L(21), 1.05f, 1f, 1.15f, move: 2.7f, range: 1.7f, interval: 1.5f,
                    new Color(0.8f, 0.75f, 0.55f), 1.05f, loot[7]),
                Species("CursedKnight", "저주받은 기사", L(22), 1f, 1.15f, 1.05f, move: 3f, range: 1.8f, interval: 1.4f,
                    new Color(0.4f, 0.35f, 0.5f), 1.1f, loot[7]),
                Species("AncientStatue", "고대 석상", L(23), 1.25f, 1.05f, 1.25f, move: 2.1f, range: 1.9f, interval: 2f,
                    new Color(0.7f, 0.68f, 0.6f), 1.35f, loot[7]),
                Species("RiftHound", "균열 사냥개", L(24), 0.9f, 1.1f, 0.9f, move: 3.6f, range: 1.5f, interval: 1.1f,
                    new Color(0.6f, 0.3f, 0.75f), 0.95f, loot[8]),
                Species("VoidDevourer", "공허 포식자", L(25), 1.05f, 1.15f, 1f, move: 3f, range: 1.8f, interval: 1.4f,
                    new Color(0.3f, 0.15f, 0.4f), 1.15f, loot[8]),
                Species("AbyssWatcher", "심연의 감시자", L(26), 1.2f, 1.15f, 1.2f, move: 2.4f, range: 2.1f, interval: 1.8f,
                    new Color(0.55f, 0.25f, 0.85f), 1.35f, loot[8]),
            };
            foreach (var d in all) d.LootTable = loot[HuntingGrounds.RegionOf(d.Level)];
            return all;
        }

        /// <summary>
        /// One loot table per region (index = region) dropping that region's item tier. Every hunting ground uses the same
        /// item chance and grade odds (<see cref="FieldItemChance"/>, <see cref="FieldGradeWeights"/>); only the items differ.
        /// </summary>
        public static LootTableData[] CreateRegionLoots(ItemData[] items)
        {
            items = items ?? CreateItems();
            var loots = new LootTableData[HuntingGrounds.Regions.Length];
            loots[0] = CreateMossLoot(items);
            loots[1] = CreateThornshellLoot(items);
            loots[2] = CreateGolemLoot(items);
            for (int r = 3; r < loots.Length; r++)
            {
                int k = r - 3;
                loots[r] = Loot($"loot_region{r + 1}", ByTier(items, r + 1), itemChance: FieldItemChance, grades: FieldGradeWeights,
                    goldMin: 3000 + 1250 * k, goldMax: 5000 + 2000 * k, shardChance: FieldShardChance, shardMin: 1, shardMax: 1);
            }
            return loots;
        }

        private static CharacterData Species(string assetName, string displayName, int level, float hpShape, float atkShape, float defShape,
            float move, float range, float interval, Color color, float scale, LootTableData loot)
        {
            var d = Body(assetName, displayName, hp: Mathf.Round(MonsterCurve.Health(level) * hpShape),
                atk: Mathf.Round(MonsterCurve.Attack(level) * atkShape * 10f) / 10f,
                def: Mathf.Round(MonsterCurve.Defense(level) * defShape * 10f) / 10f, crit: 0.05f, critMult: 1.5f,
                move: move, range: range, interval: interval, color, scale);
            d.Level = level;
            d.ExpReward = MonsterCurve.Exp(level);
            d.LootTable = loot;
            d.AggroRange = 4f; // inside a 7 m spot: only the nearest few notice the player (hits still provoke, MonsterBrain)
            d.LeashRange = 12f;
            return d;
        }

        /// <summary>수정 협곡 (Lv.20~30).</summary>
        public static LootTableData CreateGolemLoot(ItemData[] items) =>
            Loot("loot_crystal_golem", ByTier(items, 3), itemChance: FieldItemChance, grades: FieldGradeWeights,
                goldMin: 2000, goldMax: 3500, shardChance: FieldShardChance, shardMin: 1, shardMax: 1);

        // ---------- raid (GDD §9) ----------

        /// <summary>균열군주 모르겐 — first raid, tuned for a Lv.30 party of five (companions wear no gear).</summary>
        /// <summary>
        /// 레이드 실전 밸런스 (RaidBalanceSimTests): the first tuning (HP 58,000 · 공격 96) assumed a party with no gear and
        /// fell in ~30 s once the player wore field gear and companions wore 매직 gear. These scales lift Morgen — and with
        /// it every higher boss, which follow Morgen along <see cref="MonsterCurve"/> — to a ~3 minute fight with real danger.
        /// </summary>
        public const float RaidBossHealthScale = 12f, RaidBossAttackScale = 10f;
        public const float RaidAddHealthScale = 4f, RaidAddAttackScale = 8f;

        /// <summary>
        /// Raid boss 명중: cancels the evasion characters gain from levels (best class growth, 3 per level) so a boss doesn't
        /// miss more the higher the raid — evasion from gear and buffs still works.
        /// </summary>
        public static float RaidBossAccuracy(int level) => StatRatings.Evasion(3f * (level - 1));

        public static CharacterData CreateMorgen()
        {
            var d = Body("Morgen", "균열군주 모르겐", hp: Mathf.Round(58000f * RaidBossHealthScale), atk: Mathf.Round(96f * RaidBossAttackScale), def: 40f, crit: 0.05f, critMult: 1.5f,
                move: 3.2f, range: 2.4f, interval: 1.8f, new Color(0.42f, 0.2f, 0.55f), 1.8f);
            d.Level = 30;
            d.Stats.Accuracy = RaidBossAccuracy(30);
            d.Stats.StatusResist = 0.3f; // 기절·속박·둔화 land 70% of the time unless 상태이상 적중률 offsets it
            d.ExpReward = 0; // raid clear grants EXP instead
            d.AggroRange = 60f;
            d.LeashRange = 200f;
            return d;
        }

        /// <summary>분열체 — phase 2 add.</summary>
        public static CharacterData CreateRiftling()
        {
            var d = Body("Riftling", "분열체", hp: Mathf.Round(1700f * RaidAddHealthScale), atk: Mathf.Round(34f * RaidAddAttackScale), def: 12f, crit: 0.05f, critMult: 1.5f,
                move: 3.5f, range: 1.4f, interval: 1.2f, new Color(0.7f, 0.45f, 0.9f), 0.9f);
            d.Level = 30;
            d.ExpReward = 60;
            d.AggroRange = 30f;
            d.LeashRange = 60f;
            return d;
        }

        /// <summary>Raid set "균열군주의 잔해" (2: 치명 +5% · 4: 공속 +10%, HP +200).</summary>
        /// <summary>
        /// Raid set pieces (GDD §7.4): a 6-piece armour set per class (class-exclusive), the common accessory set
        /// 균열의 눈, and the legacy 균열군주 pieces (registered for old saves, no longer dropped).
        /// </summary>
        public static ItemData[] CreateRaidSetItems()
        {
            const float tier = RaidTierMultiplier;
            var list = new List<ItemData>
            {
                // Legacy 균열군주의 잔해 (4 pieces) — kept so saved items still resolve.
                Legacy(Helmet("set_rift_helm", "균열군주의 투구", 0, tier)),
                Legacy(Armor("set_rift_plate", "균열군주의 갑주", 0, tier)),
                Legacy(Gloves("set_rift_grip", "균열군주의 손아귀", 0, tier)),
                Legacy(Boots("set_rift_stride", "균열군주의 발걸음", 0, tier)),
            };

            // id prefix, piece names (투구, 갑옷, 바지, 어깨, 장갑, 신발)
            (ClassId cls, string set, string prefix, string[] names)[] classSets =
            {
                (ClassId.Bulwark, ItemSets.Bulwark, "set_bw",
                    new[] { "성채 수호자의 투구", "성채 수호자의 흉갑", "성채 수호자의 각반", "성채 수호자의 견갑", "성채 수호자의 건틀릿", "성채 수호자의 전투화" }),
                (ClassId.BladeDancer, ItemSets.BladeDancer, "set_bd",
                    new[] { "칼바람 머리띠", "칼바람 무희복", "칼바람 바지", "칼바람 어깨장식", "칼바람 손싸개", "칼바람 무용화" }),
                (ClassId.Astromancer, ItemSets.Astromancer, "set_am",
                    new[] { "별무리 관", "별무리 로브", "별무리 하의", "별무리 견대", "별무리 장갑", "별무리 신" }),
                (ClassId.Tracker, ItemSets.Tracker, "set_tr",
                    new[] { "추격자의 두건", "추격자의 가죽 조끼", "추격자의 바지", "추격자의 망토", "추격자의 사냥 장갑", "추격자의 장화" }),
                (ClassId.Wellkeeper, ItemSets.Wellkeeper, "set_wk",
                    new[] { "심판관의 관", "심판관의 법의", "심판관의 하의", "심판관의 견갑", "심판관의 장갑", "심판관의 신" }),
            };
            foreach (var (cls, set, prefix, n) in classSets)
            {
                var pieces = new[]
                {
                    Helmet($"{prefix}_helm", n[0], 0, tier),
                    Armor($"{prefix}_armor", n[1], 0, tier),
                    Pants($"{prefix}_pants", n[2], 0, tier),
                    Shoulder($"{prefix}_shoulder", n[3], 0, tier),
                    Gloves($"{prefix}_gloves", n[4], 0, tier),
                    Boots($"{prefix}_boots", n[5], 0, tier),
                };
                foreach (var p in pieces)
                {
                    p.SetId = set;
                    p.ClassExclusive = true;
                    p.RequiredClass = cls;
                    list.Add(p);
                }
            }

            foreach (var p in new[]
            {
                Necklace("set_eye_necklace", "균열의 눈 목걸이", 0, tier),
                Ring("set_eye_ring", "균열의 눈 반지", 0, tier),
                Bracelet("set_eye_bracelet", "균열의 눈 팔찌", 0, tier),
            })
            {
                p.SetId = ItemSets.RiftEye;
                list.Add(p);
            }

            // Later raids (Lv.45 · 60 · 75 · 90): their own class sets + accessory set, named after the set.
            string[] prefixes = { "bw", "bd", "am", "tr", "wk" };
            string[][] nouns =
            {
                new[] { "투구", "흉갑", "각반", "견갑", "건틀릿", "전투화" },
                new[] { "머리띠", "무희복", "바지", "어깨장식", "손싸개", "무용화" },
                new[] { "관", "로브", "하의", "견대", "장갑", "신" },
                new[] { "두건", "가죽 조끼", "바지", "망토", "사냥 장갑", "장화" },
                new[] { "관", "법의", "하의", "견갑", "장갑", "신" },
            };
            for (int raid = 1; raid < ItemSets.RaidCount; raid++)
            {
                float mult = RaidTierMultipliers[raid];
                var sets = ItemSets.ClassSetsOf(raid);
                var names = ItemSets.SetNamesOf(raid);
                for (int c = 0; c < sets.Length; c++)
                {
                    string pre = $"set_r{raid + 1}_{prefixes[c]}";
                    var n = nouns[c];
                    var pieces = new[]
                    {
                        Helmet($"{pre}_helm", $"{names[c]} {n[0]}", 0, mult),
                        Armor($"{pre}_armor", $"{names[c]} {n[1]}", 0, mult),
                        Pants($"{pre}_pants", $"{names[c]} {n[2]}", 0, mult),
                        Shoulder($"{pre}_shoulder", $"{names[c]} {n[3]}", 0, mult),
                        Gloves($"{pre}_gloves", $"{names[c]} {n[4]}", 0, mult),
                        Boots($"{pre}_boots", $"{names[c]} {n[5]}", 0, mult),
                    };
                    foreach (var p in pieces)
                    {
                        p.ItemLevel = RaidLevel(raid);
                        p.SetId = sets[c];
                        p.ClassExclusive = true;
                        p.RequiredClass = (ClassId)c;
                        list.Add(p);
                    }
                }
                string acc = names[sets.Length];
                foreach (var p in new[]
                {
                    Necklace($"set_r{raid + 1}_eye_necklace", $"{acc} 목걸이", 0, mult),
                    Ring($"set_r{raid + 1}_eye_ring", $"{acc} 반지", 0, mult),
                    Bracelet($"set_r{raid + 1}_eye_bracelet", $"{acc} 팔찌", 0, mult),
                })
                {
                    p.ItemLevel = RaidLevel(raid);
                    p.SetId = ItemSets.AccessorySetOf(raid);
                    list.Add(p);
                }
            }
            return list.ToArray();
        }

        /// <summary>
        /// Raid set main-stat multiplier per raid (Lv.30 · 45 · 60 · 75 · 90). Raids drop only 전설 / 신화; a 전설 raid piece
        /// equals a 영웅 field piece of its level (Lv.30 = 4구간; later raids interpolate the field tiers), and the class
        /// set's 공격력 / 방어력 bonuses lift a worn set to between 영웅 and 전설.
        /// </summary>
        public static readonly float[] RaidTierMultipliers =
            { RaidTierMultiplier, 1.97f * RaidLegendaryAnchor, 2.23f * RaidLegendaryAnchor, 2.5f * RaidLegendaryAnchor, 2.77f * RaidLegendaryAnchor };

        /// <summary>Raid gear is anchored on 전설 (the lowest raid grade): 고급 main ×1.35 ÷ 전설 ×2.0.</summary>
        public const float RaidLegendaryAnchor = 1.35f / 2f;

        /// <summary>
        /// Raid boss for raid <paramref name="index"/> (0 = 모르겐). Later bosses are 모르겐 moved up the monster curve to their
        /// level, times a per-boss shape (HP / 공격 / 방어).
        /// </summary>
        public static CharacterData CreateRaidBoss(int index)
        {
            if (index <= 0) return CreateMorgen();
            (string asset, string name, float hp, float atk, float def, float move, float range, float interval, Color color, float scale)[] bosses =
            {
                default,
                ("Iselda", "늪안개 마녀 이셀다", 1.1f, 1.45f, 0.95f, 3.4f, 5.5f, 1.6f, new Color(0.35f, 0.65f, 0.55f), 1.7f),
                ("Hargrim", "서리불 거인 하르그림", 1.15f, 1.5f, 1.05f, 2.9f, 2.8f, 2f, new Color(0.65f, 0.85f, 1f), 2.1f),
                ("Akraon", "고대 수호자 아크라온", 1.3f, 2.4f, 1.15f, 3.2f, 2.6f, 1.8f, new Color(0.85f, 0.75f, 0.45f), 2f),
                ("Belzar", "심연 군주 벨자르", 1.4f, 2.6f, 1.1f, 3.3f, 2.6f, 1.7f, new Color(0.45f, 0.2f, 0.7f), 2.1f),
            };
            var b = bosses[index];
            int level = RaidLevel(index);
            var m = CreateMorgen();
            var d = Body(b.asset, b.name, hp: Mathf.Round(m.Stats.MaxHealth * MonsterCurve.Health(level) / MonsterCurve.Health(30) * b.hp),
                atk: Mathf.Round(m.Stats.Attack * MonsterCurve.Attack(level) / MonsterCurve.Attack(30) * b.atk),
                def: Mathf.Round(m.Stats.Defense * MonsterCurve.Defense(level) / MonsterCurve.Defense(30) * b.def), crit: 0.05f, critMult: 1.5f,
                move: b.move, range: b.range, interval: b.interval, b.color, b.scale);
            Object.DestroyImmediate(m);
            d.Level = level;
            d.Stats.Accuracy = RaidBossAccuracy(level);
            d.Stats.StatusResist = 0.3f + 0.05f * index;
            d.ExpReward = 0;
            d.AggroRange = 60f;
            d.LeashRange = 200f;
            return d;
        }

        /// <summary>The add a raid boss summons in phase 2 (0 = 분열체), scaled like its boss.</summary>
        public static CharacterData CreateRaidAdd(int index)
        {
            if (index <= 0) return CreateRiftling();
            (string asset, string name, Color color)[] adds =
            {
                default,
                ("BogLeech", "늪 거머리", new Color(0.3f, 0.45f, 0.35f)),
                ("FrostWisp", "서리불 정령", new Color(0.7f, 0.9f, 1f)),
                ("RuinWarden", "유적 파수병", new Color(0.75f, 0.68f, 0.5f)),
                ("VoidSpawn", "공허 분열체", new Color(0.5f, 0.25f, 0.75f)),
            };
            var a = adds[index];
            int level = RaidLevel(index);
            var r = CreateRiftling();
            var d = Body(a.asset, a.name, hp: Mathf.Round(r.Stats.MaxHealth * MonsterCurve.Health(level) / MonsterCurve.Health(30)),
                atk: Mathf.Round(r.Stats.Attack * MonsterCurve.Attack(level) / MonsterCurve.Attack(30)),
                def: Mathf.Round(r.Stats.Defense * MonsterCurve.Defense(level) / MonsterCurve.Defense(30)), crit: 0.05f, critMult: 1.5f,
                move: 3.5f, range: 1.4f, interval: 1.2f, a.color, 0.9f);
            d.Level = level;
            d.ExpReward = r.ExpReward;
            d.AggroRange = r.AggroRange;
            d.LeashRange = r.LeashRange;
            Object.DestroyImmediate(r);
            return d;
        }

        /// <summary>Entry level of raid <paramref name="index"/>: 30, 45, 60, 75, 90.</summary>
        public static int RaidLevel(int index) => 30 + 15 * index;

        /// <summary>Lv.30 raid gear main-stat multiplier: 전설 raid piece = 4구간 영웅 piece (1.45 × 56/54.4 × 1.6/2.0 ≈ 1.77 × 1.35/2).</summary>
        public const float RaidTierMultiplier = 1.77f * RaidLegendaryAnchor;

        private static ItemData Legacy(ItemData d)
        {
            d.SetId = ItemSets.RiftLord;
            return d;
        }

        /// <summary>
        /// Field gear (GDD §7): per tier, every class has an exclusive weapon + offhand, and 9 common pieces.
        /// Tier 1 이끼 들판 (Lv1~9), 2 가시 덤불 (Lv10~19), 3 수정 협곡 (Lv20~30), 4 안개 늪 … 9 균열의 심연 (one per region). Older ids are kept for saves.
        /// </summary>
        public static ItemData[] CreateItems()
        {
            var list = new List<ItemData>();
            string[][] names =
            {
                //            망치            대방패            곡검            단검          지팡이          성도         활            화살통        홀           성수병
                new[] { "이끼돌 망치", "물결 방패", "파편날", "파편 단검", "별가지 지팡이", "낡은 성도", "순례자 단궁", "가죽 화살통", "샘물 홀", "샘물 성수병" },
                new[] { "가시철 망치", "등껍질 대방패", "가시덩굴 곡검", "가시 단검", "덤불뿌리 지팡이", "엉겅퀴 성도", "덩굴 장궁", "가시 화살통", "덤불꽃 홀", "이슬 성수병" },
                new[] { "수정핵 망치", "결정 성벽방패", "수정날 곡검", "결정 단검", "공명석 지팡이", "수정 성도", "수정현 장궁", "결정 화살통", "공명 홀", "수정 성수병" },
                // 4 안개 늪 · 5 잿빛 황무지 · 6 서리 고원 · 7 용암 균열지 · 8 고대 유적 · 9 균열의 심연
                new[] { "수렁 망치", "늪거북 대방패", "안개날 곡검", "물안개 단검", "늪버들 지팡이", "안개 성도", "갈대 장궁", "늪가죽 화살통", "안개꽃 홀", "늪샘 성수병" },
                new[] { "잿불 망치", "잿빛 대방패", "재바람 곡검", "잿불 단검", "잿가지 지팡이", "재의 성도", "잿빛 장궁", "잿불 화살통", "잿빛 홀", "재샘 성수병" },
                new[] { "서리 망치", "빙벽 대방패", "서리날 곡검", "얼음 단검", "눈꽃 지팡이", "서리별 성도", "서리현 장궁", "얼음 화살통", "서리꽃 홀", "얼음샘 성수병" },
                new[] { "흑요석 망치", "용암 대방패", "불꽃날 곡검", "흑요석 단검", "용암핵 지팡이", "불씨 성도", "화염 장궁", "용암 화살통", "불꽃 홀", "불씨 성수병" },
                new[] { "고대 석망치", "유적 수호방패", "고대 곡검", "유적 단검", "현자의 지팡이", "고대 성도", "유적 장궁", "고대 화살통", "유적 홀", "고대 성수병" },
                new[] { "심연 망치", "공허 대방패", "심연날 곡검", "공허 단검", "심연 지팡이", "공허 성도", "심연 장궁", "공허 화살통", "심연 홀", "공허 성수병" },
            };
            string[][] ids =
            {
                new[] { "wpn_mossstone_hammer", "off_tide_shield", "wpn_shard_blade", "off_shard_dagger", "wpn_star_rod", "off_old_chart", "wpn_pilgrim_shortbow", "off_leather_quiver", "wpn_spring_scepter", "off_spring_flask" },
                new[] { "wpn_thornsteel_hammer", "off_shell_towershield", "wpn_thornvine_sabre", "off_thorn_dagger", "wpn_brushroot_staff", "off_thistle_chart", "wpn_vine_longbow", "off_thorn_quiver", "wpn_thornbloom_scepter", "off_dew_flask" },
                new[] { "wpn_crystalcore_hammer", "off_crystal_rampart", "wpn_crystal_sabre", "off_crystal_dagger", "wpn_resonance_staff", "off_crystal_chart", "wpn_crystal_longbow", "off_crystal_quiver", "wpn_resonance_scepter", "off_crystal_flask" },
                TierIds(4), TierIds(5), TierIds(6), TierIds(7), TierIds(8), TierIds(9),
            };
            string[][] common =
            {
                new[] { "hlm_moss_hood", "이끼 두건", "arm_pilgrim_coat", "순례자 외투", "glv_wind_gloves", "바람결 장갑", "bts_trail_boots", "길잡이 장화",
                        "shd_moss_mantle", "이끼 어깨덮개", "nck_spring_drop", "샘물방울 목걸이", "rng_ember_ring", "잔불 반지", "brc_spring_band", "샘물 팔찌",
                        "pnt_moss_trousers", "이끼천 바지" },
                new[] { "hlm_shell_helm", "등껍질 투구", "arm_vine_mail", "엮은 덩굴 갑옷", "glv_thorn_guards", "가시 손가리개", "bts_brush_boots", "덤불걸음 장화",
                        "shd_shell_pauldron", "등껍질 견갑", "nck_redthorn", "붉은 가시 목걸이", "rng_thornflower", "꽃가시 반지", "brc_thornvine", "가시덩굴 팔찌",
                        "pnt_vine_greaves", "엮은 덩굴 각반" },
                new[] { "hlm_crystal_helm", "결정 투구", "arm_crystal_plate", "수정판 갑주", "glv_crystal_gauntlet", "수정 건틀릿", "bts_echo_boots", "메아리 장화",
                        "shd_crystal_pauldron", "결정 견갑", "nck_resonance", "공명석 목걸이", "rng_crystalheart", "수정심 반지", "brc_resonance", "공명석 팔찌",
                        "pnt_crystal_cuisses", "수정 경갑 바지" },
                CommonTier(4, "늪안개 두건", "늪가죽 갑옷", "수렁 장갑", "늪지 장화", "갈대 어깨덮개", "안개구슬 목걸이", "늪비취 반지", "갈대 팔찌", "늪가죽 바지"),
                CommonTier(5, "잿빛 투구", "잿빛 사슬갑옷", "잿불 장갑", "재걸음 장화", "잿빛 견갑", "잿불 목걸이", "잿빛 반지", "재 팔찌", "잿빛 각반"),
                CommonTier(6, "서리 투구", "빙판 갑주", "서리 건틀릿", "눈길 장화", "서리 견갑", "눈꽃 목걸이", "서리심 반지", "얼음 팔찌", "서리 경갑 바지"),
                CommonTier(7, "흑요석 투구", "용암 갑주", "화염 건틀릿", "용암걸음 장화", "흑요석 견갑", "불씨 목걸이", "용암심 반지", "흑요석 팔찌", "용암 각반"),
                CommonTier(8, "고대 투구", "유적 갑주", "고대 건틀릿", "유적 장화", "고대 견갑", "고대 인장 목걸이", "유적 반지", "고대 팔찌", "유적 경갑 바지"),
                CommonTier(9, "심연 투구", "공허 갑주", "심연 건틀릿", "공허걸음 장화", "심연 견갑", "심연의 눈 목걸이", "공허 반지", "심연 팔찌", "공허 각반"),
            };
            for (int t = 0; t < FieldItemTiers; t++)
            {
                int tier = t + 1;
                float mult = TierMultipliers[t];
                var n = names[t];
                var id = ids[t];
                // 방벽수
                list.Add(ClassGear(id[0], n[0], ItemSlotType.Weapon, tier, mult, ClassId.Bulwark, "hammer", ItemStat.Attack, 7f, 1.6f));
                list.Add(ClassGear(id[1], n[1], ItemSlotType.Offhand, tier, mult, ClassId.Bulwark, "tower_shield", ItemStat.Defense, 8f, 1.6f));
                // 칼날무희
                list.Add(ClassGear(id[2], n[2], ItemSlotType.Weapon, tier, mult, ClassId.BladeDancer, "sabre", ItemStat.Attack, 7f, 1.8f));
                list.Add(ClassGear(id[3], n[3], ItemSlotType.Offhand, tier, mult, ClassId.BladeDancer, "dagger", ItemStat.AttackSpeedPct, 4f, 0.1f));
                // 별자리술사
                list.Add(ClassGear(id[4], n[4], ItemSlotType.Weapon, tier, mult, ClassId.Astromancer, "staff", ItemStat.Attack, 9f, 2.2f));
                list.Add(ClassGear(id[5], n[5], ItemSlotType.Offhand, tier, mult, ClassId.Astromancer, "star_chart", ItemStat.Crit, 20f, 0.6f));
                // 추적자
                list.Add(ClassGear(id[6], n[6], ItemSlotType.Weapon, tier, mult, ClassId.Tracker, "bow", ItemStat.Attack, 8.5f, 2.1f));
                list.Add(ClassGear(id[7], n[7], ItemSlotType.Offhand, tier, mult, ClassId.Tracker, "quiver", ItemStat.Crit, 25f, 0.6f));
                // 샘지기
                list.Add(ClassGear(id[8], n[8], ItemSlotType.Weapon, tier, mult, ClassId.Wellkeeper, "scepter", ItemStat.Attack, 6f, 1.5f));
                list.Add(ClassGear(id[9], n[9], ItemSlotType.Offhand, tier, mult, ClassId.Wellkeeper, "flask", ItemStat.HealPowerPct, 4f, 0.15f));

                var c = common[t];
                list.Add(Helmet(c[0], c[1], tier, mult));
                list.Add(Armor(c[2], c[3], tier, mult));
                list.Add(Gloves(c[4], c[5], tier, mult));
                list.Add(Boots(c[6], c[7], tier, mult));
                list.Add(Shoulder(c[8], c[9], tier, mult));
                list.Add(Necklace(c[10], c[11], tier, mult));
                list.Add(Ring(c[12], c[13], tier, mult));
                list.Add(Bracelet(c[14], c[15], tier, mult));
                list.Add(Pants(c[16], c[17], tier, mult));
            }
            return list.ToArray();
        }

        /// <summary>Main-stat multiplier per hunting-ground tier (1구간 … 3구간).</summary>
        public static readonly float[] TierMultipliers = { 1f, 1.15f, 1.3f, 1.45f, 1.6f, 1.75f, 1.9f, 2.05f, 2.2f };

        /// <summary>Ids of a generated class-gear tier (4+), in the same order as the tier 1–3 lists.</summary>
        private static string[] TierIds(int tier) => new[]
        {
            $"wpn_t{tier}_hammer", $"off_t{tier}_tower_shield", $"wpn_t{tier}_sabre", $"off_t{tier}_dagger", $"wpn_t{tier}_staff",
            $"off_t{tier}_star_chart", $"wpn_t{tier}_longbow", $"off_t{tier}_quiver", $"wpn_t{tier}_scepter", $"off_t{tier}_flask",
        };

        /// <summary>Common-gear id / name pairs of a tier (4+): 투구 · 갑옷 · 장갑 · 신발 · 어깨 · 목걸이 · 반지 · 팔찌 · 바지.</summary>
        private static string[] CommonTier(int tier, string helm, string armor, string gloves, string boots, string shoulder, string necklace,
            string ring, string bracelet, string pants) => new[]
        {
            $"hlm_t{tier}", helm, $"arm_t{tier}", armor, $"glv_t{tier}", gloves, $"bts_t{tier}", boots, $"shd_t{tier}", shoulder,
            $"nck_t{tier}", necklace, $"rng_t{tier}", ring, $"brc_t{tier}", bracelet, $"pnt_t{tier}", pants,
        };

        /// <summary>Fixed level of a field tier's items: the region's first level (이끼 들판 1, 가시 덤불 10, 수정 협곡 20 …).</summary>
        public static int FieldItemLevel(int tier) =>
            HuntingGrounds.Regions[Mathf.Clamp(tier, 1, HuntingGrounds.Regions.Length) - 1].MinLevel;

        /// <summary>Field item tiers: one per hunting region (1 이끼 들판 … 9 균열의 심연).</summary>
        public static int FieldItemTiers => TierMultipliers.Length;

        // Common-gear stat rules (GDD §7.2). 갑옷 방어력 8 (+1.6/Lv) and a reference weapon 공격력 8 (+2/Lv) anchor the ratios.
        public const float ArmorDefBase = 8f, ArmorDefPerLevel = 1.6f, WeaponAtkBase = 8f, WeaponAtkPerLevel = 2f;

        private static ItemData Helmet(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Helmet, tier, mult, ItemStat.MaxHealth, 30f, 8f, ItemStat.Defense, ArmorDefBase * 0.3f, ArmorDefPerLevel * 0.3f, pool);

        private static ItemData Armor(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Armor, tier, mult, ItemStat.Defense, ArmorDefBase, ArmorDefPerLevel, ItemStat.Defense, 0f, 0f, pool);

        /// <summary>바지: 방어력 = 갑옷의 75%, no second main stat.</summary>
        private static ItemData Pants(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Pants, tier, mult, ItemStat.Defense, ArmorDefBase * 0.75f, ArmorDefPerLevel * 0.75f, ItemStat.Defense, 0f, 0f, pool);

        private static ItemData Gloves(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Gloves, tier, mult, ItemStat.Attack, WeaponAtkBase * 0.15f, WeaponAtkPerLevel * 0.15f,
                ItemStat.Defense, ArmorDefBase * 0.3f, ArmorDefPerLevel * 0.3f, pool);

        private static ItemData Boots(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Boots, tier, mult, ItemStat.MaxHealth, 20f, 6f, ItemStat.Defense, ArmorDefBase * 0.3f, ArmorDefPerLevel * 0.3f, pool);

        private static ItemData Shoulder(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Shoulder, tier, mult, ItemStat.Evasion, 10f, 0.4f, ItemStat.MaxHealth, 15f, 4f, pool);

        private static ItemData Necklace(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Necklace, tier, mult, ItemStat.MaxHealth, 20f, 6f, ItemStat.Accuracy, 20f, 1f, pool);

        private static ItemData Ring(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Ring, tier, mult, ItemStat.Crit, 15f, 0.5f, ItemStat.Attack, WeaponAtkBase * 0.15f, WeaponAtkPerLevel * 0.15f, pool);

        private static ItemData Bracelet(string id, string name, int tier, float mult, params ItemStat[] pool) =>
            Gear(id, name, ItemSlotType.Bracelet, tier, mult, ItemStat.Evasion, 10f, 0.4f, ItemStat.Defense, ArmorDefBase * 0.1f, ArmorDefPerLevel * 0.1f, pool);

        private static ItemData Gear(string id, string name, ItemSlotType slot, int tier, float mult, ItemStat main, float mainBase, float mainPer,
            ItemStat sub, float subBase, float subPer, ItemStat[] pool)
        {
            if (pool == null || pool.Length == 0) pool = SlotPool(slot);
            var d = Item(id, name, name.Length > 2 ? name.Substring(name.Length - 2) : name, slot, main, mainBase, mainPer, pool);
            d.SubStat = sub;
            d.SubBase = subBase;
            d.SubPerLevel = subPer;
            d.Tier = tier;
            d.TierMultiplier = mult;
            d.ItemLevel = tier > 0 ? FieldItemLevel(tier) : RaidLevel(0);
            return d;
        }

        private static ItemData ClassGear(string id, string name, ItemSlotType slot, int tier, float mult, ClassId cls, string icon,
            ItemStat main, float mainBase, float mainPer, params ItemStat[] pool)
        {
            if (pool == null || pool.Length == 0) pool = ClassPool(cls, slot);
            var d = Gear(id, name, slot, tier, mult, main, mainBase, mainPer, ItemStat.Defense, 0f, 0f, pool);
            d.ClassExclusive = true;
            d.RequiredClass = cls;
            d.IconKey = icon;
            return d;
        }

        /// <summary>GDD §7.3 regular option pools (세부 능력치) for common gear and set pieces.</summary>
        public static ItemStat[] SlotPool(ItemSlotType slot)
        {
            switch (slot)
            {
                case ItemSlotType.Helmet:
                    return new[] { ItemStat.MaxHealth, ItemStat.Defense, ItemStat.SkillDefense, ItemStat.CritResist, ItemStat.StatusResistPct, ItemStat.MaxMana };
                case ItemSlotType.Armor:
                    return new[] { ItemStat.MaxHealth, ItemStat.Defense, ItemStat.BasicDefense, ItemStat.SkillDefense, ItemStat.CritResist, ItemStat.MaxHealthPct };
                case ItemSlotType.Pants:
                    return new[] { ItemStat.MaxHealth, ItemStat.Defense, ItemStat.Evasion, ItemStat.BasicEvasion, ItemStat.BasicCritResist, ItemStat.StatusResistPct };
                case ItemSlotType.Shoulder:
                    return new[] { ItemStat.MaxHealth, ItemStat.Evasion, ItemStat.SkillEvasion, ItemStat.SkillCritResist, ItemStat.Defense };
                case ItemSlotType.Gloves:
                    return new[] { ItemStat.Attack, ItemStat.Crit, ItemStat.BasicCrit, ItemStat.AttackSpeedPct, ItemStat.Accuracy, ItemStat.BasicAccuracy };
                case ItemSlotType.Boots:
                    return new[] { ItemStat.MoveSpeedPct, ItemStat.Evasion, ItemStat.MaxHealth, ItemStat.StatusDurationReductionPct, ItemStat.Defense };
                case ItemSlotType.Necklace:
                    return new[] { ItemStat.Crit, ItemStat.SkillCrit, ItemStat.Accuracy, ItemStat.SkillAccuracy, ItemStat.MaxMana, ItemStat.HealPowerPct, ItemStat.HealingReceivedPct };
                case ItemSlotType.Ring:
                    return new[] { ItemStat.Attack, ItemStat.Crit, ItemStat.Accuracy, ItemStat.Penetration, ItemStat.BasicAttackPower, ItemStat.SkillAttackPower };
                case ItemSlotType.Bracelet:
                    return new[] { ItemStat.Evasion, ItemStat.CritResist, ItemStat.PotionHealPct, ItemStat.ManaCostReductionPct, ItemStat.HealingReceivedPct };
                case ItemSlotType.Offhand:
                    return new[] { ItemStat.Defense, ItemStat.MaxHealth, ItemStat.Crit, ItemStat.Accuracy, ItemStat.MaxMana };
                default: // 무기
                    return new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.SkillAttackPower, ItemStat.Crit, ItemStat.Accuracy, ItemStat.Penetration, ItemStat.AttackSpeedPct };
            }
        }

        /// <summary>Class weapon / offhand pools: each class's own flavour of 세부 능력치.</summary>
        public static ItemStat[] ClassPool(ClassId cls, ItemSlotType slot)
        {
            bool weapon = slot == ItemSlotType.Weapon;
            switch (cls)
            {
                case ClassId.Bulwark:
                    return weapon
                        ? new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.Penetration, ItemStat.Accuracy, ItemStat.Defense, ItemStat.MaxHealth }
                        : new[] { ItemStat.Defense, ItemStat.MaxHealth, ItemStat.BasicDefense, ItemStat.SkillDefense, ItemStat.CritResist, ItemStat.StatusResistPct };
                case ClassId.BladeDancer:
                    return weapon
                        ? new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.BasicCrit, ItemStat.AttackSpeedPct, ItemStat.Penetration, ItemStat.Accuracy }
                        : new[] { ItemStat.Attack, ItemStat.BasicCrit, ItemStat.Crit, ItemStat.Accuracy, ItemStat.BasicAttackPower };
                case ClassId.Astromancer:
                    return weapon
                        ? new[] { ItemStat.Attack, ItemStat.SkillAttackPower, ItemStat.SkillCrit, ItemStat.SkillAccuracy, ItemStat.CastSpeedPct, ItemStat.Penetration }
                        : new[] { ItemStat.SkillAttackPower, ItemStat.SkillCrit, ItemStat.MaxMana, ItemStat.CastSpeedPct, ItemStat.Crit };
                case ClassId.Tracker:
                    return weapon
                        ? new[] { ItemStat.Attack, ItemStat.BasicAttackPower, ItemStat.Crit, ItemStat.BasicAccuracy, ItemStat.AttackSpeedPct, ItemStat.Penetration }
                        : new[] { ItemStat.Attack, ItemStat.BasicAccuracy, ItemStat.AttackSpeedPct, ItemStat.MoveSpeedPct, ItemStat.BasicCrit };
                default: // 샘지기
                    return weapon
                        ? new[] { ItemStat.Attack, ItemStat.SkillAttackPower, ItemStat.HealPowerPct, ItemStat.SkillAccuracy, ItemStat.CastSpeedPct, ItemStat.MaxMana }
                        : new[] { ItemStat.HealPowerPct, ItemStat.MaxMana, ItemStat.MaxHealth, ItemStat.ManaCostReductionPct, ItemStat.HealingReceivedPct };
            }
        }

        /// <summary>Items of one hunting-ground tier (loot tables drop only their own tier).</summary>
        public static ItemData[] ByTier(ItemData[] items, int tier)
        {
            var result = new List<ItemData>();
            foreach (var i in items) if (i != null && i.Tier == tier) result.Add(i);
            return result.Count > 0 ? result.ToArray() : items; // older/custom lists without tiers: everything
        }

        /// <summary>필드 장비 드롭: 처치당 5%, 모든 사냥터 동일.</summary>
        public const float FieldItemChance = 0.05f;
        /// <summary>필드 장비 등급 (노말 50.5 · 매직 30 · 고급 10 · 영웅 5 · 전설 3 · 신화 1.5), 모든 사냥터 동일.</summary>
        public static float[] FieldGradeWeights => new[] { 50.5f, 30f, 10f, 5f, 3f, 1.5f };

        /// <summary>이끼 들판 (Lv.1~9).</summary>
        public static LootTableData CreateMossLoot(ItemData[] items) =>
            Loot("loot_moss_blob", ByTier(items, 1), itemChance: FieldItemChance, grades: FieldGradeWeights,
                goldMin: 150, goldMax: 400, shardChance: FieldShardChance, shardMin: 1, shardMax: 1);

        /// <summary>가시 덤불 (Lv.10~19).</summary>
        public static LootTableData CreateThornshellLoot(ItemData[] items) =>
            Loot("loot_thornshell", ByTier(items, 2), itemChance: FieldItemChance, grades: FieldGradeWeights,
                goldMin: 600, goldMax: 1250, shardChance: FieldShardChance, shardMin: 1, shardMax: 1);

        private static ItemData Item(string id, string name, string shortName, ItemSlotType slot, ItemStat main,
            float mainBase, float perLevel, params ItemStat[] pool)
        {
            var d = ScriptableObject.CreateInstance<ItemData>();
            d.name = id;
            d.Id = id;
            d.DisplayName = name;
            d.ShortName = shortName;
            d.SlotType = slot;
            d.MainStat = main;
            d.MainBase = mainBase;
            d.MainPerLevel = perLevel;
            d.OptionPool = pool;
            return d;
        }

        /// <summary>파편 조각: every hunting ground the same — 1 piece per ~150 kills (100~200).</summary>
        public const float FieldShardChance = 1f / 150f;

        private static LootTableData Loot(string assetName, ItemData[] items, float itemChance, float[] grades,
            int goldMin, int goldMax, float shardChance, int shardMin, int shardMax)
        {
            var t = ScriptableObject.CreateInstance<LootTableData>();
            t.name = assetName;
            t.ItemRolls = 1;
            t.ItemChance = itemChance;
            t.GradeWeights = grades;
            t.GoldMin = goldMin;
            t.GoldMax = goldMax;
            t.ShardChance = shardChance;
            t.ShardMin = shardMin;
            t.ShardMax = shardMax;
            t.Entries = new LootTableData.Entry[items.Length];
            for (int i = 0; i < items.Length; i++) t.Entries[i] = new LootTableData.Entry { Item = items[i], Weight = 1f };
            return t;
        }

        // ---------- builders ----------

        private static ClassData Class(ClassId id, string displayName, string role, ClassMechanic mechanic, CharacterData body,
            float atk, float def, float hp, float mana, float manaPer, float acc, float eva, float heal, float healPer, bool ranged,
            SkillData[] skills)
        {
            var c = ScriptableObject.CreateInstance<ClassData>();
            c.name = id.ToString();
            c.Id = id;
            c.DisplayName = displayName;
            c.Role = role;
            c.Mechanic = mechanic;
            c.Body = body;
            c.AttackPerLevel = atk;
            c.DefensePerLevel = def;
            c.HealthPerLevel = hp;
            c.BaseMana = mana;
            c.ManaPerLevel = manaPer;
            c.AccuracyPerLevel = acc;
            c.EvasionPerLevel = eva;
            c.BaseHealPower = heal;
            c.HealPowerPerLevel = healPer;
            c.RangedBasicAttack = ranged;
            c.Skills = skills;
            return c;
        }

        private static CharacterData Body(string assetName, string displayName, float hp, float atk, float def, float crit,
            float critMult, float move, float range, float interval, Color color, float scale)
        {
            var d = ScriptableObject.CreateInstance<CharacterData>();
            d.name = assetName;
            d.DisplayName = displayName;
            d.Stats = new CombatStats
            {
                MaxHealth = hp, Attack = atk, Defense = def, CritChance = crit, CritMultiplier = critMult,
                MoveSpeed = move, AttackRange = range, AttackInterval = interval,
            };
            d.PlaceholderColor = color;
            d.Scale = scale;
            return d;
        }

        private static SkillData Skill(string id, string displayName, SkillShape shape, int unlock, float cooldown, float mult,
            float range, float radius, Color color, float bonus = 0f,
            StatusKind status = StatusKind.None, float statusDuration = 0f, float statusMagnitude = 0f,
            float duration = 0f, float tick = 0.5f, bool starFlash = false, bool wellEmpowered = false,
            int awakening = 0, StatusKind selfStatus = StatusKind.None, float selfDuration = 0f, float selfMagnitude = 0f,
            float wellHeal = 0f, int count = 1, float move = 0f, float echoDelay = 0f, float echoMult = 0f,
            float healFraction = 0f, bool follow = false)
        {
            var s = ScriptableObject.CreateInstance<SkillData>();
            s.name = id;
            s.Id = id;
            s.DisplayName = displayName;
            s.Shape = shape;
            s.UnlockLevel = unlock;
            s.Cooldown = cooldown;
            s.DamageMultiplier = mult;
            s.BonusMultiplier = bonus;
            s.Range = range;
            s.Radius = radius;
            s.Status = status;
            s.StatusDuration = statusDuration;
            s.StatusMagnitude = statusMagnitude;
            s.Duration = duration;
            s.TickInterval = tick;
            s.StarFlash = starFlash;
            s.WellEmpowered = wellEmpowered;
            s.AwakeningStage = awakening;
            s.SelfStatus = selfStatus;
            s.SelfStatusDuration = selfDuration;
            s.SelfStatusMagnitude = selfMagnitude;
            s.WellHeal = wellHeal;
            s.Count = count;
            s.MoveDistance = move;
            s.EchoDelay = echoDelay;
            s.EchoMultiplier = echoMult;
            s.AllyHealFraction = healFraction;
            s.FollowOwner = follow;
            s.EffectColor = color;
            return s;
        }
    }
}
