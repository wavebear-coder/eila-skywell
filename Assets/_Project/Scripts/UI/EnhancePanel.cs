using System;
using System.Text;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// GDD §8 enhancement window: current → next stat, success chance split into base + pity, costs vs owned,
    /// the full +1..+15 probability table, and the last result. Items are never destroyed.
    /// </summary>
    internal sealed class EnhancePanel
    {
        private static readonly Color Good = new Color(0.5f, 1f, 0.6f);
        private static readonly Color Bad = new Color(1f, 0.55f, 0.45f);

        private readonly GameObject _root;
        private readonly Text _title, _stats, _chance, _chanceDetail, _cost, _result, _table;
        private readonly Button _attempt;
        private readonly Text _attemptLabel;

        private Inventory _bag;
        private EquipmentSet _wearer;
        private ItemInstance _item;
        private float _resultUntil;

        /// <summary>Raised after an attempt (for toasts and refreshing other panels).</summary>
        public event Action<string, Color> Message;
        public event Action Changed;

        public bool IsOpen => _root.activeSelf;

        public EnhancePanel(RectTransform canvas)
        {
            var dim = NewImage("EnhancePanel", canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.07f, 0.08f, 0.11f, 0.98f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 780f));

            var heading = NewText("Heading", frame, 40, TextAnchor.MiddleLeft);
            Anchor(heading.rectTransform, new Vector2(0f, 1f), new Vector2(250f, -50f), new Vector2(400f, 60f));
            heading.text = "장비 강화";

            var close = NewButton(frame, "EnhanceClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            _title = Label(frame, "Item", 36, new Vector2(60f, -110f), new Vector2(820f, 50f));
            _stats = Label(frame, "Stats", 32, new Vector2(60f, -170f), new Vector2(820f, 90f));
            _chance = Label(frame, "Chance", 56, new Vector2(60f, -280f), new Vector2(820f, 70f));
            _chanceDetail = Label(frame, "ChanceDetail", 24, new Vector2(60f, -355f), new Vector2(820f, 100f));
            _cost = Label(frame, "Cost", 28, new Vector2(60f, -475f), new Vector2(820f, 130f));
            _result = Label(frame, "Result", 40, new Vector2(60f, -605f), new Vector2(820f, 56f));

            var attempt = NewButton(frame, "Attempt", "강화하기", 36, new Color(0.85f, 0.55f, 0.2f), OnAttempt);
            Anchor(attempt.background.rectTransform, new Vector2(0f, 0f), new Vector2(260f, 70f), new Vector2(400f, 84f));
            _attempt = attempt.button;
            _attemptLabel = attempt.label;

            // Full probability table (GDD §8: every probability is shown).
            var tableBg = NewImage("TableBg", frame, new Color(1f, 1f, 1f, 0.05f)).rectTransform;
            tableBg.anchorMin = tableBg.anchorMax = new Vector2(1f, 1f);
            tableBg.pivot = new Vector2(1f, 1f);
            tableBg.anchoredPosition = new Vector2(-40f, -110f);
            tableBg.sizeDelta = new Vector2(440f, 630f);
            _table = Label(tableBg, "Table", 22, new Vector2(20f, -14f), new Vector2(410f, 610f));

            _root.SetActive(false);
        }

        private static Text Label(RectTransform parent, string name, int size, Vector2 topLeft, Vector2 box)
        {
            var t = NewText(name, parent, size, TextAnchor.UpperLeft);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeft;
            rt.sizeDelta = box;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        public void Open(ItemInstance item, Inventory bag, EquipmentSet wearer)
        {
            _item = item;
            _bag = bag;
            _wearer = wearer;
            _resultUntil = 0f;
            _result.text = "";
            _root.SetActive(item != null && bag != null);
            Refresh();
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open && _item != null);
            if (!open) Changed?.Invoke();
        }

        public void Tick()
        {
            if (IsOpen && _resultUntil > 0f && Time.time > _resultUntil)
            {
                _resultUntil = 0f;
                _result.text = "";
            }
        }

        private void Refresh()
        {
            if (!IsOpen || _item == null) return;
            var item = _item;
            string gradeHex = ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade));
            _title.text = $"<color=#{gradeHex}>{item.DisplayName}</color>  <size=24><color=#AAAAAA>Lv.{item.ItemLevel}</color></size>";
            _table.text = TableText(item);

            if (item.Enhance >= Enhancement.MaxLevel)
            {
                _stats.text = $"{ItemStats.Format(item.MainStat, item.EffectiveMainValue)}\n<color=#FFD25A>최대 강화 단계입니다</color>";
                _chance.text = "";
                _chanceDetail.text = "";
                _cost.text = "";
                _attempt.interactable = false;
                _attemptLabel.text = "최대 단계";
                return;
            }

            var step = Enhancement.StepFor(item.Enhance, item.ItemLevel);
            float next = ItemGenerator.Round(item.MainStat, item.MainValue * Enhancement.MainMultiplier(item.Enhance + 1));
            _stats.text = $"+{item.Enhance}  →  <color=#FFD25A>+{step.TargetLevel}</color>\n" +
                          $"{ItemStats.DisplayName(item.MainStat)} {Value(item.MainStat, item.EffectiveMainValue)}  →  " +
                          $"<color=#7CFF9A>{Value(item.MainStat, next)}</color>";
            if (item.HasSub)
            {
                float nextSub = ItemGenerator.Round(item.SubStat, item.SubValue * Enhancement.MainMultiplier(item.Enhance + 1));
                _stats.text += $"\n{ItemStats.DisplayName(item.SubStat)} {Value(item.SubStat, item.EffectiveSubValue)}  →  " +
                               $"<color=#7CFF9A>{Value(item.SubStat, nextSub)}</color>";
            }

            float chance = step.ChanceWith(item.EnhanceFailures);
            float pity = chance - step.BaseChance;
            _chance.text = $"성공 확률 <color=#FFD25A>{Pct(chance)}</color>";
            _chanceDetail.text =
                $"기본 {Pct(step.BaseChance)}" + (pity > 0.0001f ? $" + 실패 보정 {Pct(pity)} (연속 실패 {item.EnhanceFailures}회)" : "") +
                $"\n<color=#AAAAAA>실패할 때마다 +{Pct(step.PityPerFailure)} · {step.GuaranteedAfter}회 실패 후 100% · 실패해도 장비는 사라지지 않습니다</color>";

            var sb = new StringBuilder("필요 재료\n");
            sb.Append(CostLine("골드", step.Gold, _bag.Gold));
            sb.Append(CostLine("파편 조각", step.Shards, _bag.Shards));
            if (step.Cores > 0) sb.Append(CostLine("균열 핵", step.Cores, _bag.RiftCores, "(레이드 보상)"));
            _cost.text = sb.ToString();

            var can = Enhancement.CanAttempt(item, _bag);
            _attempt.interactable = can == EnhanceOutcome.Success;
            _attemptLabel.text = can == EnhanceOutcome.Success ? "강화하기" : "재료 부족";
        }

        private void OnAttempt()
        {
            if (_item == null || _bag == null) return;
            int from = _item.Enhance;
            var outcome = EnhanceService.Attempt(_item, _bag, _wearer);
            switch (outcome)
            {
                case EnhanceOutcome.Success:
                    ShowResult($"강화 성공!  +{from} → +{_item.Enhance}", Good);
                    Message?.Invoke($"강화 성공: {_item.DisplayName}", Good);
                    break;
                case EnhanceOutcome.Failed:
                    var step = Enhancement.StepFor(_item.Enhance, _item.ItemLevel);
                    ShowResult($"강화 실패…  다음 확률 {Pct(step.ChanceWith(_item.EnhanceFailures))}", Bad);
                    break;
                default:
                    ShowResult("재료가 부족합니다", Bad);
                    break;
            }
            Refresh();
            Changed?.Invoke();
        }

        private void ShowResult(string text, Color color)
        {
            _result.text = text;
            _result.color = color;
            _resultUntil = Time.time + 2.5f;
        }

        private static string TableText(ItemInstance item)
        {
            var sb = new StringBuilder("<b>단계별 확률</b>  <size=18><color=#AAAAAA>(기본 / 100%까지 실패 횟수)</color></size>\n");
            for (int lv = 0; lv < Enhancement.MaxLevel; lv++)
            {
                var s = Enhancement.StepFor(lv, item.ItemLevel);
                bool current = lv == item.Enhance;
                string line = $"+{s.TargetLevel}  {Pct(s.BaseChance)}  /  {s.GuaranteedAfter}회" + (s.Cores > 0 ? $"  · 핵 {s.Cores}" : "");
                sb.Append(current ? $"<color=#FFD25A>▶ {line}</color>\n" : $"    {line}\n");
            }
            return sb.ToString();
        }

        private static string CostLine(string name, int need, int have, string note = "")
        {
            string color = have >= need ? "#FFFFFF" : "#FF8C78";
            return $"<color={color}>{name} {need:N0}</color>  <color=#AAAAAA>(보유 {have:N0}) {note}</color>\n";
        }

        private static string Value(ItemStat stat, float v) => ItemStats.IsPercent(stat) ? $"{v:0.#}%" : $"{v:0}";

        private static string Pct(float p) => $"{p * 100f:0.#}%";
    }
}
