using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// Hold an item icon for <see cref="HoldSeconds"/> to show its description; it stays until the next tap anywhere.
    /// A hold never also "clicks" (the button on the same object is skipped for that press), and dragging
    /// is passed through to a parent ScrollRect so lists still scroll.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LongPressTooltip : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public const float HoldSeconds = 0.7f;
        /// <summary>Finger movement (screen px) that turns a hold into a scroll.</summary>
        public const float MoveTolerance = 30f;

        /// <summary>Tooltip text, read when the hold completes (so it is always current).</summary>
        public Func<string> Content;

        private bool _pressed, _shown;
        private float _downAt;
        private Vector2 _downPos;
        private Selectable _suppressed;
        private ScrollRect _scroll;

        public bool IsShowing => _shown;

        public static LongPressTooltip Attach(GameObject target, Func<string> content)
        {
            var lp = target.GetComponent<LongPressTooltip>();
            if (lp == null) lp = target.AddComponent<LongPressTooltip>();
            lp.Content = content;
            var graphic = target.GetComponent<Graphic>();
            if (graphic != null) graphic.raycastTarget = true;
            return lp;
        }

        private void Awake() => _scroll = GetComponentInParent<ScrollRect>();

        public void OnPointerDown(PointerEventData e)
        {
            _pressed = true;
            _shown = false;
            _downAt = Time.unscaledTime;
            _downPos = e.position;
        }

        public void OnPointerUp(PointerEventData e) => Release();

        private void Update()
        {
            if (!_pressed || _shown || Time.unscaledTime - _downAt < HoldSeconds) return;
            string text = Content?.Invoke();
            if (string.IsNullOrEmpty(text))
            {
                _pressed = false;
                return;
            }
            _shown = true;
            TooltipView.Show(GetComponentInParent<Canvas>(), text, _downPos);
            // Swallow the click that would follow the release (e.g. selecting / using the item).
            var sel = GetComponent<Selectable>();
            if (sel != null && sel.enabled)
            {
                sel.enabled = false;
                _suppressed = sel;
            }
        }

        /// <summary>Lifting the finger keeps the description open; the next tap anywhere closes it (TooltipView).</summary>
        private void Release()
        {
            _pressed = false;
            _shown = false;
            if (_suppressed != null && isActiveAndEnabled) StartCoroutine(Restore(_suppressed));
            else if (_suppressed != null) _suppressed.enabled = true;
            _suppressed = null;
        }

        /// <summary>Re-enable after the release frame, once the click event has been skipped.</summary>
        private static IEnumerator Restore(Selectable s)
        {
            yield return null;
            if (s != null) s.enabled = true;
        }

        private void OnDisable()
        {
            if (_shown) TooltipView.Hide();
            _shown = _pressed = false;
            if (_suppressed != null) _suppressed.enabled = true;
            _suppressed = null;
        }

        // ---------- scroll pass-through ----------

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            if (_scroll != null) _scroll.OnInitializePotentialDrag(e);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (_scroll != null) _scroll.OnBeginDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_pressed && !_shown && (e.position - _downPos).sqrMagnitude > MoveTolerance * MoveTolerance) _pressed = false;
            if (_scroll != null) _scroll.OnDrag(e);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_scroll != null) _scroll.OnEndDrag(e);
        }

        public void OnScroll(PointerEventData e)
        {
            if (_scroll != null) _scroll.OnScroll(e);
        }
    }

    /// <summary>Closes the description on the next press anywhere on screen.</summary>
    internal sealed class TooltipDismiss : MonoBehaviour, IPointerDownHandler
    {
        public void OnPointerDown(PointerEventData e) => TooltipView.Hide();
    }

    /// <summary>The single floating description box (own sorting order so it covers every window).</summary>
    public static class TooltipView
    {
        private const float Width = 560f;

        private static GameObject _root;
        private static RectTransform _panel;
        private static Text _text;
        private static Canvas _owner;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _root = null;
            Blocker = null;
            _panel = null;
            _text = null;
            _owner = null;
        }

        public static bool IsShowing => _root != null && _root.activeSelf;

        /// <summary>Full-screen invisible layer under the box: the next tap anywhere lands here and closes it.</summary>
        public static GameObject Blocker { get; private set; }
        public static string Text => IsShowing ? _text.text : null;

        public static void Show(Canvas anyCanvas, string text, Vector2 screenPos)
        {
            if (anyCanvas == null) return;
            var canvas = anyCanvas.rootCanvas;
            if (_root == null || _owner != canvas) Build(canvas);

            _text.text = text;
            float h = Mathf.Max(80f, _text.preferredHeight + 36f);
            _panel.sizeDelta = new Vector2(Width + 36f, h);

            var canvasRect = (RectTransform)canvas.transform;
            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, cam, out var local);
            var half = canvasRect.rect.size * 0.5f;
            // Above the finger when it fits, otherwise below; always fully on screen.
            float y = local.y + 90f + h * 0.5f;
            if (y + h * 0.5f > half.y - 10f) y = local.y - 90f - h * 0.5f;
            y = Mathf.Clamp(y, -half.y + h * 0.5f + 10f, Mathf.Max(-half.y + h * 0.5f + 10f, half.y - h * 0.5f - 10f));
            float w = _panel.sizeDelta.x;
            float x = Mathf.Clamp(local.x, -half.x + w * 0.5f + 10f, Mathf.Max(-half.x + w * 0.5f + 10f, half.x - w * 0.5f - 10f));
            _panel.anchoredPosition = new Vector2(x, y);

            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
        }

        public static void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        private static void Build(Canvas canvas)
        {
            if (_root != null) UnityEngine.Object.Destroy(_root);
            _owner = canvas;
            var rt = NewRect("Tooltip", canvas.transform);
            Stretch(rt);
            _root = rt.gameObject;
            var c = _root.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = 1000;
            _root.AddComponent<GraphicRaycaster>();

            // Any other tap (anywhere, including the box) closes the description; that tap is used up.
            var blocker = NewImage("Dismiss", rt, new Color(0f, 0f, 0f, 0f));
            Stretch(blocker.rectTransform);
            blocker.raycastTarget = true;
            blocker.gameObject.AddComponent<TooltipDismiss>();
            Blocker = blocker.gameObject;

            var bg = NewImage("Panel", rt, new Color(0.05f, 0.06f, 0.09f, 0.96f));
            bg.raycastTarget = false;
            _panel = bg.rectTransform;
            _panel.anchorMin = _panel.anchorMax = new Vector2(0.5f, 0.5f);
            var border = bg.gameObject.AddComponent<Outline>();
            border.effectColor = new Color(1f, 0.85f, 0.5f, 0.7f);
            border.effectDistance = new Vector2(3f, -3f);

            _text = NewText("Text", _panel, 26, TextAnchor.UpperLeft);
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Overflow;
            var trt = _text.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
            trt.pivot = new Vector2(0.5f, 1f);
            trt.anchoredPosition = new Vector2(0f, -18f);
            trt.sizeDelta = new Vector2(Width, 10f);
            _text.lineSpacing = 1.1f;
            _root.SetActive(false);
        }
    }

    /// <summary>Icon cells shared by every item list (grade-tinted frame, icon, corner labels, hold-for-info).</summary>
    internal static class ItemSlot
    {
        /// <summary>
        /// Builds an icon cell under <paramref name="parent"/>. Returns the frame Image (position it yourself);
        /// <paramref name="topLeft"/>/<paramref name="bottomRight"/> are small rich-text labels (enhance, count, grade…).
        /// </summary>
        public static Image Create(Transform parent, string name, Sprite icon, Color frame, Func<string> tooltip,
            string topLeft = null, string bottomRight = null, Color? iconTint = null)
        {
            var bg = NewImage(name, parent, frame);
            Decorate(bg, icon, topLeft, bottomRight, iconTint);
            LongPressTooltip.Attach(bg.gameObject, tooltip);
            return bg;
        }

        /// <summary>Adds (or updates) the icon and labels inside an existing cell (e.g. a bag button).</summary>
        public static void Decorate(Image cell, Sprite icon, string topLeft, string bottomRight, Color? iconTint = null)
        {
            var t = cell.transform;
            var iconImg = t.Find("Icon")?.GetComponent<Image>();
            if (iconImg == null)
            {
                iconImg = NewImage("Icon", t, Color.white);
                Stretch(iconImg.rectTransform, 10f);
                iconImg.raycastTarget = false;
                iconImg.preserveAspect = true;
                iconImg.transform.SetAsFirstSibling();
            }
            iconImg.enabled = icon != null;
            iconImg.sprite = icon;
            iconImg.color = iconTint ?? Color.white;
            SetCorner(t, "TopLeft", topLeft, TextAnchor.UpperLeft);
            SetCorner(t, "BottomRight", bottomRight, TextAnchor.LowerRight);
        }

        private static void SetCorner(Transform cell, string name, string text, TextAnchor align)
        {
            var label = cell.Find(name)?.GetComponent<Text>();
            if (label == null)
            {
                if (string.IsNullOrEmpty(text)) return;
                label = NewText(name, cell, 20, align);
                Stretch(label.rectTransform, 6f);
                label.supportRichText = true;
                AddOutline(label);
            }
            if (label.text != (text ?? "")) label.text = text ?? "";
        }

        /// <summary>Background tint for a consumable cell (buff grade colour, HP/MP by liquid).</summary>
        public static Color ConsumableFrame(ConsumableDef def) =>
            Color.Lerp(def.IsBuff ? ItemTooltips.GradeTint(def.Grade) : ItemIcons.LiquidColor(def.Kind), Color.black, 0.55f);

        public static Color EquipmentFrame(ItemInstance item) => Color.Lerp(ItemCatalog.GradeColor(item.Grade), Color.black, 0.45f);

        public static string GradeBadge(ConsumableDef def) => def.IsBuff ? $"<size=24><b>{def.Grade}</b></size>" : null;
    }

    /// <summary>Korean description text for every item kind (shared by all tooltips).</summary>
    public static class ItemTooltips
    {
        private static readonly string[] TypeNames = { "무기", "보조무기", "투구", "갑옷", "장갑", "신발", "목걸이", "반지", "어깨", "팔찌", "바지" };
        private static readonly string[] ClassNames = { "방벽수", "칼날무희", "별자리술사", "추적자", "샘지기" };

        public static string TypeName(ItemSlotType type) => (int)type < TypeNames.Length ? TypeNames[(int)type] : type.ToString();

        /// <summary>"착용 직업: 칼날무희" for exclusive gear, null otherwise.</summary>
        public static string ClassLine(ItemInstance item)
        {
            if (item == null || item.RequiredClass < 0) return null;
            var data = PrototypeBootstrap.Instance != null ? PrototypeBootstrap.Instance.FindClass((ClassId)item.RequiredClass) : null;
            string name = data != null ? data.DisplayName
                : item.RequiredClass < ClassNames.Length ? ClassNames[item.RequiredClass] : item.RequiredClass.ToString();
            return $"착용 직업: {name}";
        }

        /// <summary>5등급 grey … 1등급 orange (potion grades; independent of equipment grades).</summary>
        public static Color GradeTint(int grade)
        {
            switch (grade)
            {
                case 1: return new Color(1f, 0.6f, 0.25f);
                case 2: return new Color(0.8f, 0.5f, 1f);
                case 3: return new Color(0.4f, 0.7f, 1f);
                case 4: return new Color(0.5f, 0.95f, 0.5f);
                default: return new Color(0.85f, 0.85f, 0.85f);
            }
        }

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static string Consumable(ConsumableDef def)
        {
            if (def == null) return null;
            var color = def.IsBuff ? GradeTint(def.Grade) : ItemIcons.LiquidColor(def.Kind);
            var sb = new StringBuilder();
            sb.Append($"<size=32><color=#{Hex(color)}>{def.Name}</color></size>\n");
            sb.Append(def.IsBuff ? "<color=#AAAAAA>버프 물약</color>\n\n" : "<color=#AAAAAA>회복 물약</color>\n\n");
            sb.Append($"{def.Describe()}\n");
            sb.Append(def.IsBuff
                ? "<color=#AAAAAA>같은 물약을 다시 마시면 더 강한 효과와 더 긴 시간이 남습니다. 쓰러지면 사라집니다.</color>\n"
                : $"<color=#AAAAAA>{ConsumableService.PotionCooldown:0}초에 하나씩 마실 수 있습니다. 물약 회복량 옵션만큼 더 회복합니다.</color>\n");
            sb.Append(def.SoldInShop
                ? $"\n<color=#FFD25A>상점가 {def.Price:N0} 골드</color>"
                : "\n<color=#E39CFF>상점 미판매 · 레이드 보상으로 획득</color>");
            return sb.ToString();
        }

        public static string Equipment(ItemInstance item, EquipmentSet worn = null)
        {
            if (item == null) return null;
            var sb = new StringBuilder();
            sb.Append($"<size=32><color=#{Hex(ItemCatalog.GradeColor(item.Grade))}>{item.DisplayName}</color></size>\n");
            sb.Append($"<color=#{Hex(ItemCatalog.GradeColor(item.Grade))}>{ItemGrades.DisplayName(item.Grade)}</color> " +
                      $"<color=#AAAAAA>{TypeName(item.SlotType)} · 아이템 Lv.{item.ItemLevel} · 착용 Lv.{item.RequiredLevel}</color>\n\n");
            string cls = ClassLine(item);
            if (cls != null) sb.Append($"<color=#FFB27A>{cls}</color>\n");
            sb.Append($"<b>{ItemStats.Format(item.MainStat, item.EffectiveMainValue)}</b>\n");
            if (item.HasSub) sb.Append($"<b>{ItemStats.Format(item.SubStat, item.EffectiveSubValue)}</b>\n");
            AppendOptions(sb, item);
            AppendSet(sb, item, worn?.Slots);
            sb.Append($"\n<color=#FFD25A>판매 {item.SellPrice:N0} 골드</color> <color=#8CD8FF>· 분해 파편 조각 {item.DismantleShards}</color>");
            return sb.ToString();
        }

        /// <summary>Bag items: the description plus the comparison with what the current character wears.</summary>
        public static string EquipmentWithComparison(ItemInstance item, PlayerProgression progression)
        {
            if (item == null) return null;
            var sb = new StringBuilder(Equipment(item, progression != null ? progression.Equipment : null));
            sb.Append('\n');
            AppendComparison(sb, item, progression);
            return sb.ToString();
        }

        /// <summary>
        /// 장비 비교: 전투력 as numbers (before → after, ±N) and every stat that changes against the item in the slot it would
        /// replace (rings: the ring slot it improves most).
        /// </summary>
        public static void AppendComparison(StringBuilder sb, ItemInstance item, PlayerProgression progression, bool compact = false)
        {
            if (item == null || progression == null || progression.Class == null) return;
            bool wearable = item.CanBeWornBy((int)progression.Class.Id) && item.RequiredLevel <= progression.Level;
            GearBalance.Compare(progression, item, out var slot, out int before, out int after);
            var current = progression.Equipment[slot];
            string target = current != null ? current.DisplayName : "빈 칸";
            if (compact)
            {
                // Bag detail column: two lines; the stat-by-stat list is in the hold tooltip.
                sb.Append($"<color=#AAAAAA>비교: {target}</color>\n");
                sb.Append(wearable ? $"전투력 {before:N0} → {after:N0} {SignedInt(after - before)}\n" : "<color=#FF7766>착용 불가</color>\n");
                return;
            }
            sb.Append("<color=#AAAAAA>— 착용 중인 장비와 비교 —</color>\n");
            sb.Append($"<color=#AAAAAA>대상: {target}</color>\n");
            if (wearable) sb.Append($"전투력 {before:N0} → {after:N0} {SignedInt(after - before)}\n");
            else sb.Append("<color=#FF7766>착용할 수 없어 전투력은 비교하지 않습니다</color>\n");

            var mine = new StatBonus();
            item.AddTo(ref mine);
            var theirs = new StatBonus();
            current?.AddTo(ref theirs);
            for (int i = 0; i < ItemStats.Count; i++)
            {
                var stat = (ItemStat)i;
                float diff = mine[stat] - theirs[stat];
                if (Mathf.Abs(diff) < 0.005f) continue;
                string value = ItemStats.IsPercent(stat) ? $"{Mathf.Abs(diff):0.#}%" : $"{Mathf.Abs(diff):0.#}";
                sb.Append(diff > 0f
                    ? $"{ItemStats.DisplayName(stat)} <color=#7CFF9A>+{value}</color>\n"
                    : $"{ItemStats.DisplayName(stat)} <color=#FF7766>−{value}</color>\n");
            }
        }

        /// <summary>"(+545)" green, "(−120)" red, "(±0)" grey.</summary>
        public static string SignedInt(int delta) =>
            delta > 0 ? $"<color=#7CFF9A>(+{delta:N0})</color>"
            : delta < 0 ? $"<color=#FF7766>(−{-delta:N0})</color>"
            : "<color=#AAAAAA>(±0)</color>";

        public static string SkillBook(SkillData skill, string className)
        {
            if (skill == null) return null;
            var sb = new StringBuilder();
            sb.Append($"<size=32><color=#{Hex(Color.Lerp(skill.EffectColor, Color.white, 0.4f))}>{skill.DisplayName}</color></size>\n");
            sb.Append($"<color=#AAAAAA>{className} 스킬서 · Lv.{skill.UnlockLevel}부터 사용</color>\n\n");
            sb.Append($"피해 {skill.DamageMultiplier * 100f:0}%");
            if (skill.BonusMultiplier > 0f) sb.Append($" (조건부 +{skill.BonusMultiplier * 100f:0}%)");
            sb.Append($"\n쿨타임 {skill.Cooldown:0.#}초 · MP {skill.EffectiveManaCost}\n");
            sb.Append($"사거리 {skill.Range:0.#}m · 범위 {skill.Radius:0.#}m");
            if (skill.Duration > 0f) sb.Append($" · 지속 {skill.Duration:0.#}초");
            sb.Append("\n");
            sb.Append(skill.UnlockLevel > 1
                ? $"\n<color=#FFD25A>상점가 {TownServices.SkillBookPrice(skill):N0} 골드</color>"
                : "\n<color=#8CFFA0>처음부터 익히고 있는 기본 스킬</color>");
            return sb.ToString();
        }

        /// <summary>Regular option lines, then 특수 옵션 (영웅 이상) in their own colour.</summary>
        public static void AppendOptions(StringBuilder sb, ItemInstance item)
        {
            foreach (var o in item.Options)
                if (!ItemStats.IsSpecial(o.Stat)) sb.Append($"{ItemStats.Format(o.Stat, o.Value)}\n");
            bool header = false;
            foreach (var o in item.Options)
            {
                if (!ItemStats.IsSpecial(o.Stat)) continue;
                if (!header)
                {
                    sb.Append("<color=#FFB45A>— 특수 옵션 —</color>\n");
                    header = true;
                }
                sb.Append($"<color=#FFD08A>{ItemStats.Format(o.Stat, o.Value)}</color>\n");
            }
        }

        /// <summary>
        /// Set block: name, worn count, every tier (lit when active) with grade-scaled numbers. Without a worn set
        /// (shop/storage) the numbers use this piece's own grade.
        /// </summary>
        public static void AppendSet(StringBuilder sb, ItemInstance item, ItemInstance[] worn)
        {
            var set = ItemSets.Find(item?.SetId);
            if (set == null) return;
            int count = worn != null ? ItemSets.CountWorn(worn, set.Id) : 0;
            float scale = !set.ScalesWithGrade ? 1f
                : worn != null && count > 0 ? ItemSets.ScaleFor(set, worn) : ItemSets.GradeScale(item.Grade);
            int level = worn != null && count > 0 ? ItemSets.LowestItemLevel(worn, set.Id) : item.ItemLevel;
            float levelScale = set.ScalesWithGrade ? ItemSets.LevelScale(level) : 1f;
            sb.Append($"\n<color=#E39CFF>세트: {set.Name} ({count}/{set.PieceCount})</color>");
            if (set.ScalesWithGrade) sb.Append($" <color=#AAAAAA>×{scale:0.###} (가장 낮은 등급) · 공격/방어/HP는 Lv.{level} 기준</color>");
            sb.Append("\n");
            foreach (var tier in set.Tiers)
            {
                var parts = new List<string>();
                foreach (var o in tier.Bonuses) parts.Add(ItemStats.Format(o.Stat, ItemSets.Scaled(o, scale, levelScale)));
                if (tier.Effect != SetEffect.None) parts.Add(EffectText(tier.Effect, scale));
                string color = count >= tier.Pieces ? "#E39CFF" : "#777777";
                sb.Append($"<color={color}>{tier.Pieces}세트: {string.Join(", ", parts)}</color>\n");
            }
            if (!set.ScalesWithGrade) sb.Append("<color=#777777>(더 이상 획득할 수 없는 세트)</color>\n");
        }

        /// <summary>Korean text of a conditional set effect at a grade scale.</summary>
        public static string EffectText(SetEffect effect, float scale)
        {
            string P(float v) => $"{ItemGenerator.RoundOption(ItemStat.SkillDamagePct, v * 100f * scale):0.#}%";
            switch (effect)
            {
                case SetEffect.LowHealthGuard: return $"HP 50% 이하일 때 받는 피해 감소 +{P(SetEffectController.LowHealthGuard)}";
                case SetEffect.ComboFury: return $"스킬 사용 후 4초간 일반 공격 피해 +{P(SetEffectController.ComboFuryBonus)}";
                case SetEffect.StarAlignment: return $"별 3개 이상이 놓여 있으면 스킬 피해 +{P(SetEffectController.StarAlignmentBonus)}";
                case SetEffect.TrapHunter: return $"내 약점 표식이 붙은 적에게 주는 피해 +{P(SetEffectController.TrapHunterBonus)}";
                case SetEffect.Judgement:
                    return $"아군 회복 시 회복량의 {P(SetEffectController.JudgementDamageRatio)}만큼 주변 적 2명에게 피해, " +
                           $"회복하거나 샘 안의 적을 스킬로 맞히면 4초간 스킬 피해 +{P(SetEffectController.JudgementBuff)}";
                default: return "";
            }
        }

        private static string Options(IList<ItemOption> options)
        {
            var parts = new List<string>();
            foreach (var o in options) parts.Add(ItemStats.Format(o.Stat, o.Value));
            return string.Join(", ", parts);
        }
    }
}
