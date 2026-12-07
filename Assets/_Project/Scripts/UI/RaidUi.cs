using System.Collections.Generic;
using System.Text;
using ProjectJ.Core.Raid;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Raid entry window: boss summary, party, weekly reward limit, rewards, enter button.</summary>
    internal sealed class RaidEntryPanel
    {
        private readonly GameObject _root;
        private readonly Text _body;
        private readonly Button _enter;
        private readonly Text _enterLabel, _title;
        private readonly Image[] _tabBg = new Image[RaidCatalog.Count];
        private readonly Text[] _tabText = new Text[RaidCatalog.Count];

        public bool IsOpen => _root.activeSelf;

        public RaidEntryPanel(RectTransform canvas)
        {
            var dim = NewImage("RaidEntryPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.06f, 0.11f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200f, 800f));

            _title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(_title.rectTransform, new Vector2(0f, 1f), new Vector2(400f, -55f), new Vector2(740f, 70f));
            _title.supportRichText = true;

            // One tab per raid (Lv.30 · 45 · 60 · 75 · 90).
            for (int i = 0; i < RaidCatalog.Count; i++)
            {
                int index = i;
                var tab = NewButton(frame, $"RaidTab{i}", "", 22, Color.white, () => Select(index));
                Anchor(tab.background.rectTransform, new Vector2(0f, 1f), new Vector2(130f + i * 235f, -130f), new Vector2(220f, 64f));
                tab.label.supportRichText = true;
                _tabBg[i] = tab.background;
                _tabText[i] = tab.label;
            }

            var close = NewButton(frame, "RaidEntryClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));

            _body = NewText("Body", frame, 24, TextAnchor.UpperLeft);
            var rt = _body.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(60f, -180f);
            rt.sizeDelta = new Vector2(1080f, 460f);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.supportRichText = true;

            var enter = NewButton(frame, "RaidEnter", "입장", 36, new Color(0.55f, 0.3f, 0.8f), OnEnter);
            Anchor(enter.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 75f), new Vector2(420f, 84f));
            _enter = enter.button;
            _enterLabel = enter.label;
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (!open) return;
            // Open on the highest raid the character can enter.
            var boot = PrototypeBootstrap.Instance;
            var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (boot != null && boot.Raid != null && progression != null)
                boot.Raid.Select(Mathf.Max(0, RaidCatalog.HighestFor(progression.Level)));
            Refresh();
        }

        private void Select(int index)
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || boot.Raid == null) return;
            boot.Raid.Select(index);
            Refresh();
        }

        private void Refresh()
        {
            var boot = PrototypeBootstrap.Instance;
            var raid = boot != null ? boot.Raid : null;
            if (raid == null) return;

            var def = raid.Current;
            var boss = raid.BossOf(raid.Selected);
            var add = raid.AddOf(raid.Selected);
            string bossName = boss != null ? boss.DisplayName : "?";
            _title.text = $"레이드 · {bossName} <size=22><color=#AAAAAA>{def.Place}</color></size>";
            for (int i = 0; i < _tabBg.Length; i++)
            {
                var b = raid.BossOf(i);
                _tabBg[i].color = i == raid.Selected ? new Color(0.55f, 0.3f, 0.8f) : new Color(0.2f, 0.18f, 0.26f);
                _tabText[i].text = $"Lv.{RaidCatalog.All[i].Level}\n<size=16>{(b != null ? b.DisplayName.Split(' ')[b.DisplayName.Split(' ').Length - 1] : "?")}</size>";
            }

            var sb = new StringBuilder();
            sb.Append($"입장 레벨 Lv.{raid.RequiredLevel}+  ·  파티: 나 + AI 동료 4명 (나머지 직업, 같은 레벨)\n");
            var me = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            if (me != null && me.Class != null)
            {
                int entry = GearBalance.PowerScore(GearBalance.RaidOverwhelmPower(me.Class.Id, raid.RequiredLevel, false));
                int mastery = GearBalance.PowerScore(GearBalance.RaidOverwhelmPower(me.Class.Id, raid.RequiredLevel, true));
                int mine = GearBalance.PowerScore(me);
                float scale = GearBalance.RaidHazardScale(me, raid.RequiredLevel);
                string mineColor = mine >= mastery ? "#8CFF8C" : mine >= entry ? "#FFFFFF" : "#FF8C78";
                sb.Append($"권장 전투력 <b>{entry:N0}</b> <size=18><color=#AAAAAA>(전설 2 + 영웅 +8 · 각성)</color></size>  ·  압도 <b>{mastery:N0}</b> <size=18><color=#AAAAAA>(신화 2 + 전설 +8 · 각성)</color></size>  ·  " +
                          $"내 전투력 <color={mineColor}><b>{mine:N0}</b></color>  →  패턴 피해 <color={mineColor}>{Mathf.RoundToInt(scale * 100f)}%</color>\n");
            }
            sb.Append($"<color=#AAAAAA>쓰러지면 레이드가 끝날 때까지 부활하지 않습니다 · 패턴 피해는 최대 HP 비례 (압도하면 감소) · 제한 시간 {Mathf.RoundToInt(raid.TimeLimit / 60f)}분</color>\n\n");
            sb.Append("<b>패턴</b>\n");
            sb.Append("1페이즈 — 위협 수치가 가장 높은 대상을 공격 (방벽수 위협 ×6 · 30% 넘게 앞서야 대상 교체 · 방벽수 도발) · <color=#FF7766>붉은 원</color> 균열 강타\n");
            sb.Append($"2페이즈 (HP 70%) — <color=#C78CFF>보라 장판</color>이 파티원 발밑에 · {def.AddText}\n");
            string pulse = "";
            if (me != null && me.Class != null)
            {
                int kill = GearBalance.PowerScore(GearBalance.RaidPulseKillPower(me.Class.Id, raid.RequiredLevel));
                int safe = GearBalance.PowerScore(GearBalance.RaidPulseSafePower(me.Class.Id, raid.RequiredLevel));
                int percent = Mathf.RoundToInt(GearBalance.RaidPulseBandDeathChance * 100f);
                float chance = GearBalance.RaidPulseDeathChance(me, raid.RequiredLevel);
                string mine = chance >= 1f ? " (내 전투력: 즉사)" : chance > 0f ? $" (내 전투력: {percent}% 즉사)" : "";
                pulse = $" · <color=#FF7766><b>전투력 {kill:N0} 미만 즉사 · {safe:N0} 미만 {percent}% 확률 즉사</b>{mine}</color>";
            }
            sb.Append($"3페이즈 (HP 35%) — 피할 수 없는 파멸 파동{pulse} · 60초 후 광폭화 (피해 ×1.5)\n\n");

            int remaining = raid.Lockout.Remaining;
            if (def.Special != RaidSpecial.None)
                sb.Append($"<color=#FFD25A>특수 패턴 · {def.SpecialName}</color> — {def.SpecialText}\n");
            sb.Append("\n");
            var sets = Core.Items.ItemSets.SetNamesOf(raid.Selected);
            sb.Append($"<b>이번 주 보상</b> <size=20><color=#AAAAAA>(모든 레이드 합산)</color></size>  <color=#FFD25A>{remaining}/{raid.Lockout.ClearsPerWeek}회 남음</color>");
            sb.Append($"  <color=#AAAAAA>(초기화 {raid.Lockout.NextReset:M월 d일} 월요일 00:00)</color>\n");
            sb.Append($"골드 {raid.RewardGold:N0} · 파편 조각 {raid.RewardShards} · <color=#E39CFF>균열 핵 {raid.RewardCores}</color> · ");
            sb.Append($"<color=#FFD25A>강화 주문서 {raid.RewardScrolls}장</color> <size=18><color=#AAAAAA>(1인 3 · 2인 7 · 3인 10 · 4인 15, 종류·받는 사람 무작위)</color></size> · ");
            sb.Append($"EXP {raid.RewardExp:N0} · 세트 장비 {RaidController.SetItemsPerClear}개 (각각) — 직업 세트 70% · {sets[sets.Length - 1]} 30% ({GradeOdds(raid.SetGradeWeights)})\n");
            sb.Append($"<color=#AAAAAA>직업 세트: {string.Join(" · ", sets, 0, sets.Length - 1)}</color>\n");
            sb.Append($"<color=#AAAAAA>버프 물약 2등급 ×{raid.RewardGrade2Potions} · 1등급 {raid.RewardGrade1Chance * 100f:0}% 확률</color>");
            sb.Append($"\n<color=#8FD3FF>코스튬 · 탈것 · 펫 뽑기권 각 {Core.Cosmetics.CosmeticRules.RaidTicketReward}장</color>");
            _body.text = sb.ToString();

            bool can = raid.CanStart(out var why);
            _enter.interactable = can;
            _enterLabel.text = can ? "입장" : remaining <= 0 ? "이번 주 완료"
                : why != null && why.StartsWith("Lv.") ? $"Lv.{raid.RequiredLevel} 필요" : "입장 불가";
        }

        private void OnEnter()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot != null && boot.Raid != null && boot.Raid.Begin()) SetOpen(false);
        }

        /// <summary>"고급 55% / 영웅 30% / …" from a grade weight table (zero weights skipped).</summary>
        private static string GradeOdds(float[] weights)
        {
            float total = 0f;
            foreach (var w in weights) total += Mathf.Max(0f, w);
            if (total <= 0f) return "-";
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < weights.Length && i < Core.Items.ItemGrades.Count; i++)
            {
                if (weights[i] <= 0f) continue;
                var g = (Core.Items.ItemGrade)i;
                parts.Add($"<color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(g))}>{Core.Items.ItemGrades.DisplayName(g)}</color> {weights[i] / total * 100f:0.#}%");
            }
            return string.Join(" / ", parts);
        }
    }

    /// <summary>In-raid overlay: boss bar with phase marks, timer, party frames, countdown, abandon, result window.</summary>
    internal sealed class RaidOverlay
    {
        private const int PartyRows = 4;

        private readonly GameObject _root, _result;
        private readonly Image _bossFill;
        private readonly Text _bossText, _timer, _countdown, _resultTitle, _resultBody;
        private readonly (GameObject row, Text name, Image fill)[] _party = new (GameObject, Text, Image)[PartyRows];

        public RaidOverlay(RectTransform canvas)
        {
            var root = NewRect("RaidOverlay", canvas);
            Stretch(root);
            _root = root.gameObject;

            // Boss bar (top centre) with 70% / 35% phase marks.
            var bar = NewImage("BossBar", root, new Color(0f, 0f, 0f, 0.7f)).rectTransform;
            // Offset right so it clears the player HP frame (top-left).
            Anchor(bar, new Vector2(0.5f, 1f), new Vector2(110f, -85f), new Vector2(760f, 34f));
            _bossFill = NewImage("Fill", bar, new Color(0.75f, 0.25f, 0.55f));
            Stretch(_bossFill.rectTransform, 3f);
            _bossFill.type = Image.Type.Filled;
            _bossFill.fillMethod = Image.FillMethod.Horizontal;
            foreach (float mark in new[] { BossPhaseRules.PhaseTwoAt, BossPhaseRules.PhaseThreeAt })
            {
                var tick = NewImage("PhaseMark", bar, new Color(1f, 1f, 1f, 0.85f)).rectTransform;
                tick.anchorMin = tick.anchorMax = new Vector2(mark, 0.5f);
                tick.sizeDelta = new Vector2(4f, 44f);
            }
            _bossText = NewText("BossText", root, 28, TextAnchor.MiddleCenter);
            Anchor(_bossText.rectTransform, new Vector2(0.5f, 1f), new Vector2(110f, -45f), new Vector2(900f, 40f));
            AddOutline(_bossText);
            _bossText.supportRichText = true;

            _timer = NewText("Timer", root, 26, TextAnchor.MiddleLeft);
            Anchor(_timer.rectTransform, new Vector2(0.5f, 1f), new Vector2(600f, -85f), new Vector2(160f, 40f));
            AddOutline(_timer);

            var abandon = NewButton(root, "RaidAbandon", "포기", 28, new Color(0.45f, 0.2f, 0.2f, 0.9f), () =>
            {
                var raid = Raid;
                if (raid != null) raid.Abandon();
            });
            Anchor(abandon.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -60f), new Vector2(140f, 56f));

            // Party frames (left, under the toasts).
            for (int i = 0; i < PartyRows; i++)
            {
                float y = -470f - i * 56f;
                var row = NewRect($"PartyRow{i}", root);
                Anchor(row, new Vector2(0f, 1f), new Vector2(40f + 150f, y), new Vector2(300f, 50f));
                var name = NewText("Name", row, 22, TextAnchor.MiddleLeft);
                Anchor(name.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(300f, 26f));
                name.supportRichText = true;
                AddOutline(name);
                var bg = NewImage("Bar", row, new Color(0f, 0f, 0f, 0.6f)).rectTransform;
                Anchor(bg, new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(300f, 16f));
                var fill = NewImage("Fill", bg, new Color(0.35f, 0.85f, 0.4f));
                Stretch(fill.rectTransform, 2f);
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                _party[i] = (row.gameObject, name, fill);
            }

            _countdown = NewText("Countdown", root, 120, TextAnchor.MiddleCenter);
            Anchor(_countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(400f, 200f));
            AddOutline(_countdown);

            // Result window.
            var dim = NewImage("RaidResult", root, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _result = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.06f, 0.11f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 560f));
            _resultTitle = NewText("Title", frame, 60, TextAnchor.MiddleCenter);
            Anchor(_resultTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(800f, 90f));
            _resultBody = NewText("Body", frame, 30, TextAnchor.UpperCenter);
            Anchor(_resultBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(800f, 240f));
            _resultBody.supportRichText = true;
            var back = NewButton(frame, "RaidLeave", "돌아가기", 34, new Color(0.3f, 0.45f, 0.75f), () =>
            {
                var raid = Raid;
                if (raid != null) raid.Leave();
            });
            Anchor(back.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(360f, 80f));

            _root.SetActive(false);
        }

        private static RaidController Raid => PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.Raid : null;

        public void Tick()
        {
            var raid = Raid;
            bool active = raid != null && raid.IsActive;
            if (_root.activeSelf != active) _root.SetActive(active);
            if (!active) return;

            var boss = raid.Boss;
            if (boss != null)
            {
                _bossFill.fillAmount = boss.HealthFraction;
                var ai = raid.BossAI;
                string phase = ai != null ? $"{(int)ai.Phase}페이즈" : "";
                string enrage = ai != null && ai.IsEnraged ? "  <color=#FF5544>광폭화</color>" : "";
                _bossText.text = $"{boss.Data.DisplayName}  ·  {phase}  ·  {boss.HealthFraction * 100f:0.0}%{enrage}";
            }

            float left = Mathf.Max(0f, raid.TimeLimit - raid.Elapsed);
            _timer.text = raid.State == RaidState.Fighting ? $"{(int)(left / 60f)}:{(int)(left % 60f):00}" : "";
            _countdown.text = raid.State == RaidState.Countdown ? Mathf.CeilToInt(raid.CountdownLeft).ToString() : "";

            for (int i = 0; i < PartyRows; i++)
            {
                var member = i < raid.Companions.Count ? raid.Companions[i] : null;
                var (row, name, fill) = _party[i];
                row.SetActive(member != null);
                if (member == null) continue;
                name.text = member.IsDead ? $"{member.name}  <color=#FF7766>쓰러짐</color>" : member.name;
                fill.fillAmount = member.HealthFraction;
            }

            bool finished = raid.State == RaidState.Victory || raid.State == RaidState.Defeat;
            if (_result.activeSelf != finished) _result.SetActive(finished);
            if (finished) FillResult(raid);
        }

        private void FillResult(RaidController raid)
        {
            if (raid.State == RaidState.Defeat)
            {
                _resultTitle.text = "토벌 실패";
                _resultTitle.color = new Color(1f, 0.5f, 0.45f);
                _resultBody.text = "보상 횟수는 차감되지 않았습니다.\n장비를 강화하고 다시 도전하세요.";
                return;
            }
            _resultTitle.text = "토벌 성공!";
            _resultTitle.color = new Color(1f, 0.85f, 0.4f);
            var r = raid.LastRewards;
            if (r == null || !r.Rewarded)
            {
                _resultBody.text = "이번 주 보상 횟수를 모두 사용해 보상이 없습니다.";
                return;
            }
            var pieces = new System.Collections.Generic.List<string>();
            foreach (var it in r.Items)
                pieces.Add($"<color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(it.Grade))}>{Core.Items.ItemGrades.DisplayName(it.Grade)} {it.DisplayName}</color>");
            string item = pieces.Count > 0 ? string.Join(", ", pieces) : "-";
            var potions = new System.Collections.Generic.List<string>();
            foreach (var p in r.Potions)
            {
                var def = Core.Items.ConsumableCatalog.Find(p.Id);
                if (def != null) potions.Add($"<color=#{ColorUtility.ToHtmlStringRGB(ItemTooltips.GradeTint(def.Grade))}>{def.Name}</color> ×{p.Count}");
            }
            string potionLine = potions.Count > 0 ? $"\n획득 물약: {string.Join(", ", potions)}" : "";
            if (r.Tickets > 0) potionLine += $"\n<color=#8FD3FF>코스튬 · 탈것 · 펫 뽑기권 각 +{r.Tickets}</color>";
            var scrollParts = new List<string>();
            for (int k = 0; k < Core.Items.EnhanceScrolls.All.Length && k < r.Scrolls.Length; k++)
                if (r.Scrolls[k] > 0) scrollParts.Add($"{Core.Items.EnhanceScrolls.Category(Core.Items.EnhanceScrolls.All[k])} {r.Scrolls[k]}");
            string scrollLine = scrollParts.Count > 0 ? $"\n<color=#FFD25A>강화 주문서 +{string.Join(" · ", scrollParts)}</color>" : "";
            _resultBody.text = $"골드 +{r.Gold:N0}   파편 조각 +{r.Shards}   <color=#E39CFF>균열 핵 +{r.Cores}</color>   EXP +{r.Exp}{scrollLine}\n\n" +
                               $"획득 장비: {item}{potionLine}\n<color=#AAAAAA>남은 주간 보상 {raid.Lockout.Remaining}/{raid.Lockout.ClearsPerWeek}회</color>";
        }
    }
}
