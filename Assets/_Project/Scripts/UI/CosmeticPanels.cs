using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Shared look for the 외형 windows.</summary>
    internal static class CosmeticText
    {
        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static string GradeTag(ItemGrade grade) =>
            $"<color=#{Hex(ItemCatalog.GradeColor(grade))}>{ItemGrades.DisplayName(grade)}</color>";

        public static string Name(CosmeticInstance inst)
        {
            var def = inst?.Def;
            if (def == null) return "";
            string lv = def.IsPet ? $" Lv.{inst.Level}" : "";
            return $"<color=#{Hex(ItemCatalog.GradeColor(def.Grade))}>[{ItemGrades.DisplayName(def.Grade)}] {def.Name}{lv}</color>";
        }

        private static string Line(StatLine line) =>
            line.Stat == ItemStat.Evasion
                ? $"회피 +{line.Value:0} (회피율 {StatRatings.Evasion(line.Value) * 100f:0.#}%)"
                : ItemStats.Format(line.Stat, line.Value);

        /// <summary>A throwaway Lv.1 instance, to show a look you may not own (미리보기).</summary>
        public static CosmeticInstance Sample(CosmeticDef def) => new CosmeticInstance { DefId = def.Id };

        public static bool IsCostume(CosmeticDef def) =>
            def != null && (def.Kind == CosmeticKind.WeaponCostume || def.Kind == CosmeticKind.BodyCostume);

        /// <summary>
        /// Option text. Costumes: 기본 / 심화 / 특수 on separate lines (<paramref name="compact"/>: only 심화 · 특수, which is
        /// what tells two costumes of a grade apart). Mounts and pets: one line.
        /// </summary>
        public static string Stats(CosmeticInstance inst, bool compact = false)
        {
            var def = inst?.Def;
            if (def == null) return "";
            var lines = CosmeticCollection.StatsOf(inst);
            if (def.IsPet && !compact)
            {
                // 기본 (펫 레벨 따라 성장) / 심화 (고급부터) / 특화 (전설부터)
                int nb = Math.Min(lines.Count, CosmeticRules.PetBaseLines);
                int nd = def.Grade >= ItemGrade.Rare ? Math.Min(2, lines.Count - nb) : 0;
                var psb = new StringBuilder("<color=#9FB4C8>기본</color> ").Append(string.Join(" · ", lines.GetRange(0, nb).ConvertAll(Line)));
                if (nd > 0) psb.Append("\n<color=#8CD9FF>심화</color> ").Append(string.Join(" · ", lines.GetRange(nb, nd).ConvertAll(Line)));
                if (lines.Count > nb + nd)
                    psb.Append("\n<color=#FFD25A>특화</color> ").Append(string.Join(" · ", lines.GetRange(nb + nd, lines.Count - nb - nd).ConvertAll(Line)));
                return psb.ToString();
            }
            if (!IsCostume(def))
            {
                var parts = new List<string>();
                if (def.Kind == CosmeticKind.Mount) parts.Add($"탑승 시 이동 속도 +{def.MountSpeed:0.0} m/s");
                foreach (var line in lines) parts.Add(Line(line));
                return string.Join(" · ", parts);
            }

            int baseCount = Math.Min(lines.Count, CosmeticCatalog.BaseLineCount(def.Kind));
            int deepCount = def.Grade >= ItemGrade.Rare ? Math.Min(2, lines.Count - baseCount) : 0;
            var basic = lines.GetRange(0, baseCount).ConvertAll(Line);
            var deep = lines.GetRange(baseCount, deepCount).ConvertAll(Line);
            var special = lines.GetRange(baseCount + deepCount, lines.Count - baseCount - deepCount).ConvertAll(Line);
            var sb = new StringBuilder();
            if (!compact) sb.Append("<color=#9FB4C8>기본</color> ").Append(string.Join(" · ", basic));
            if (deep.Count > 0) sb.Append(sb.Length > 0 ? "\n" : "").Append("<color=#8CD9FF>심화</color> ").Append(string.Join(" · ", deep));
            if (special.Count > 0) sb.Append(sb.Length > 0 ? (compact ? "   " : "\n") : "").Append("<color=#FFD25A>특수</color> ").Append(string.Join(" · ", special));
            if (sb.Length == 0) sb.Append("기본 옵션만 (심화 옵션은 고급부터)");
            return sb.ToString();
        }
    }

    /// <summary>
    /// 뽑기 상점 (not an NPC shop): 샘결정 → 뽑기권 → 코스튬 / 탈것 / 펫 뽑기. Grade odds are always shown (확률 공개).
    /// 테스트 충전 stands in for real payments until the online build.
    /// </summary>
    internal sealed class GachaShopPanel
    {
        public event Action<string, Color> Message;
        /// <summary>코스튬 미리보기 button.</summary>
        public event Action PreviewRequested;

        private readonly GameObject _root;
        private readonly Text _crystals, _tickets, _odds;
        private readonly Image[] _tabBg = new Image[3];
        private readonly Button _draw11;
        private readonly Text _draw1Label, _draw11Label;
        private readonly ScrollList _results;
        private GachaBanner _banner = GachaBanner.Costume;
        private List<CosmeticInstance> _last = new List<CosmeticInstance>();
        private readonly HashSet<long> _fresh = new HashSet<long>();
        private CosmeticCollection _bound;

        public bool IsOpen => _root.activeSelf;
        public GachaBanner Banner => _banner;
        public IReadOnlyList<CosmeticInstance> LastResults => _last;

        private static CosmeticCollection Collection => PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.Cosmetics : null;

        public GachaShopPanel(RectTransform canvas)
        {
            var dim = NewImage("GachaShop", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 880f));

            var title = NewText("Title", frame, 38, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -50f), new Vector2(600f, 60f));
            title.supportRichText = true;
            title.text = "뽑기 상점 <size=22><color=#AAAAAA>코스튬 · 탈것 · 펫</color></size>";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            _crystals = NewText("Crystals", frame, 30, TextAnchor.MiddleRight);
            Anchor(_crystals.rectTransform, new Vector2(1f, 1f), new Vector2(-620f, -50f), new Vector2(360f, 50f));
            _crystals.supportRichText = true;
            var charge = NewButton(frame, "TestCharge", $"테스트 충전 +{CosmeticRules.TestChargeAmount:N0}", 24, new Color(0.3f, 0.45f, 0.35f), TestCharge);
            Anchor(charge.background.rectTransform, new Vector2(1f, 1f), new Vector2(-305f, -50f), new Vector2(240f, 56f));

            string[] tabs = { "코스튬", "탈것", "펫" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var banner = (GachaBanner)i;
                var t = NewButton(frame, $"Tab{i}", tabs[i], 28, Color.white, () => SetBanner(banner));
                Anchor(t.background.rectTransform, new Vector2(0f, 1f), new Vector2(130f + i * 215f, -125f), new Vector2(200f, 60f));
                _tabBg[i] = t.background;
            }

            var preview = NewButton(frame, "Preview", "코스튬 미리보기 (전체 코스튬 · 옵션)", 26, new Color(0.35f, 0.3f, 0.55f), () => PreviewRequested?.Invoke());
            Anchor(preview.background.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -815f), new Vector2(570f, 64f));

            _tickets = NewText("Tickets", frame, 30, TextAnchor.MiddleCenter);
            Anchor(_tickets.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -205f), new Vector2(600f, 50f));
            _tickets.supportRichText = true;

            int bundle = CosmeticRules.BundleDraws;
            var draw1 = NewButton(frame, "Draw1", "1회 뽑기", 30, new Color(0.75f, 0.5f, 0.2f), () => Draw(1));
            Anchor(draw1.background.rectTransform, new Vector2(0f, 1f), new Vector2(180f, -320f), new Vector2(270f, 110f));
            draw1.label.supportRichText = true;
            _draw1Label = draw1.label;
            var draw11 = NewButton(frame, "Draw11", $"{bundle}회 뽑기 (10+1)", 30, new Color(0.8f, 0.4f, 0.2f), () => Draw(bundle));
            Anchor(draw11.background.rectTransform, new Vector2(0f, 1f), new Vector2(480f, -320f), new Vector2(270f, 110f));
            draw11.label.supportRichText = true;
            _draw11Label = draw11.label;
            _draw11 = draw11.button;

            _odds = NewText("Odds", frame, 24, TextAnchor.UpperLeft);
            Anchor(_odds.rectTransform, new Vector2(0f, 1f), new Vector2(335f, -640f), new Vector2(610f, 380f));
            _odds.supportRichText = true;
            _odds.horizontalOverflow = HorizontalWrapMode.Wrap;

            var caption = NewText("ResultCaption", frame, 24, TextAnchor.MiddleLeft);
            Anchor(caption.rectTransform, new Vector2(0f, 1f), new Vector2(1035f, -125f), new Vector2(680f, 40f));
            caption.text = "뽑기 결과 (외형 창에서 착용)";
            caption.color = new Color(1f, 1f, 1f, 0.6f);
            _results = new ScrollList(frame, new Vector2(335f, -70f), new Vector2(680f, 640f));
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                Refresh();
            }
        }

        public void SetBanner(GachaBanner banner)
        {
            _banner = banner;
            Refresh();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var c = Collection;
            if (c == _bound) return;
            if (_bound != null) _bound.Changed -= Refresh;
            _bound = c;
            if (_bound != null) _bound.Changed += Refresh;
            Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            var c = Collection;
            for (int i = 0; i < _tabBg.Length; i++)
                _tabBg[i].color = i == (int)_banner ? new Color(0.45f, 0.4f, 0.75f) : new Color(0.2f, 0.21f, 0.26f);
            if (c == null) return;
            _crystals.text = $"<color=#8FD3FF>샘결정</color> {c.Crystals:N0}";
            _tickets.text = $"{CosmeticCatalog.BannerName(_banner)} 뽑기권 <color=#FFD25A>{c.Tickets(_banner)}장</color> <size=18><color=#AAAAAA>(레이드 보상, 있으면 먼저 사용)</color></size>";
            _draw1Label.text = $"1회 뽑기\n<size=20>{CostText(c, 1)}</size>";
            _draw11Label.text = $"{CosmeticRules.BundleDraws}회 뽑기 (10+1)\n<size=20>{CostText(c, CosmeticRules.BundleDraws)}</size>";
            _draw11.interactable = Gacha.CanDraw(c, _banner, CosmeticRules.BundleDraws);

            var sb = new StringBuilder();
            sb.Append("<b>등급 확률</b> <size=18><color=#AAAAAA>(뽑기 1회 기준)</color></size>\n");
            for (int g = 0; g < CosmeticRules.GachaRates.Length; g++)
                sb.Append($"{CosmeticText.GradeTag((ItemGrade)g)} {CosmeticRules.GachaRates[g]:0.0##}%{(g == 2 ? "\n" : "      ")}");
            sb.Append("\n<size=18><color=#AAAAAA>같은 등급 안에서는 모든 외형이 같은 확률입니다.</color></size>\n\n");
            sb.Append(_banner == GachaBanner.Costume
                ? "<size=18>무기: 공격력/일반/스킬 중 1 · 공속 · 치명타 · 관통 · 명중\n전신: 방어력/일반/스킬 중 1 · 경험치 · 회피 · 치명 저항 · 물약\n고급부터 심화 2줄, 전설부터 특수 (디자인마다 고정)</size>"
                : _banner == GachaBanner.Mount
                    ? "<size=20>탑승 중 이동 속도 (등급별 +1.0 ~ +3.5 m/s)\n회피는 착용만 해도 적용</size>"
                    : "<size=20>펫마다 능력이 다릅니다 (여우 · 거북 · 올빼미 · 정령 · 도마뱀)\n최대 Lv.30 (펫 경험치 던전 보상으로 성장), 같은 펫 2마리로 초월 → 상위 등급</size>");
            _odds.text = sb.ToString();

            _results.Clear();
            foreach (var inst in _last)
            {
                var row = _results.AddRow(76f);
                bool fresh = _fresh.Contains(inst.Uid);
                ScrollList.Label(row, $"{CosmeticText.Name(inst)}  <size=18><color=#AAAAAA>{CosmeticCatalog.KindName(inst.Def.Kind)}</color>" +
                                      $"{(fresh ? "  <color=#8CFFA0>NEW</color>" : "")}</size>\n<size=18><color=#CCCCCC>{CosmeticText.Stats(inst, compact: true)}</color></size>",
                    16f, 640f, 26);
            }
        }

        private void TestCharge()
        {
            var c = Collection;
            if (c == null) return;
            c.AddCrystals(CosmeticRules.TestChargeAmount);
            Message?.Invoke($"샘결정 +{CosmeticRules.TestChargeAmount:N0} (테스트 충전)", new Color(0.55f, 0.85f, 1f));
            Refresh();
        }

        private string CostText(CosmeticCollection c, int count) =>
            Gacha.UsesTickets(c, _banner, count) ? $"뽑기권 {count}장" : $"샘결정 {CosmeticRules.TicketCost(count):N0}";

        public bool Draw(int count)
        {
            var c = Collection;
            var boot = PrototypeBootstrap.Instance;
            if (c == null || boot == null) return false;
            var owned = new HashSet<string>();
            foreach (var i in c.Owned) owned.Add(i.DefId);
            var results = Gacha.Draw(c, _banner, count, boot.CosmeticRandom);
            if (results == null)
            {
                Message?.Invoke($"샘결정이 부족합니다 (필요 {CosmeticRules.TicketCost(count):N0})", new Color(1f, 0.55f, 0.45f));
                return false;
            }
            _last = results;
            _fresh.Clear();
            foreach (var r in results)
                if (owned.Add(r.DefId)) _fresh.Add(r.Uid); // first copy of a look this account never had
            ItemGrade best = ItemGrade.Normal;
            foreach (var r in results) if (r.Def.Grade > best) best = r.Def.Grade;
            Message?.Invoke($"{CosmeticCatalog.BannerName(_banner)} 뽑기 {count}회 — 최고 {ItemGrades.DisplayName(best)}", ItemCatalog.GradeColor(best));
            Refresh();
            return true;
        }
    }

    /// <summary>
    /// 외형 창: 무기 코스튬 · 전신 코스튬 · 탈것 · 펫 tabs. 착용 / 해제, 합성 (4 → 1, every kind) and 펫 초월 · 펫 경험치.
    /// </summary>
    internal sealed class CollectionPanel
    {
        public event Action<string, Color> Message;
        /// <summary>코스튬 미리보기 button.</summary>
        public event Action PreviewRequested;

        private readonly GameObject _root;
        private readonly Text _worn, _mergeInfo;
        private readonly Image[] _tabBg = new Image[4];
        private readonly Image[] _gradeBg = new Image[CosmeticCatalog.GradeCount - 1];
        private readonly Text[] _gradeText = new Text[CosmeticCatalog.GradeCount - 1];
        private readonly GameObject _mergeRow;
        /// <summary>Pet tab: 펫 경험치 결정 소 · 중 · 대 (use one) + 모두 사용.</summary>
        private readonly GameObject _petRow;
        private readonly Text[] _petItemText = new Text[3];
        private readonly Button[] _petItemButton = new Button[3];
        private readonly Button _petAll;
        private readonly Button _merge;
        private readonly Image _mergeBg;
        private readonly ScrollList _list;
        private CosmeticKind _kind = CosmeticKind.WeaponCostume;
        private ItemGrade _mergeGrade = ItemGrade.Normal;
        private CosmeticCollection _bound;

        public bool IsOpen => _root.activeSelf;
        public CosmeticKind Kind => _kind;

        private static CosmeticCollection Collection => PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.Cosmetics : null;

        public CollectionPanel(RectTransform canvas)
        {
            var dim = NewImage("Collection", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 880f));

            var title = NewText("Title", frame, 38, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -50f), new Vector2(600f, 60f));
            title.supportRichText = true;
            title.text = "외형 <size=22><color=#AAAAAA>착용 효과는 모든 직업에 적용</color></size>";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            string[] tabs = { "무기 코스튬", "전신 코스튬", "탈것", "펫" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var kind = (CosmeticKind)i;
                var t = NewButton(frame, $"Tab{i}", tabs[i], 28, Color.white, () => SetKind(kind));
                Anchor(t.background.rectTransform, new Vector2(0f, 1f), new Vector2(150f + i * 245f, -125f), new Vector2(230f, 60f));
                _tabBg[i] = t.background;
            }

            var preview = NewButton(frame, "Preview", "코스튬 미리보기", 26, new Color(0.35f, 0.3f, 0.55f), () => PreviewRequested?.Invoke());
            Anchor(preview.background.rectTransform, new Vector2(0f, 1f), new Vector2(1150f, -125f), new Vector2(240f, 60f));

            _worn = NewText("Worn", frame, 24, TextAnchor.MiddleLeft);
            Anchor(_worn.rectTransform, new Vector2(0f, 1f), new Vector2(700f, -195f), new Vector2(1340f, 60f));
            _worn.supportRichText = true;
            _worn.horizontalOverflow = HorizontalWrapMode.Wrap;
            _worn.resizeTextForBestFit = true; // long pet stat lines: shrink instead of spilling onto the list
            _worn.verticalOverflow = VerticalWrapMode.Truncate;
            _worn.resizeTextMinSize = 14;
            _worn.resizeTextMaxSize = 22;

            _list = new ScrollList(frame, new Vector2(0f, -15f), new Vector2(1340f, 470f));

            // 합성 row (every kind); pets also get the 펫 경험치 row above it (the list gets shorter).
            _mergeInfo = NewText("MergeInfo", frame, 22, TextAnchor.MiddleLeft);
            Anchor(_mergeInfo.rectTransform, new Vector2(0f, 0f), new Vector2(700f, 110f), new Vector2(1340f, 40f));
            _mergeInfo.supportRichText = true;
            _mergeInfo.resizeTextForBestFit = true; // pets add a line of text: shrink rather than spill past the frame
            _mergeInfo.horizontalOverflow = HorizontalWrapMode.Wrap;
            _mergeInfo.verticalOverflow = VerticalWrapMode.Truncate;
            _mergeInfo.resizeTextMinSize = 14;
            _mergeInfo.resizeTextMaxSize = 20;
            _mergeRow = NewRect("MergeRow", frame).gameObject;
            var rowRt = (RectTransform)_mergeRow.transform;
            Anchor(rowRt, new Vector2(0f, 0f), new Vector2(700f, 50f), new Vector2(1400f, 70f));
            for (int g = 0; g < _gradeBg.Length; g++)
            {
                var grade = (ItemGrade)g;
                var b = NewButton(rowRt, $"Grade{g}", "", 22, Color.white, () => SelectMergeGrade(grade));
                Anchor(b.background.rectTransform, new Vector2(0f, 0.5f), new Vector2(110f + g * 190f, 0f), new Vector2(175f, 60f));
                b.label.supportRichText = true;
                _gradeBg[g] = b.background;
                _gradeText[g] = b.label;
            }
            var merge = NewButton(rowRt, "Merge", "합성", 30, new Color(0.75f, 0.5f, 0.2f), () => Merge());
            Anchor(merge.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(220f, 64f));
            _merge = merge.button;
            _mergeBg = merge.background;

            _petRow = NewRect("PetExpRow", frame).gameObject;
            var petRt = (RectTransform)_petRow.transform;
            Anchor(petRt, new Vector2(0f, 0f), new Vector2(700f, 175f), new Vector2(1400f, 70f));
            for (int i = 0; i < 3; i++)
            {
                var item = (PetExpItem)i;
                var b = NewButton(petRt, $"PetExp{i}", "", 22, new Color(0.3f, 0.55f, 0.4f), () => UsePetExp(item, 1));
                Anchor(b.background.rectTransform, new Vector2(0f, 0.5f), new Vector2(180f + i * 330f, 0f), new Vector2(310f, 62f));
                b.label.supportRichText = true;
                _petItemText[i] = b.label;
                _petItemButton[i] = b.button;
            }
            var all = NewButton(petRt, "PetExpAll", "모두 사용", 26, new Color(0.75f, 0.5f, 0.2f), UseAllPetExp);
            Anchor(all.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f, 0f), new Vector2(220f, 64f));
            _petAll = all.button;
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                Refresh();
            }
        }

        public void SetKind(CosmeticKind kind)
        {
            _kind = kind;
            Refresh();
        }

        public void SelectMergeGrade(ItemGrade grade)
        {
            _mergeGrade = grade;
            Refresh();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var c = Collection;
            if (c == _bound) return;
            if (_bound != null) _bound.Changed -= Refresh;
            _bound = c;
            if (_bound != null) _bound.Changed += Refresh;
            Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            for (int i = 0; i < _tabBg.Length; i++)
                _tabBg[i].color = i == (int)_kind ? new Color(0.45f, 0.4f, 0.75f) : new Color(0.2f, 0.21f, 0.26f);
            var c = Collection;
            if (c == null) return;

            var worn = c.Equipped(_kind);
            // Pets: one short line — the worn pet's full stats are the first row of the list right below.
            _worn.text = worn != null && worn.Def.IsPet
                ? $"<color=#AAAAAA>착용 중</color>  {CosmeticText.Name(worn)}   <color=#AAAAAA>EXP {worn.Exp:N0}/{CosmeticRules.PetExpToNext(worn.Level):N0} · 능력치는 아래 첫 줄</color>"
                : worn != null
                ? $"<color=#AAAAAA>착용 중</color>  {CosmeticText.Name(worn)}   <size=20><color=#CCCCCC>{CosmeticText.Stats(worn, compact: true)}</color></size>"
                : $"<color=#AAAAAA>착용 중인 {CosmeticCatalog.KindName(_kind)} 없음 — 뽑기 상점에서 얻을 수 있습니다.</color>";

            var owned = c.OwnedOf(_kind);
            owned.Sort((a, b) =>
            {
                int byWorn = c.IsEquipped(b.Uid).CompareTo(c.IsEquipped(a.Uid));
                if (byWorn != 0) return byWorn;
                int byGrade = b.Def.Grade.CompareTo(a.Def.Grade);
                if (byGrade != 0) return byGrade;
                int byId = string.CompareOrdinal(a.DefId, b.DefId);
                return byId != 0 ? byId : b.Level.CompareTo(a.Level);
            });

            _list.Clear();
            if (owned.Count == 0)
            {
                var empty = _list.AddRow(70f, new Color(0f, 0f, 0f, 0f));
                ScrollList.Label(empty, "<color=#888888>보유한 외형이 없습니다.</color>", 16f, 1200f, 26);
            }
            foreach (var inst in owned)
            {
                var item = inst;
                bool isWorn = c.IsEquipped(item.Uid);
                bool costume = CosmeticText.IsCostume(item.Def);
                // Pets list 기본 · 심화 · 특화 on their own lines (name + up to 3 lines).
                var row = _list.AddRow(costume ? 150f : item.Def.IsPet ? 128f : 92f, isWorn ? new Color(0.45f, 0.4f, 0.75f, 0.3f) : (Color?)null);
                string extra = "";
                if (item.Def.IsPet)
                    extra = item.IsMaxLevel ? "  <color=#FFD25A>MAX</color>"
                        : $"  <size=18><color=#AAAAAA>EXP {item.Exp:N0}/{CosmeticRules.PetExpToNext(item.Level):N0}</color></size>";
                ScrollList.Label(row, $"{CosmeticText.Name(item)}{extra}{(isWorn ? "  <color=#8FD3FF>착용 중</color>" : "")}\n" +
                                      $"<size={(costume ? 16 : 18)}><color=#CCCCCC>{CosmeticText.Stats(item)}</color></size>", 16f, 1000f, 26);
                ScrollList.Button(row, isWorn ? "해제" : "착용", 14f, 140f,
                    isWorn ? new Color(0.4f, 0.32f, 0.32f) : new Color(0.25f, 0.55f, 0.95f), () => ToggleWear(item));
                if (item.Def.IsPet)
                {
                    bool can = c.TranscendBlocker(item.Uid) == null;
                    ScrollList.Button(row, "초월", 170f, 140f, new Color(0.8f, 0.4f, 0.2f), () => Transcend(item), can);
                }
            }

            bool pets = _kind == CosmeticKind.Pet;
            _petRow.SetActive(pets);
            // Pets: the list stops above the 펫 경험치 row.
            _list.Root.sizeDelta = new Vector2(1340f, pets ? 400f : 470f);
            _list.Root.anchoredPosition = new Vector2(0f, pets ? 20f : -15f);
            if (pets)
            {
                var pet = worn;
                bool canFeed = pet != null && !pet.IsMaxLevel;
                for (int i = 0; i < 3; i++)
                {
                    var item = (PetExpItem)i;
                    int have = c.PetExpItemCount(item);
                    string size = item == PetExpItem.Small ? "소" : item == PetExpItem.Medium ? "중" : "대";
                    _petItemText[i].text = $"결정({size}) +{PetDungeonRules.ExpOf(item):N0}  <color=#FFD25A>×{have}</color>";
                    _petItemButton[i].interactable = canFeed && have > 0;
                }
                _petAll.interactable = canFeed && (c.PetExpItemCount(PetExpItem.Small) + c.PetExpItemCount(PetExpItem.Medium) + c.PetExpItemCount(PetExpItem.Large)) > 0;
            }
            float rate = CosmeticRules.MergeSuccess[(int)_mergeGrade] * 100f;
            int pityAt = (int)_mergeGrade < CosmeticRules.MergePity.Length ? CosmeticRules.MergePity[(int)_mergeGrade] : 0;
            string pityText = pityAt <= 0 ? ""
                : c.MergePityReady(_kind, _mergeGrade) ? "  <color=#8CFFA0>천장: 다음 합성 성공 확정</color>"
                : $"  <color=#8FD3FF>천장 {c.MergeFailCount(_kind, _mergeGrade)}/{pityAt} (연속 실패 {pityAt}회 후 확정)</color>";
            _mergeInfo.text = $"<color=#FFD25A>합성</color>  같은 등급 {CosmeticCatalog.KindName(_kind)} {CosmeticRules.MergeCount}개 → " +
                              $"{rate:0.#}% 확률로 한 등급 위, 실패 시 같은 등급 중 하나.{pityText}  <color=#AAAAAA>착용 중인 것은 쓰지 않으며, 중복부터 사용합니다.</color>" +
                              (pets ? "  <color=#AAAAAA>펫은 Lv.1로 나옵니다.</color>" : "");
            for (int g = 0; g < _gradeBg.Length; g++)
            {
                int n = c.MergeCandidates(_kind, (ItemGrade)g).Count;
                _gradeText[g].text = $"{CosmeticText.GradeTag((ItemGrade)g)} {n}/{CosmeticRules.MergeCount}";
                _gradeBg[g].color = g == (int)_mergeGrade ? new Color(0.45f, 0.4f, 0.75f) : new Color(0.2f, 0.21f, 0.26f);
            }
            _merge.interactable = c.MergeCandidates(_kind, _mergeGrade).Count >= CosmeticRules.MergeCount;
            _mergeBg.color = _merge.interactable ? new Color(0.75f, 0.5f, 0.2f) : new Color(0.25f, 0.25f, 0.28f);
        }

        private void UsePetExp(PetExpItem item, int count)
        {
            var c = Collection;
            if (c == null) return;
            var pet = c.Equipped(CosmeticKind.Pet);
            if (pet == null)
            {
                Message?.Invoke("먼저 펫을 착용하세요", new Color(1f, 0.6f, 0.5f));
                return;
            }
            int used = c.UsePetExpItems(item, count, out int levels);
            if (used <= 0) return;
            Message?.Invoke(pet.IsMaxLevel ? $"{pet.Def.Name} Lv.{pet.Level} MAX!"
                : levels > 0 ? $"{pet.Def.Name} Lv.{pet.Level}!" : $"{pet.Def.Name} 경험치 +{PetDungeonRules.ExpOf(item) * used:N0}",
                new Color(0.55f, 1f, 0.65f));
        }

        /// <summary>Big crystals first, until the pet is MAX or nothing is left (nothing is wasted on a MAX pet).</summary>
        private void UseAllPetExp()
        {
            var c = Collection;
            if (c == null) return;
            foreach (var item in new[] { PetExpItem.Large, PetExpItem.Medium, PetExpItem.Small })
                UsePetExp(item, c.PetExpItemCount(item));
        }

        private void ToggleWear(CosmeticInstance item)
        {
            var c = Collection;
            if (c == null) return;
            if (c.IsEquipped(item.Uid))
            {
                c.Unequip(item.Def.Kind);
                Message?.Invoke($"{item.Def.Name} 해제", Color.white);
            }
            else
            {
                c.Equip(item.Uid);
                Message?.Invoke($"{item.Def.Name} 착용", ItemCatalog.GradeColor(item.Def.Grade));
            }
            Refresh();
        }

        public bool Merge()
        {
            var c = Collection;
            var boot = PrototypeBootstrap.Instance;
            if (c == null || boot == null) return false;
            var r = c.Merge(_kind, _mergeGrade, boot.CosmeticRandom);
            if (!r.Done)
            {
                Message?.Invoke(r.Error, new Color(1f, 0.55f, 0.45f));
                return false;
            }
            var grade = r.Result.Def.Grade;
            Message?.Invoke(r.Upgraded ? $"합성 성공{(r.Pity ? " (천장)" : "")}! {ItemGrades.DisplayName(grade)} {r.Result.Def.Name}"
                : $"합성 실패 — {ItemGrades.DisplayName(grade)} {r.Result.Def.Name}", r.Upgraded ? ItemCatalog.GradeColor(grade) : new Color(0.8f, 0.8f, 0.8f));
            Refresh();
            return true;
        }

        private void Transcend(CosmeticInstance item)
        {
            var c = Collection;
            if (c == null) return;
            string why = c.TranscendBlocker(item.Uid);
            if (why != null)
            {
                Message?.Invoke(why, new Color(1f, 0.55f, 0.45f));
                return;
            }
            var result = c.Transcend(item.Uid);
            if (result != null)
                Message?.Invoke($"초월 성공! {ItemGrades.DisplayName(result.Def.Grade)} {result.Def.Name}", ItemCatalog.GradeColor(result.Def.Grade));
            Refresh();
        }
    }

    /// <summary>
    /// 코스튬 미리보기: every 무기 / 전신 코스튬 the costume banner can give, by grade, with its full options
    /// (기본 · 심화 · 특수) and whether you own it — browse before drawing.
    /// </summary>
    internal sealed class CostumePreviewPanel
    {
        private readonly GameObject _root;
        private readonly Image[] _tabBg = new Image[2];
        /// <summary>Filter buttons: index 0 = 전체, then 신화 … 노말.</summary>
        private readonly Image[] _filterBg = new Image[CosmeticCatalog.GradeCount + 1];
        private readonly Text[] _filterText = new Text[CosmeticCatalog.GradeCount + 1];
        /// <summary>미보유 rows are drawn at this opacity (투명도 80%).</summary>
        public const float UnownedAlpha = 0.2f;
        private readonly Text _summary;
        private readonly ScrollList _list;
        private CosmeticKind _kind = CosmeticKind.WeaponCostume;
        /// <summary>Null = 전체 (every grade).</summary>
        private ItemGrade? _grade;

        public bool IsOpen => _root.activeSelf;
        public CosmeticKind Kind => _kind;
        public ItemGrade? Grade => _grade;

        private static CosmeticCollection Collection => PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.Cosmetics : null;

        public CostumePreviewPanel(RectTransform canvas)
        {
            var dim = NewImage("CostumePreview", canvas, new Color(0f, 0f, 0f, 0.55f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 1f)).rectTransform; // opaque: faded 미보유 rows must not show the panel below
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400f, 880f));

            var title = NewText("Title", frame, 38, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -50f), new Vector2(600f, 60f));
            title.supportRichText = true;
            title.text = "코스튬 미리보기 <size=22><color=#AAAAAA>뽑기에서 나오는 모든 코스튬</color></size>";
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            string[] tabs = { "무기 코스튬", "전신 코스튬" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var kind = (CosmeticKind)i;
                var t = NewButton(frame, $"Tab{i}", tabs[i], 28, Color.white, () => SetKind(kind));
                Anchor(t.background.rectTransform, new Vector2(0f, 1f), new Vector2(150f + i * 245f, -125f), new Vector2(230f, 60f));
                _tabBg[i] = t.background;
            }

            for (int i = 0; i < _filterBg.Length; i++)
            {
                ItemGrade? grade = i == 0 ? (ItemGrade?)null : (ItemGrade)(CosmeticCatalog.GradeCount - i); // 전체, 신화 … 노말
                var b = NewButton(frame, $"Filter{i}", "", 24, Color.white, () => SetGrade(grade));
                Anchor(b.background.rectTransform, new Vector2(0f, 1f), new Vector2(125f + i * 190f, -200f), new Vector2(178f, 56f));
                b.label.supportRichText = true;
                _filterBg[i] = b.background;
                _filterText[i] = b.label;
            }

            _summary = NewText("Summary", frame, 22, TextAnchor.MiddleLeft);
            Anchor(_summary.rectTransform, new Vector2(0f, 1f), new Vector2(700f, -262f), new Vector2(1340f, 56f));
            _summary.supportRichText = true;
            _summary.horizontalOverflow = HorizontalWrapMode.Wrap;

            _list = new ScrollList(frame, new Vector2(0f, -140f), new Vector2(1340f, 560f));
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _grade = null; // opens on 전체
                _root.transform.SetAsLastSibling();
                Refresh();
            }
        }

        public void SetKind(CosmeticKind kind)
        {
            if (kind != CosmeticKind.WeaponCostume && kind != CosmeticKind.BodyCostume) return;
            _kind = kind;
            Refresh();
        }

        public void SetGrade(ItemGrade? grade)
        {
            _grade = grade;
            Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            for (int i = 0; i < _tabBg.Length; i++)
                _tabBg[i].color = i == (int)_kind ? new Color(0.45f, 0.4f, 0.75f) : new Color(0.2f, 0.21f, 0.26f);
            var c = Collection;
            for (int i = 0; i < _filterBg.Length; i++)
            {
                ItemGrade? grade = i == 0 ? (ItemGrade?)null : (ItemGrade)(CosmeticCatalog.GradeCount - i);
                int count = grade.HasValue ? CosmeticCatalog.Of(_kind, grade.Value).Count : CosmeticCatalog.All.Count(d => d.Kind == _kind);
                _filterBg[i].color = grade == _grade ? new Color(0.45f, 0.4f, 0.75f) : new Color(0.2f, 0.21f, 0.26f);
                _filterText[i].text = grade.HasValue ? $"{CosmeticText.GradeTag(grade.Value)} <size=18>{count}종</size>" : $"전체 <size=18>{count}종</size>";
            }

            // 보유 first (higher grade first), then 미보유; catalog order inside a grade.
            var defs = CosmeticCatalog.All.Where(d => d.Kind == _kind && (!_grade.HasValue || d.Grade == _grade.Value)).ToList();
            var order = defs.Select((d, i) => (d, i)).ToDictionary(x => x.d, x => x.i);
            bool Owns(CosmeticDef d) => c != null && c.CountOf(d.Id) > 0;
            defs.Sort((x, y) =>
            {
                int byOwned = Owns(y).CompareTo(Owns(x));
                if (byOwned != 0) return byOwned;
                int byGrade = y.Grade.CompareTo(x.Grade);
                return byGrade != 0 ? byGrade : order[x].CompareTo(order[y]);
            });
            int owned = defs.Count(Owns);

            string scope = _grade.HasValue ? $"{CosmeticText.GradeTag(_grade.Value)} " : "전체 ";
            string detail;
            if (_grade.HasValue)
            {
                float odds = CosmeticRules.GachaRates[(int)_grade.Value] / CosmeticCatalog.Pool(GachaBanner.Costume, _grade.Value).Count;
                string rule = _grade >= ItemGrade.Legendary ? "기본 5줄 + 심화 2줄 + 특수" : _grade >= ItemGrade.Rare ? "기본 5줄 + 심화 2줄" : "기본 5줄 (심화는 고급부터)";
                detail = $"{rule} · 코스튬 뽑기 1회에 각 {odds:0.#####}%";
            }
            else detail = "고급부터 심화 2줄, 전설부터 특수 · 등급 버튼으로 나눠 보기";
            _summary.text = $"{scope}{CosmeticCatalog.KindName(_kind)} {defs.Count}종 · <color=#8CFFA0>보유 {owned}종</color> · <color=#888888>미보유 {defs.Count - owned}종</color>" +
                            $"   <color=#AAAAAA>{detail}</color>";

            _list.Clear();
            if (owned > 0) Header($"<b><color=#8CFFA0>보유 {owned}종</color></b>");
            for (int n = 0; n < defs.Count; n++)
            {
                var def = defs[n];
                int have = c == null ? 0 : c.CountOf(def.Id);
                if (have == 0 && (n == 0 || Owns(defs[n - 1]))) Header($"<color=#999999>미보유 {defs.Count - owned}종</color>");
                bool worn = c != null && c.Equipped(_kind)?.DefId == def.Id;
                var row = _list.AddRow(150f, worn ? new Color(0.45f, 0.4f, 0.75f, 0.35f)
                    : have > 0 ? new Color(0.3f, 0.55f, 0.35f, 0.22f) : (Color?)null);
                var swatch = NewImage("Look", row, new Color(def.R, def.G, def.B));
                var sr = swatch.rectTransform;
                sr.anchorMin = sr.anchorMax = new Vector2(0f, 0.5f);
                sr.pivot = new Vector2(0f, 0.5f);
                sr.anchoredPosition = new Vector2(16f, 0f);
                sr.sizeDelta = new Vector2(90f, 90f);
                string name = CosmeticText.Name(CosmeticText.Sample(def));
                string mark = have > 0 ? $"  <b><color=#8CFFA0>보유 {have}</color></b>" : "  <color=#BBBBBB>미보유</color>";
                if (worn) mark += "  <b><color=#8FD3FF>착용 중</color></b>";
                ScrollList.Label(row, $"{(have > 0 ? $"<b>{name}</b>" : name)}{mark}  <size=16><color=#999999>{def.Lore}</color></size>\n" +
                                      $"<size=16><color={(have > 0 ? "#EEEEEE" : "#CCCCCC")}>{CosmeticText.Stats(CosmeticText.Sample(def))}</color></size>", 124f, 1190f, 26);
                if (have == 0) row.gameObject.AddComponent<CanvasGroup>().alpha = UnownedAlpha;
            }
        }

        private void Header(string text)
        {
            var row = _list.AddRow(44f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(row, text, 16f, 1200f, 26);
        }
    }
}
