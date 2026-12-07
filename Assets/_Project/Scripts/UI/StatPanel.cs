using System.Collections.Generic;
using ProjectJ.Core.Combat;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// Modal 능력치 window (GDD §5.2): no stat points — stats grow by level. Three tabs list every 세부 능력치 as its
    /// final value (growth + equipment + sets): 공격 / 방어 / 보조.
    /// </summary>
    internal sealed class StatPanel
    {
        private static readonly string[] TabNames = { "공격", "방어", "보조" };
        private const int RowsPerColumn = 11;

        private readonly GameObject _root;
        private readonly Text _title, _growth;
        private readonly Text[] _names = new Text[2], _values = new Text[2];
        private readonly Image[] _tabBg = new Image[TabNames.Length];
        private PlayerProgression _progression;
        private static int _tab;

        public bool IsOpen => _root.activeSelf;

        public StatPanel(RectTransform canvas)
        {
            var dim = NewImage("StatPanel", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.95f));
            Anchor(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180f, 760f));

            _title = NewText("Title", frame.transform, 38, TextAnchor.MiddleLeft);
            Anchor(_title.rectTransform, new Vector2(0f, 1f), new Vector2(430f, -50f), new Vector2(800f, 60f));
            _title.supportRichText = true;

            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                var tab = NewButton(frame.transform, $"Tab{i}", TabNames[i], 30, Color.white, () => SelectTab(index));
                Anchor(tab.background.rectTransform, new Vector2(0f, 1f), new Vector2(110f + i * 190f, -125f), new Vector2(170f, 60f));
                _tabBg[i] = tab.background;
            }

            for (int c = 0; c < 2; c++)
            {
                float x = 60f + c * 560f;
                _names[c] = NewText($"Names{c}", frame.transform, 27, TextAnchor.UpperLeft);
                Anchor(_names[c].rectTransform, new Vector2(0f, 1f), new Vector2(x + 170f, -440f), new Vector2(340f, 540f));
                _values[c] = NewText($"Values{c}", frame.transform, 27, TextAnchor.UpperRight);
                Anchor(_values[c].rectTransform, new Vector2(0f, 1f), new Vector2(x + 340f, -440f), new Vector2(200f, 540f));
                _names[c].supportRichText = _values[c].supportRichText = true;
            }

            _growth = NewText("Growth", frame.transform, 24, TextAnchor.MiddleLeft);
            Anchor(_growth.rectTransform, new Vector2(0f, 0f), new Vector2(580f, 130f), new Vector2(1080f, 50f));
            _growth.color = new Color(0.75f, 0.8f, 0.9f);

            var close = NewButton(frame.transform, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 0f), new Vector2(-110f, 60f), new Vector2(160f, 64f));

            _root.SetActive(false);
        }

        public void Bind(PlayerProgression progression) => _progression = progression;

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open) Refresh();
        }

        private void SelectTab(int tab)
        {
            _tab = tab;
            Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen || _progression == null) return;
            var progress = _progression.Progress;
            string rank = progress.Awakening > 0 ? $" 「{AwakeningCatalog.Name(_progression.Class.Id, progress.Awakening)}」" : "";
            _title.text = $"{_progression.Class.DisplayName} Lv.{progress.Level}{rank}  능력치   <size=27><color=#FFD25A>전투력 {GearBalance.PowerScore(_progression):N0}</color></size>";
            for (int i = 0; i < _tabBg.Length; i++)
                _tabBg[i].color = i == _tab ? new Color(0.25f, 0.55f, 0.95f, 0.95f) : new Color(0.22f, 0.24f, 0.3f, 0.95f);

            var rows = RowsFor(_tab, _progression);
            for (int c = 0; c < 2; c++)
            {
                var names = new System.Text.StringBuilder();
                var values = new System.Text.StringBuilder();
                for (int i = c * RowsPerColumn; i < Mathf.Min(rows.Count, (c + 1) * RowsPerColumn); i++)
                {
                    names.Append(rows[i].name).Append('\n');
                    values.Append(rows[i].value).Append('\n');
                }
                _names[c].text = names.ToString();
                _values[c].text = values.ToString();
            }

            var p = _progression.Class;
            _growth.text = $"레벨업 자동 성장: 공격력 +{p.AttackPerLevel:0.#} · 방어력 +{p.DefensePerLevel:0.#} · 최대 HP +{p.HealthPerLevel:0} · " +
                           $"최대 MP +{p.ManaPerLevel:0} · 명중 +{p.AccuracyPerLevel:0.#} · 회피 +{p.EvasionPerLevel:0.#} · " +
                           $"회복력 +{StatRatings.HealPowerRating(1f + p.HealPowerPerLevel):0}";
        }

        /// <summary>(name, value) rows of one tab: 0 공격, 1 방어, 2 보조 (HP·받는 회복량·물약 회복량 are 보조).</summary>
        internal static List<(string name, string value)> RowsFor(int tab, PlayerProgression progression)
        {
            var self = progression.GetComponent<Combatant>();
            var s = self.Stats;
            var rows = new List<(string, string)>();
            string Pct(float fraction) => $"{fraction * 100f:0.#}%";
            string Plus(float fraction) => fraction > 0f ? $"+{fraction * 100f:0.#}%" : "0%";
            void Row(string name, string value) => rows.Add((name, value));

            switch (tab)
            {
                case 0: // 공격
                    Row("공격력", $"{s.Attack:0.#}");
                    Row("일반공격력", $"+{s.BasicAttackPower:0}");
                    Row("스킬공격력", $"+{s.SkillAttackPower:0}");
                    Row("피해량 증가", Plus(s.DamageBonus));
                    Row("일반공격 피해 증가", Plus(s.BasicAttackDamage));
                    Row("스킬 피해 증가", Plus(s.SkillDamage));
                    Row("상태이상 대상 피해", Plus(s.StatusTargetDamage));
                    Row("보스 피해 증가", Plus(s.BossDamage));
                    Row("관통", $"{s.Penetration:0}");
                    Row("일반공격 방어력 무시", Pct(s.BasicArmorIgnore));
                    Row("스킬 방어력 무시", Pct(s.SkillArmorIgnore));
                    Row("일반공격 방어력 무시(수치)", $"{s.BasicPenetration:0}");
                    Row("스킬 방어력 무시(수치)", $"{s.SkillPenetration:0}");
                    Row("일반공격력 증가율", Plus(s.BasicPowerBonus));
                    Row("스킬공격력 증가율", Plus(s.SkillPowerBonus));
                    Row("PvP 공격력", Plus(s.PvpAttack));
                    Row("명중", $"{s.Accuracy * StatRatings.AccuracyPerPercent * 100f:0} <size=18>({s.Accuracy * 100f:0.#}%)</size>");
                    Row("일반공격 명중", Plus(s.BasicAccuracy));
                    Row("스킬 명중", Plus(s.SkillAccuracy));
                    Row("치명타 확률", Pct(s.CritChance));
                    Row("일반공격 치명타", Plus(s.BasicCritChance));
                    Row("스킬 치명타", Plus(s.SkillCritChance));
                    Row("치명타 피해", $"×{s.CritMultiplier:0.##}");
                    Row("극대화 확률", Pct(s.Maximize));
                    Row("공격 간격", $"{s.AttackInterval:0.00}초");
                    Row("스킬 시전 속도", Plus(s.CastSpeed));
                    Row("상태이상 적중률", Plus(s.StatusHit));
                    break;
                case 1: // 방어
                    Row("방어력", $"{s.Defense:0.#} <size=18>(피해 -{(1f - DamageCalculator.DefenseFactor(s.Defense)) * 100f:0}%)</size>");
                    Row("일반공격 방어력", $"+{s.BasicDefense:0}");
                    Row("스킬 방어력", $"+{s.SkillDefense:0}");
                    Row("일반공격 방어력 증가율", Plus(s.BasicDefenseBonus));
                    Row("스킬 방어력 증가율", Plus(s.SkillDefenseBonus));
                    Row("일반공격력 무시", $"{s.BasicAttackIgnore:0}");
                    Row("스킬공격력 무시", $"{s.SkillAttackIgnore:0}");
                    Row("공격력 무시율", Pct(s.AttackIgnore));
                    Row("PvP 방어력", Plus(s.PvpDefense));
                    Row("받는 피해 감소", Pct(s.DamageReduction));
                    Row("일반공격 받는 피해 감소", Pct(s.BasicDamageReduction));
                    Row("스킬 받는 피해 감소", Pct(s.SkillDamageReduction));
                    Row("회피", $"{s.Evasion * StatRatings.EvasionPerPercent * 100f:0} <size=18>({s.Evasion * 100f:0.#}%)</size>");
                    Row("일반공격 회피", Plus(s.BasicEvasion));
                    Row("스킬 회피", Plus(s.SkillEvasion));
                    Row("치명타 저항", Pct(s.CritResist));
                    Row("일반공격 치명타 저항", Plus(s.BasicCritResist));
                    Row("스킬 치명타 저항", Plus(s.SkillCritResist));
                    Row("치명타 피해 감소", Pct(s.CritDamageReduction));
                    Row("상태이상 저항", Pct(s.StatusResist));
                    Row("상태이상 지속시간 감소", Pct(s.StatusDurationReduction));
                    break;
                default: // 보조
                    Row("최대 HP", $"{s.MaxHealth:0}");
                    Row("HP 재생", $"{s.HpRegen * 100f:0.##}%/5초");
                    Row("받는 회복량", Plus(s.HealingReceived));
                    Row("물약 회복량", Plus(s.PotionHeal));
                    Row("HP 물약 회복량", $"+{s.PotionHealFlat:0}");
                    Row("HP 자연 회복량", $"+{s.HpRegenFlat:0}/{Core.Growth.StatFormula.NaturalRegenInterval:0}초");
                    Row("최대 MP", $"{progression.MaxMana:0}");
                    Row("MP 자연 재생", $"{progression.ManaRegen:0}/{Core.Growth.StatFormula.ManaRegenInterval:0}초");
                    Row("MP 재생", $"{s.MpRegen * 100f:0.##}%/5초");
                    Row("MP 소모 감소", Pct(s.ManaCostReduction));
                    Row("재사용 대기시간 감소", Pct(s.CooldownReduction));
                    Row("이동 속도", $"{s.MoveSpeed:0.##} m/s");
                    Row("회복력", $"{StatRatings.HealPowerRating(self.HealPower):#,0} <size=18>(×{self.HealPower:0.00})</size>");
                    Row("흡혈", Pct(s.Lifesteal));
                    Row("경험치 획득", Plus(s.ExpGain));
                    Row("골드 획득", Plus(s.GoldGain));
                    Row("아이템 드롭률", Plus(s.DropRate));
                    Row("대시 · 탈것", "<color=#777777>준비 중</color>");
                    break;
            }
            return rows;
        }
    }
}
