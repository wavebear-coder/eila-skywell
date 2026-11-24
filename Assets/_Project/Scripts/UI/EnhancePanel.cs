using System;
using System.Collections.Generic;
using System.Text;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// GDD §8 강화 탭 — opens anywhere (HUD 강화 button or the bag), no NPC. Tabs 무기 / 방어구 / 장신구 list the worn and
    /// bag equipment of that kind; the selected item shows current → next stat, success chance split into base + pity,
    /// costs (gold + that kind's 강화 주문서 + 균열 핵 from +11) and the full +1..+20 table. 강화 주문서 are made here
    /// from 파편 조각. Items are never destroyed.
    /// </summary>
    internal sealed class EnhancePanel
    {
        private static readonly Color Good = new Color(0.5f, 1f, 0.6f);
        private static readonly Color Bad = new Color(1f, 0.55f, 0.45f);
        private static readonly Color TabOn = new Color(0.85f, 0.55f, 0.2f);
        private static readonly Color TabOff = new Color(0.22f, 0.24f, 0.3f);
        private const float DetailX = 640f;

        private readonly GameObject _root;
        private readonly Text _title, _stats, _chance, _chanceDetail, _cost, _result, _table, _scrolls;
        private readonly Button _attempt;
        private readonly Text _attemptLabel;
        private readonly Image[] _tabs = new Image[3];
        private readonly ScrollList _list;
        private readonly Button _craft1, _craft10, _craftDaily;
        private readonly Text _craftDailyLabel;

        private Inventory _bag;
        private EquipmentSet _wearer;
        private ItemInstance _item;
        private EnhanceScroll _tab;
        private float _resultUntil;

        /// <summary>Raised after an attempt (for toasts and refreshing other panels).</summary>
        public event Action<string, Color> Message;
        public event Action Changed;

        public bool IsOpen => _root.activeSelf;
        public EnhanceScroll Tab => _tab;
        public ItemInstance Selected => _item;

        public EnhancePanel(RectTransform canvas)
        {
            var dim = NewImage("EnhancePanel", canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.07f, 0.08f, 0.11f, 0.98f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1800f, 860f));

            var heading = NewText("Heading", frame, 40, TextAnchor.MiddleLeft);
            Anchor(heading.rectTransform, new Vector2(0f, 1f), new Vector2(250f, -50f), new Vector2(400f, 60f));
            heading.text = "장비 강화";

            var close = NewButton(frame, "EnhanceClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            // Left column: kind tabs, item list, scrolls + crafting.
            for (int i = 0; i < EnhanceScrolls.All.Length; i++)
            {
                var kind = EnhanceScrolls.All[i];
                var tab = NewButton(frame, $"Tab{kind}", EnhanceScrolls.Category(kind), 28, TabOff, () => ShowTab(kind, null));
                Anchor(tab.background.rectTransform, new Vector2(0f, 1f), new Vector2(125f + i * 195f, -125f), new Vector2(180f, 60f));
                _tabs[i] = tab.background;
            }
            _list = new ScrollList(frame, new Vector2(-590f, 0f), new Vector2(580f, 500f));
            _scrolls = Label(frame, "Scrolls", 24, new Vector2(30f, -680f), new Vector2(580f, 70f));
            var craft1 = NewButton(frame, "Craft1", "파편 → 1장", 22, new Color(0.25f, 0.55f, 0.95f), () => Craft(1));
            Anchor(craft1.background.rectTransform, new Vector2(0f, 0f), new Vector2(125f, 55f), new Vector2(180f, 64f));
            _craft1 = craft1.button;
            var craft10 = NewButton(frame, "Craft10", "파편 → 10장", 22, new Color(0.25f, 0.55f, 0.95f), () => Craft(10));
            Anchor(craft10.background.rectTransform, new Vector2(0f, 0f), new Vector2(315f, 55f), new Vector2(180f, 64f));
            _craft10 = craft10.button;
            // 오늘의 제작: a finished scroll with no 파편, 5 a day (GDD §8).
            var daily = NewButton(frame, "CraftDaily", "오늘의 제작", 22, new Color(0.85f, 0.65f, 0.2f), CraftDaily);
            Anchor(daily.background.rectTransform, new Vector2(0f, 0f), new Vector2(505f, 55f), new Vector2(180f, 64f));
            _craftDaily = daily.button;
            _craftDailyLabel = daily.label;

            // Middle: the selected item.
            _title = Label(frame, "Item", 34, new Vector2(DetailX, -110f), new Vector2(680f, 50f));
            _stats = Label(frame, "Stats", 30, new Vector2(DetailX, -170f), new Vector2(680f, 130f));
            _chance = Label(frame, "Chance", 50, new Vector2(DetailX, -305f), new Vector2(680f, 64f));
            _chanceDetail = Label(frame, "ChanceDetail", 22, new Vector2(DetailX, -372f), new Vector2(680f, 100f));
            _cost = Label(frame, "Cost", 26, new Vector2(DetailX, -480f), new Vector2(680f, 140f));
            _result = Label(frame, "Result", 36, new Vector2(DetailX, -625f), new Vector2(680f, 50f));

            var attempt = NewButton(frame, "Attempt", "강화하기", 36, new Color(0.85f, 0.55f, 0.2f), OnAttempt);
            Anchor(attempt.background.rectTransform, new Vector2(0f, 0f), new Vector2(DetailX + 220f, 70f), new Vector2(400f, 84f));
            _attempt = attempt.button;
            _attemptLabel = attempt.label;

            // Right: full probability table (GDD §8: every probability is shown).
            var tableBg = NewImage("TableBg", frame, new Color(1f, 1f, 1f, 0.05f)).rectTransform;
            tableBg.anchorMin = tableBg.anchorMax = new Vector2(1f, 1f);
            tableBg.pivot = new Vector2(1f, 1f);
            tableBg.anchoredPosition = new Vector2(-30f, -110f);
            tableBg.sizeDelta = new Vector2(440f, 700f);
            _table = Label(tableBg, "Table", 20, new Vector2(20f, -14f), new Vector2(410f, 680f));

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

        /// <summary>Opens on <paramref name="item"/>'s tab with it selected (the bag's 강화 button).</summary>
        public void Open(ItemInstance item, Inventory bag, EquipmentSet wearer)
        {
            if (item == null || bag == null) return;
            _bag = bag;
            _wearer = wearer;
            _resultUntil = 0f;
            _result.text = "";
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            ShowTab(EnhanceScrolls.For(item.SlotType), item);
        }

        /// <summary>Opens on a tab with its first listed item selected (HUD 강화 button).</summary>
        public void OpenTab(Inventory bag, EquipmentSet wearer, EnhanceScroll tab = EnhanceScroll.Weapon)
        {
            if (bag == null) return;
            _bag = bag;
            _wearer = wearer;
            _resultUntil = 0f;
            _result.text = "";
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            ShowTab(tab, null);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open && _bag != null);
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

        /// <summary>Worn items of the kind first (slot order), then bag items (best grade, highest enhance first).</summary>
        public List<ItemInstance> ItemsOf(EnhanceScroll kind)
        {
            var list = new List<ItemInstance>();
            if (_wearer != null)
                foreach (var w in _wearer.Slots)
                    if (w != null && EnhanceScrolls.For(w.SlotType) == kind) list.Add(w);
            if (_bag != null)
            {
                var bagItems = _bag.Items.FindAll(i => i != null && EnhanceScrolls.For(i.SlotType) == kind && !list.Contains(i));
                bagItems.Sort((a, b) =>
                {
                    int c = b.Grade.CompareTo(a.Grade);
                    if (c == 0) c = b.Enhance.CompareTo(a.Enhance);
                    return c != 0 ? c : b.ItemLevel.CompareTo(a.ItemLevel);
                });
                list.AddRange(bagItems);
            }
            return list;
        }

        public void ShowTab(EnhanceScroll kind, ItemInstance select)
        {
            _tab = kind;
            var items = ItemsOf(kind);
            _item = select != null && items.Contains(select) ? select : items.Count > 0 ? items[0] : null;
            Refresh();
        }

        private void Select(ItemInstance item)
        {
            _item = item;
            _result.text = "";
            Refresh();
        }

        private void Refresh()
        {
            if (!IsOpen || _bag == null) return;
            for (int i = 0; i < _tabs.Length; i++) _tabs[i].color = EnhanceScrolls.All[i] == _tab ? TabOn : TabOff;
            RebuildList();
            RefreshScrolls();
            RefreshDetail();
        }

        private void RebuildList()
        {
            _list.Clear();
            var items = ItemsOf(_tab);
            if (items.Count == 0)
            {
                var empty = _list.AddRow(80f);
                ScrollList.Label(empty, $"<color=#AAAAAA>{EnhanceScrolls.Category(_tab)} 장비가 없습니다.</color>", 20f, 520f, 24);
                return;
            }
            foreach (var item in items)
            {
                bool selected = item == _item;
                var row = _list.AddRow(96f, selected ? new Color(0.85f, 0.55f, 0.2f, 0.35f) : (Color?)null);
                var it = item;
                ScrollList.Icon(row, 10f, 84f, ItemIcons.For(item), ItemSlot.EquipmentFrame(item), () => ItemTooltips.Equipment(it, _wearer),
                    item.Enhance > 0 ? $"<color=#FFD25A>+{item.Enhance}</color>" : null, $"<size=17>Lv.{item.ItemLevel}</size>");
                string name = $"<color=#{ColorUtility.ToHtmlStringRGB(ItemCatalog.GradeColor(item.Grade))}>{item.DisplayName}</color>";
                string worn = _wearer != null && _wearer.Contains(item) ? "  <size=20><color=#7CFF9A>착용</color></size>" : "";
                ScrollList.Label(row, $"{name}{worn}", 104f, 330f, 24);
                ScrollList.Button(row, selected ? "선택됨" : "선택", 10f, 120f, selected ? TabOn : new Color(0.3f, 0.34f, 0.42f), () => Select(it));
            }
        }

        private void RefreshScrolls()
        {
            var sb = new StringBuilder();
            foreach (var kind in EnhanceScrolls.All)
            {
                string line = $"{EnhanceScrolls.Category(kind)} {_bag.ScrollsOf(kind):N0}";
                sb.Append(kind == _tab ? $"<color=#FFD25A>{line}</color>" : $"<color=#AAAAAA>{line}</color>");
                sb.Append("   ");
            }
            _scrolls.text = $"강화 주문서  {sb}\n<color=#8CD8FF>파편 조각 {_bag.Shards:N0}</color>" +
                            $"  <color=#AAAAAA>({EnhanceScrolls.ShardsPerScroll}개 → {EnhanceScrolls.Category(_tab)} 주문서 1개)</color>";
            int craftable = EnhanceScrolls.Craftable(_bag);
            _craft1.interactable = craftable >= 1;
            _craft10.interactable = craftable >= 10;
            int daily = EnhanceScrolls.DailyRemaining(_bag, System.DateTime.Now);
            _craftDaily.interactable = daily > 0;
            _craftDailyLabel.text = $"오늘의 제작 {daily}/{EnhanceScrolls.DailyDirectCrafts}";
        }

        private void CraftDaily()
        {
            if (_bag == null) return;
            if (EnhanceScrolls.CraftDaily(_bag, _tab, 1, System.DateTime.Now))
                Message?.Invoke($"{EnhanceScrolls.Name(_tab)} ×1 제작 (오늘 남은 제작 {EnhanceScrolls.DailyRemaining(_bag, System.DateTime.Now)}/{EnhanceScrolls.DailyDirectCrafts})", Good);
            else
                Message?.Invoke("오늘의 제작을 모두 사용했습니다 (매일 0시 초기화)", Bad);
            Refresh();
            Changed?.Invoke();
        }

        private void Craft(int count)
        {
            if (_bag == null) return;
            if (EnhanceScrolls.Craft(_bag, _tab, count))
                Message?.Invoke($"{EnhanceScrolls.Name(_tab)} ×{count} 제작 (파편 조각 -{count * EnhanceScrolls.ShardsPerScroll})", Good);
            else
                Message?.Invoke("파편 조각이 부족합니다", Bad);
            Refresh();
            Changed?.Invoke();
        }

        private void RefreshDetail()
        {
            var item = _item;
            if (item == null)
            {
                _title.text = "<color=#AAAAAA>강화할 장비를 고르세요</color>";
                _stats.text = _chance.text = _chanceDetail.text = _cost.text = _table.text = "";
                _attempt.interactable = false;
                _attemptLabel.text = "강화하기";
                return;
            }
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

            var kind = EnhanceScrolls.For(item.SlotType);
            var sb = new StringBuilder("필요 재료\n");
            sb.Append(CostLine("골드", step.Gold, _bag.Gold));
            sb.Append(CostLine(EnhanceScrolls.Name(kind), step.Scrolls, _bag.ScrollsOf(kind)));
            if (step.Cores > 0) sb.Append(CostLine("균열 핵", step.Cores, _bag.RiftCores, "(레이드 보상)"));
            _cost.text = sb.ToString();

            var can = Enhancement.CanAttempt(item, _bag);
            _attempt.interactable = can == EnhanceOutcome.Success;
            _attemptLabel.text = can == EnhanceOutcome.Success ? "강화하기" : can == EnhanceOutcome.NotEnoughScrolls ? "주문서 부족" : "재료 부족";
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
                case EnhanceOutcome.NotEnoughScrolls:
                    ShowResult("강화 주문서가 부족합니다", Bad);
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
            var sb = new StringBuilder("<b>단계별 확률</b>  <size=18><color=#AAAAAA>(기본 / 100%까지 실패 · 주문서)</color></size>\n");
            for (int lv = 0; lv < Enhancement.MaxLevel; lv++)
            {
                var s = Enhancement.StepFor(lv, item.ItemLevel);
                bool current = lv == item.Enhance;
                string line = $"+{s.TargetLevel}  {Pct(s.BaseChance)}  /  {s.GuaranteedAfter}회 · {s.Scrolls}장" + (s.Cores > 0 ? $" · 핵 {s.Cores}" : "");
                sb.Append(current ? $"<color=#FFD25A>▶ {line}</color>\n" : $"    {line}\n");
            }
            return sb.ToString();
        }

        private static string CostLine(string name, int need, int have, string note = "")
        {
            string color = have >= need ? "#FFFFFF" : "#FF8C78";
            return $"<color={color}>{name} {need:N0}</color>  <color=#AAAAAA>(보유 {have:N0}) {note}</color>\n";
        }

        private static string Value(ItemStat stat, float v) => ItemStats.IsPercent(stat) ? ItemStats.ValueText(stat, v) : $"{v:0}";

        private static string Pct(float p) => $"{p * 100f:0.#}%";
    }
}
