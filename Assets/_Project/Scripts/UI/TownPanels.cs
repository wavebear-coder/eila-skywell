using System;
using System.Collections.Generic;
using ProjectJ.Core.Cosmetics;
using ProjectJ.Core.Growth;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Vertical scrolling list built from code (rows are plain RectTransforms of fixed height).</summary>
    internal sealed class ScrollList
    {
        private readonly RectTransform _content;
        private readonly float _width;
        private float _y;

        public RectTransform Root { get; }

        public ScrollList(Transform parent, Vector2 anchoredPosition, Vector2 size)
        {
            var bg = NewImage("List", parent, new Color(0f, 0f, 0f, 0.25f));
            Root = bg.rectTransform;
            Anchor(Root, new Vector2(0.5f, 0.5f), anchoredPosition, size);
            bg.gameObject.AddComponent<RectMask2D>();
            _width = size.x;

            _content = NewRect("Content", Root);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;
            _content.sizeDelta = Vector2.zero;

            var scroll = bg.gameObject.AddComponent<ScrollRect>();
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.viewport = Root;
        }

        public void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(_content.GetChild(i).gameObject);
            _y = 0f;
            _content.sizeDelta = Vector2.zero;
        }

        /// <summary>Adds a row; children use left-anchored x positions (0 = left edge of the list).</summary>
        public RectTransform AddRow(float height, Color? background = null)
        {
            var img = NewImage("Row", _content, background ?? new Color(1f, 1f, 1f, 0.05f));
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(8f, -_y - 6f);
            rt.sizeDelta = new Vector2(_width - 16f, height);
            _y += height + 8f;
            _content.sizeDelta = new Vector2(0f, _y + 6f);
            return rt;
        }

        public static Text Label(RectTransform row, string text, float x, float width, int size, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = NewText("Text", row, size, align);
            var rt = t.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(width, 0f);
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.text = text;
            return t;
        }

        public static Button Button(RectTransform row, string text, float rightX, float width, Color color, Action onClick, bool interactable = true)
        {
            var b = NewButton(row, "Button", text, 26, interactable ? color : new Color(0.25f, 0.25f, 0.28f), onClick);
            var rt = b.background.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-rightX, 0f);
            rt.sizeDelta = new Vector2(width, 56f);
            b.button.interactable = interactable;
            return b.button;
        }

        /// <summary>Item icon cell at the left of a row (hold for the description).</summary>
        public static Image Icon(RectTransform row, float x, float size, Sprite icon, Color frame, Func<string> tooltip,
            string topLeft = null, string bottomRight = null, Color? tint = null)
        {
            var cell = ItemSlot.Create(row, "Icon", icon, frame, tooltip, topLeft, bottomRight, tint);
            var rt = cell.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(size, size);
            return cell;
        }

        /// <summary>Transparent first row: "hold an icon to see what it is".</summary>
        public void HoldHint()
        {
            var row = AddRow(44f, new Color(0f, 0f, 0f, 0f));
            Label(row, "<color=#AAAAAA>아이콘을 길게 누르면 설명을 볼 수 있습니다.</color>", 12f, _width - 40f, 22);
        }
    }

    /// <summary>Shared modal frame: dim background, title, gold readout, close button.</summary>
    internal abstract class TownWindow
    {
        protected static readonly Color BuyColor = new Color(0.25f, 0.55f, 0.95f);
        protected static readonly Color Good = new Color(0.55f, 1f, 0.65f);
        protected static readonly Color Bad = new Color(1f, 0.55f, 0.45f);

        private readonly GameObject _root;
        private readonly Text _gold, _title;
        private readonly string _roleTitle;
        private readonly NpcRole? _role;
        protected readonly RectTransform Frame;

        public event Action<string, Color> Message;
        public bool IsOpen => _root.activeSelf;

        /// <param name="role">The NPC behind the window: its title then names the nearest town's NPC ("잡화상 토비").</param>
        protected TownWindow(RectTransform canvas, string name, string title, Vector2 size, NpcRole? role = null)
        {
            _roleTitle = title;
            _role = role;
            var dim = NewImage(name, canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            Frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(Frame, new Vector2(0.5f, 0.5f), Vector2.zero, size);

            var t = NewText("Title", Frame, 38, TextAnchor.MiddleLeft);
            Anchor(t.rectTransform, new Vector2(0f, 1f), new Vector2(250f, -50f), new Vector2(440f, 60f));
            t.text = title;
            t.supportRichText = true;
            _title = t;
            _gold = NewText("Gold", Frame, 28, TextAnchor.MiddleRight);
            Anchor(_gold.rectTransform, new Vector2(1f, 1f), new Vector2(-390f, -50f), new Vector2(360f, 60f));
            _gold.supportRichText = true;
            var close = NewButton(Frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));
            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                if (_role.HasValue && Boot != null) _title.text = $"{_roleTitle} {Boot.NpcNameOf(Boot.Town, _role.Value)}";
                Refresh();
            }
        }

        protected static PrototypeBootstrap Boot => PrototypeBootstrap.Instance;

        public void Refresh()
        {
            if (!IsOpen || Boot == null) return;
            var bag = Boot.Bag;
            _gold.text = $"<color=#FFD25A>골드 {bag.Gold:N0}</color>";
            Rebuild();
        }

        protected abstract void Rebuild();

        protected void Say(bool ok, string message)
        {
            Message?.Invoke(message, ok ? Good : Bad);
            Refresh();
        }

        protected static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }

    /// <summary>
    /// 잡화상 — the only place to sell equipment. 구매 tab: HP potions and the four buff families from grade 5 up to the
    /// town's zone grade (1구역 5 · 2·3구역 4 · 4구역 3, see <see cref="TownServices.ShopBestGradeOfZone"/>).
    /// 판매 tab: every bag item with its price (locked ones can't be sold) plus 일괄 판매 by grade.
    /// </summary>
    internal sealed class ShopPanel : TownWindow
    {
        private readonly ScrollList _list;
        private readonly Image _buyTab, _sellTab, _petTab, _trainTab;
        private readonly GameObject _bulkButton;
        private readonly BulkActionPopup _bulk;
        private bool _selling;
        private bool _pet, _train;

        public bool IsSelling => IsOpen && _selling;

        public ShopPanel(RectTransform canvas) : base(canvas, "ShopPanel", "잡화상", new Vector2(1200f, 820f), NpcRole.Shop)
        {
            _list = new ScrollList(Frame, new Vector2(0f, -90f), new Vector2(1140f, 580f));
            var buy = NewButton(Frame, "BuyTab", "구매", 28, Color.white, () => SetSelling(false));
            Anchor(buy.background.rectTransform, new Vector2(0f, 1f), new Vector2(130f, -130f), new Vector2(200f, 60f));
            _buyTab = buy.background;
            var sell = NewButton(Frame, "SellTab", "판매", 28, Color.white, () => SetSelling(true));
            Anchor(sell.background.rectTransform, new Vector2(0f, 1f), new Vector2(345f, -130f), new Vector2(200f, 60f));
            _sellTab = sell.background;
            var pet = NewButton(Frame, "PetTab", "펫 결정", 28, Color.white, () => SetTab(false, true, false));
            Anchor(pet.background.rectTransform, new Vector2(0f, 1f), new Vector2(560f, -130f), new Vector2(200f, 60f));
            _petTab = pet.background;
            var train = NewButton(Frame, "TrainTab", "순례 단련", 28, Color.white, () => SetTab(false, false, true));
            Anchor(train.background.rectTransform, new Vector2(0f, 1f), new Vector2(775f, -130f), new Vector2(200f, 60f));
            _trainTab = train.background;
            var bulk = NewButton(Frame, "BulkSell", "일괄 판매", 28, new Color(0.85f, 0.55f, 0.2f), OpenBulkSell);
            Anchor(bulk.background.rectTransform, new Vector2(1f, 1f), new Vector2(-150f, -130f), new Vector2(220f, 60f));
            _bulkButton = bulk.background.gameObject;
            _bulk = new BulkActionPopup(Frame);
            _bulk.Message += (m, c) => Say(true, m);
        }

        public void SetSelling(bool selling) => SetTab(selling, false, false);

        private void SetTab(bool selling, bool pet, bool train)
        {
            _selling = selling;
            _pet = pet;
            _train = train;
            _bulk.Close();
            Refresh();
        }

        protected override void Rebuild()
        {
            _list.Clear();
            var bag = Boot.Bag;
            var idle = new Color(0.22f, 0.24f, 0.3f);
            bool buying = !_selling && !_pet && !_train;
            _buyTab.color = buying ? new Color(0.25f, 0.55f, 0.95f) : idle;
            _sellTab.color = _selling ? new Color(0.85f, 0.55f, 0.2f) : idle;
            _petTab.color = _pet ? new Color(0.3f, 0.65f, 0.45f) : idle;
            _trainTab.color = _train ? new Color(0.65f, 0.45f, 0.85f) : idle;
            _bulkButton.SetActive(_selling);
            _list.HoldHint();
            if (_pet)
            {
                RebuildPet(bag);
                return;
            }
            if (_train)
            {
                RebuildTrain(bag);
                return;
            }
            if (_selling)
            {
                RebuildSell(bag);
                return;
            }
            int best = TownServices.ShopBestGrade(Boot);
            var gradeRow = _list.AddRow(44f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(gradeRow, $"<color=#8CD8FF>이 마을 잡화상은 버프 물약 {best}등급까지 판매</color>" +
                (best > ConsumableCatalog.ShopBestGrade ? $" <color=#AAAAAA>(더 높은 등급은 다음 구역 마을에서)</color>" : ""), 12f, 1100f, 22);
            foreach (var def in ConsumableCatalog.ShopStockFor(best))
            {
                var row = _list.AddRow(100f);
                var d = def;
                ScrollList.Icon(row, 14f, 88f, ItemIcons.Consumable(def), ItemSlot.ConsumableFrame(def),
                    () => ItemTooltips.Consumable(d), ItemSlot.GradeBadge(def));
                ScrollList.Label(row, $"<color=#FFD25A>{def.Price:N0}</color> 골드", 140f, 240f, 28);
                ScrollList.Label(row, $"<color=#AAAAAA>보유</color> {bag.CountOf(def.Id)}", 400f, 200f, 26);
                string id = def.Id;
                ScrollList.Button(row, "10개", 14f, 100f, BuyColor, () => Buy(id, 10), bag.Gold >= def.Price * 10);
                ScrollList.Button(row, "1개", 124f, 100f, BuyColor, () => Buy(id, 1), bag.Gold >= def.Price);
            }
        }

        private void Buy(string id, int count)
        {
            bool ok = TownServices.BuyConsumable(Boot, id, count, out var msg);
            Say(ok, msg);
        }

        /// <summary>펫 결정 tab: 소 · 중 · 대 for gold, 하루 5개 (계정 합산).</summary>
        private void RebuildPet(Inventory bag)
        {
            int left = Boot.PetSale != null ? Boot.PetSale.Remaining : 0;
            var info = _list.AddRow(44f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(info, $"<color=#8CD8FF>펫 경험치 결정 판매 — 오늘 남은 구매 {left}/{PetExpSaleRules.DailyLimit}개 (계정 합산, 0시 초기화)</color>", 12f, 1100f, 22);
            for (int i = 0; i < 3; i++)
            {
                var item = (PetExpItem)i;
                var row = _list.AddRow(100f);
                int price = PetExpSaleRules.PriceOf(item);
                ScrollList.Label(row, $"{PetDungeonRules.NameOf(item)}\n<size=20><color=#AAAAAA>펫 경험치 +{PetDungeonRules.ExpOf(item):N0}</color></size>", 20f, 520f, 28);
                ScrollList.Label(row, $"<color=#FFD25A>{price:N0}</color> 골드", 560f, 260f, 26);
                ScrollList.Label(row, $"<color=#AAAAAA>보유</color> {Boot.Cosmetics.PetExpItemCount(item)}", 840f, 120f, 24);
                ScrollList.Button(row, "구매", 14f, 140f, BuyColor, () => BuyPet(item), left > 0 && bag.Gold >= price);
            }
        }

        private void BuyPet(PetExpItem item)
        {
            bool ok = TownServices.BuyPetExp(Boot, item, out var msg);
            Say(ok, msg);
        }

        /// <summary>순례 단련 tab: the current character's 단계, next price, and 필드 한정 효과.</summary>
        private void RebuildTrain(Inventory bag)
        {
            var player = PrototypeBootstrap.Player;
            var progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            if (progression == null) return;
            var p = progression.Progress;
            int steps = p.Training;
            float bonus = PilgrimTraining.Bonus(steps) * 100f;
            var info = _list.AddRow(150f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(info,
                $"<color=#E0B8FF>순례 단련 {steps}/{PilgrimTraining.MaxSteps}단계</color>  <color=#AAAAAA>공격력 · 방어력 · 최대 HP 각 +{bonus:0.0}%</color>\n" +
                "<size=20><color=#AAAAAA>필드 몬스터 상대로만 적용 (보스 · 레이드 · 던전 · PvP 제외). 캐릭터별 단련.</color></size>", 12f, 1100f, 26);
            var row = _list.AddRow(100f);
            if (steps >= PilgrimTraining.MaxSteps)
            {
                ScrollList.Label(row, "<color=#8CFFA0>최대 단계입니다</color>", 20f, 800f, 28);
                return;
            }
            int next = steps + 1;
            int price = PilgrimTraining.PriceOf(next);
            bool levelOk = p.Level >= PilgrimTraining.RequiredLevel(next);
            ScrollList.Label(row, $"{next}단계" + (levelOk ? "" : $"\n<size=18><color=#FF8C78>Lv.{PilgrimTraining.RequiredLevel(next)}부터</color></size>"), 20f, 360f, 28);
            ScrollList.Label(row, $"<color=#FFD25A>{price:N0}</color> 골드", 400f, 320f, 26);
            ScrollList.Button(row, "단련", 14f, 140f, BuyColor, BuyTrain, levelOk && bag.Gold >= price);
        }

        private void BuyTrain()
        {
            bool ok = TownServices.BuyTraining(Boot, out var msg);
            Say(ok, msg);
        }

        private void RebuildSell(Inventory bag)
        {
            if (bag.Items.Count == 0)
            {
                var empty = _list.AddRow(80f);
                ScrollList.Label(empty, "<color=#AAAAAA>가방에 팔 장비가 없습니다.</color>", 20f, 800f, 26);
                return;
            }
            var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            foreach (var item in bag.Items)
            {
                var row = _list.AddRow(100f);
                var it = item;
                ScrollList.Icon(row, 14f, 88f, ItemIcons.For(item), ItemSlot.EquipmentFrame(item),
                    () => ItemTooltips.EquipmentWithComparison(it, progression),
                    item.Enhance > 0 ? $"<color=#FFD25A>+{item.Enhance}</color>" : null);
                string grade = $"<color=#{Hex(ItemCatalog.GradeColor(item.Grade))}>{item.DisplayName}</color>";
                ScrollList.Label(row, item.Locked ? $"{grade}  <color=#FFD25A><size=20>잠금</size></color>" : grade, 120f, 520f, 26);
                ScrollList.Label(row, $"<color=#FFD25A>{item.SellPrice:N0}</color> 골드", 660f, 200f, 26);
                long uid = item.Uid;
                ScrollList.Button(row, item.Locked ? "잠김" : "판매", 14f, 140f, new Color(0.85f, 0.55f, 0.2f), () => Sell(uid), !item.Locked);
            }
        }

        private void Sell(long uid)
        {
            var bag = Boot.Bag;
            var item = bag.Find(uid);
            if (item == null) return;
            int price = item.SellPrice;
            bool ok = bag.Sell(uid);
            Say(ok, ok ? $"판매: {item.DisplayName} · 골드 +{price:N0}" : "잠긴 아이템은 팔 수 없습니다");
        }

        private void OpenBulkSell()
        {
            var bag = Boot.Bag;
            var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
            var keep = InventoryPanel.KeepUpgradesFor(progression);
            _bulk.Open("일괄 판매", "판매", grades =>
            {
                var list = bag.BulkCandidates(grades, keep);
                long gold = 0;
                foreach (var i in list) gold += i.SellPrice;
                return (list.Count, $"<color=#FFD25A>골드 +{gold:N0}</color>");
            }, grades =>
            {
                var (count, gold) = bag.SellAll(grades, keep);
                Refresh();
                return count > 0 ? $"{count}개 판매: 골드 +{gold:N0}" : null;
            });
        }

    }

    /// <summary>스킬서 상인: per-class tabs; books for every skill above Lv.1, learned per class.</summary>
    internal sealed class SkillBookPanel : TownWindow
    {
        private readonly ScrollList _list;
        private readonly List<(Image bg, ClassId id)> _tabs = new List<(Image, ClassId)>();
        private ClassId _selected;
        private bool _selectedSet;

        public SkillBookPanel(RectTransform canvas) : base(canvas, "SkillBookPanel", "스킬서 상인", new Vector2(1200f, 820f), NpcRole.SkillBooks)
        {
            _list = new ScrollList(Frame, new Vector2(0f, -90f), new Vector2(1140f, 580f));
        }

        private void BuildTabs()
        {
            if (_tabs.Count > 0 || Boot == null || Boot.Classes == null) return;
            float x = -460f;
            foreach (var cls in Boot.Classes)
            {
                if (cls == null) continue;
                var id = cls.Id;
                var b = NewButton(Frame, $"Tab{id}", cls.DisplayName, 26, Color.white, () =>
                {
                    _selected = id;
                    Refresh();
                });
                Anchor(b.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(x, -130f), new Vector2(210f, 56f));
                _tabs.Add((b.background, id));
                x += 230f;
            }
        }

        protected override void Rebuild()
        {
            BuildTabs();
            if (!_selectedSet && Boot.CurrentClass != null)
            {
                _selected = Boot.CurrentClass.Id; // open on the class being played
                _selectedSet = true;
            }
            foreach (var (bg, id) in _tabs)
            {
                var cls = Boot.FindClass(id);
                var c = cls != null ? cls.Color : Color.gray;
                bg.color = id == _selected ? Color.Lerp(c, Color.white, 0.15f) : Color.Lerp(c, Color.black, 0.6f);
            }

            _list.Clear();
            var data = Boot.FindClass(_selected);
            if (data == null) return;
            var progress = Boot.ProgressOf(_selected);
            _list.HoldHint();
            foreach (var skill in data.Skills)
            {
                if (skill == null || skill.IsAwakening) continue; // 각성 스킬: no book
                var row = _list.AddRow(100f);
                bool innate = skill.UnlockLevel <= 1;
                bool known = innate || progress.Knows(skill.Id);
                bool levelOk = progress.Level >= skill.UnlockLevel;
                var sk = skill;
                string clsName = data.DisplayName;
                ScrollList.Icon(row, 14f, 88f, ItemIcons.SkillBook, new Color(0.14f, 0.15f, 0.2f), () => ItemTooltips.SkillBook(sk, clsName),
                    null, $"<size=16>Lv.{skill.UnlockLevel}</size>", Color.Lerp(skill.EffectColor, Color.white, 0.25f));
                // Every book shares one icon, so the skill name stays readable next to it.
                ScrollList.Label(row, $"<color=#{Hex(Color.Lerp(skill.EffectColor, Color.white, 0.4f))}>{skill.DisplayName}</color>" +
                                      $"\n<size=18><color=#AAAAAA>쿨타임 {skill.Cooldown:0.#}초 · MP {skill.EffectiveManaCost}</color></size>",
                    120f, 600f, 28);
                if (innate)
                {
                    ScrollList.Label(row, "<color=#8CFFA0>기본 스킬</color>", 760f, 200f, 24);
                    continue;
                }
                int price = TownServices.SkillBookPrice(skill);
                ScrollList.Label(row, known
                    ? "<color=#8CFFA0>습득함</color>"
                    : $"<color=#FFD25A>{price:N0}</color> 골드{(levelOk ? "" : $"\n<size=18><color=#FF8C78>Lv.{skill.UnlockLevel}부터 사용</color></size>")}",
                    760f, 200f, 24);
                if (!known)
                {
                    var s = skill;
                    var cls = _selected;
                    ScrollList.Button(row, "구매", 14f, 140f, BuyColor, () =>
                    {
                        bool ok = TownServices.BuySkillBook(Boot, cls, s, out var msg);
                        Say(ok, msg);
                    }, Boot.Bag.Gold >= price);
                }
            }
            var note = _list.AddRow(60f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(note, "<color=#AAAAAA>스킬서는 구매 즉시 해당 직업이 익힙니다. 레벨이 낮으면 해금 레벨부터 사용할 수 있습니다.</color>",
                20f, 1080f, 22);
        }
    }

    /// <summary>
    /// 창고지기: 창고 grid (left) with 맡기기 · 찾기 under it, 가방 grid (right). Tap items to select (tap again to deselect);
    /// 맡기기 moves the selected 가방 items into the 창고, 찾기 moves the selected 창고 items into the 가방. Equipped items stay worn.
    /// </summary>
    internal sealed class StoragePanel : TownWindow
    {
        private const int Columns = 4, Rows = 5;
        private const float Left = 50f, Top = -150f;
        private static readonly float PaneWidth = ItemGrid.WidthFor(Columns);

        private readonly ItemGrid _storageGrid, _bagGrid;
        private readonly Text _bagTitle, _storageTitle;
        private readonly (Button button, Image background, Text label) _expand1, _expand10, _deposit, _withdraw;
        private readonly HashSet<long> _pickBag = new HashSet<long>(), _pickStorage = new HashSet<long>();

        public StoragePanel(RectTransform canvas) : base(canvas, "StoragePanel", "창고지기", new Vector2(1100f, 840f), NpcRole.Storage)
        {
            float bagLeft = 1100f - Left - PaneWidth;
            _storageTitle = NewText("StorageTitle", Frame, 26, TextAnchor.MiddleLeft);
            Anchor(_storageTitle.rectTransform, new Vector2(0f, 1f), new Vector2(Left + 105f, -120f), new Vector2(210f, 40f));
            _storageTitle.supportRichText = true;
            // 창고 칸 확장 (샘결정, 가방과 같은 값).
            _expand1 = NewButton(Frame, "StorageExpand1", "", 18, BuyColor, () => OnExpand(1));
            Anchor(_expand1.background.rectTransform, new Vector2(0f, 1f), new Vector2(Left + 270f, -118f), new Vector2(106f, 48f));
            _expand1.label.supportRichText = true;
            _expand10 = NewButton(Frame, "StorageExpand10", "", 18, BuyColor, () => OnExpand(10));
            Anchor(_expand10.background.rectTransform, new Vector2(0f, 1f), new Vector2(Left + 380f, -118f), new Vector2(106f, 48f));
            _expand10.label.supportRichText = true;

            _bagTitle = NewText("BagTitle", Frame, 26, TextAnchor.MiddleLeft);
            Anchor(_bagTitle.rectTransform, new Vector2(0f, 1f), new Vector2(bagLeft + PaneWidth * 0.5f, -120f), new Vector2(PaneWidth, 40f));
            _bagTitle.supportRichText = true;

            var progression = new Func<PlayerProgression>(() => PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null);
            _storageGrid = new ItemGrid(Frame, "Storage", new Vector2(Left, Top), Columns, Rows)
            {
                Capacity = () => Boot != null ? Boot.Storage.Capacity : 0,
                ItemAt = i => Boot != null && i < Boot.Storage.Items.Count ? Boot.Storage.Items[i] : null,
                IsSelected = item => _pickStorage.Contains(item.Uid),
                Tooltip = item => ItemTooltips.Equipment(item),
            };
            _storageGrid.Clicked += i => Toggle(_pickStorage, Boot.Storage.Items, i);
            _bagGrid = new ItemGrid(Frame, "Bag", new Vector2(bagLeft, Top), Columns, Rows)
            {
                Capacity = () => Boot != null ? Boot.Bag.Capacity : 0,
                ItemAt = i => Boot != null && i < Boot.Bag.Items.Count ? Boot.Bag.Items[i] : null,
                IsSelected = item => _pickBag.Contains(item.Uid),
                ShowUpgrade = item => progression() != null && InventoryPanel.IsUpgrade(item, progression()),
                Tooltip = item => ItemTooltips.Equipment(item),
            };
            _bagGrid.Clicked += i => Toggle(_pickBag, Boot.Bag.Items, i);

            // Under the 창고: 맡기기 (가방 → 창고) · 찾기 (창고 → 가방).
            float buttonY = Top - Rows * ItemGrid.Step - 40f;
            _deposit = NewButton(Frame, "Deposit", "맡기기", 28, new Color(0.3f, 0.5f, 0.4f), OnDeposit);
            Anchor(_deposit.background.rectTransform, new Vector2(0f, 1f), new Vector2(Left + 106f, buttonY), new Vector2(210f, 62f));
            _withdraw = NewButton(Frame, "Withdraw", "찾기", 28, new Color(0.25f, 0.45f, 0.7f), OnWithdraw);
            Anchor(_withdraw.background.rectTransform, new Vector2(0f, 1f), new Vector2(Left + PaneWidth - 106f, buttonY), new Vector2(210f, 62f));
            var hint = NewText("Hint", Frame, 20, TextAnchor.MiddleCenter);
            Anchor(hint.rectTransform, new Vector2(0f, 1f), new Vector2(bagLeft + PaneWidth * 0.5f, buttonY), new Vector2(PaneWidth, 62f));
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.text = "눌러서 선택 · 다시 누르면 취소\n가방 선택 → 맡기기 · 창고 선택 → 찾기";
            hint.color = new Color(1f, 1f, 1f, 0.55f);
        }

        private void Toggle(HashSet<long> picks, List<ItemInstance> items, int index)
        {
            if (index < 0 || index >= items.Count) return;
            long uid = items[index].Uid;
            if (!picks.Remove(uid)) picks.Add(uid);
            Refresh();
        }

        protected override void Rebuild()
        {
            var bag = Boot.Bag;
            var storage = Boot.Storage;
            // Drop picks that moved or vanished.
            _pickBag.RemoveWhere(uid => bag.Find(uid) == null);
            _pickStorage.RemoveWhere(uid => storage.Find(uid) == null);

            _storageTitle.text = $"창고 {storage.Items.Count}/{storage.Capacity}";
            _bagTitle.text = $"가방 {bag.Items.Count}/{bag.Capacity}";
            int crystals = Boot.Cosmetics.Crystals;
            SetExpand(_expand1, 1, storage.ExpandableSlots, crystals);
            SetExpand(_expand10, 10, storage.ExpandableSlots, crystals);
            _deposit.label.text = _pickBag.Count > 0 ? $"맡기기 ({_pickBag.Count})" : "맡기기";
            _deposit.button.interactable = _pickBag.Count > 0 && !storage.IsFull;
            _withdraw.label.text = _pickStorage.Count > 0 ? $"찾기 ({_pickStorage.Count})" : "찾기";
            _withdraw.button.interactable = _pickStorage.Count > 0 && !bag.IsFull;
            _storageGrid.Refresh();
            _bagGrid.Refresh();
        }

        private void OnDeposit()
        {
            int moved = TownServices.DepositMany(Boot, _pickBag, out var msg);
            _pickBag.Clear();
            Say(moved > 0, msg);
        }

        private void OnWithdraw()
        {
            int moved = TownServices.WithdrawMany(Boot, _pickStorage, out var msg);
            _pickStorage.Clear();
            Say(moved > 0, msg);
        }

        private static void SetExpand((Button button, Image background, Text label) b, int slots, int left, int crystals)
        {
            int n = Math.Min(slots, left);
            b.label.text = n > 0 ? $"+{n}칸\n<size=15>샘결정 {n * Inventory.ExpandCostPerSlot}</size>" : "최대";
            b.button.interactable = n > 0 && crystals >= n * Inventory.ExpandCostPerSlot;
        }

        private void OnExpand(int slots)
        {
            var storage = Boot.Storage;
            int bought = storage.Expand(Boot.Cosmetics, slots);
            if (bought > 0)
            {
                Boot.MarkDirty();
                Say(true, $"창고 +{bought}칸 ({storage.Capacity}/{Storage.MaxCapacity}) · 샘결정 -{bought * Inventory.ExpandCostPerSlot}");
            }
            else Say(false, storage.ExpandableSlots <= 0 ? "창고가 최대 칸 수입니다" : "샘결정이 부족합니다");
        }
    }

    /// <summary>텔레포터: paid jumps to each hunting ground's entrance.</summary>
    internal sealed class TeleportPanel : TownWindow
    {
        private readonly ScrollList _list;

        public TeleportPanel(RectTransform canvas) : base(canvas, "TeleportPanel", "텔레포터", new Vector2(1000f, 640f), NpcRole.Teleporter)
        {
            _list = new ScrollList(Frame, new Vector2(0f, -40f), new Vector2(940f, 500f));
        }

        protected override void Rebuild()
        {
            _list.Clear();
            int level = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>().Level : 1;
            foreach (var d in Boot.TeleportDestinations())
            {
                var row = _list.AddRow(90f);
                ScrollList.Label(row, d.Name, 20f, 380f, 30);
                string lv = level + 2 < d.RecommendedLevel ? $"<color=#FF8C78>권장 Lv.{d.RecommendedLevel}+</color>" : $"<color=#AAAAAA>권장 Lv.{d.RecommendedLevel}+</color>";
                ScrollList.Label(row, lv, 400f, 200f, 22);
                ScrollList.Label(row, $"<color=#FFD25A>{d.Price:N0}</color> 골드", 600f, 150f, 24);
                var dest = d;
                ScrollList.Button(row, "이동", 14f, 130f, BuyColor, () =>
                {
                    bool ok = TownServices.Teleport(Boot, dest, out var msg);
                    Say(ok, msg);
                    if (ok) SetOpen(false);
                }, Boot.Bag.Gold >= d.Price);
            }
            var note = _list.AddRow(50f, new Color(0f, 0f, 0f, 0f));
            ScrollList.Label(note, "<color=#AAAAAA>마을로 돌아올 때는 상단의 「귀환」을 사용하세요.</color>", 20f, 880f, 22);
        }
    }

    /// <summary>물약 가방: owned consumables with a use button (buffs show their remaining time on the HUD).</summary>
    internal sealed class PotionPanel : TownWindow
    {
        private readonly ScrollList _list;

        private static readonly (ConsumableKind kind, string name)[] Families =
        {
            (ConsumableKind.Strength, "힘"), (ConsumableKind.Accuracy, "명중"), (ConsumableKind.Evasion, "회피"), (ConsumableKind.Defense, "방어"),
        };
        private readonly Image[] _keepBg = new Image[4];
        private readonly Text[] _keepText = new Text[4];

        public PotionPanel(RectTransform canvas) : base(canvas, "PotionPanel", "물약", new Vector2(1000f, 760f))
        {
            var caption = NewText("KeepCaption", Frame, 22, TextAnchor.MiddleLeft);
            Anchor(caption.rectTransform, new Vector2(0f, 1f), new Vector2(150f, -125f), new Vector2(240f, 50f));
            caption.text = "버프 자동 유지\n<size=16>전투 중 끝나면 다시 마심</size>";
            caption.supportRichText = true;
            caption.color = new Color(1f, 1f, 1f, 0.7f);
            for (int i = 0; i < Families.Length; i++)
            {
                var kind = Families[i].kind;
                var b = NewButton(Frame, $"Keep{kind}", "", 24, Color.white, () =>
                {
                    GameSettings.SetBuffAutoKeep(kind, !GameSettings.BuffAutoKeep(kind));
                    Refresh();
                });
                Anchor(b.background.rectTransform, new Vector2(0f, 1f), new Vector2(380f + i * 150f, -125f), new Vector2(140f, 54f));
                _keepBg[i] = b.background;
                _keepText[i] = b.label;
            }
            _list = new ScrollList(Frame, new Vector2(0f, -75f), new Vector2(940f, 540f));
        }

        protected override void Rebuild()
        {
            for (int i = 0; i < Families.Length; i++)
            {
                bool on = GameSettings.BuffAutoKeep(Families[i].kind);
                _keepBg[i].color = on ? new Color(1f, 0.7f, 0.3f, 0.95f) : new Color(0.25f, 0.26f, 0.3f, 0.95f);
                _keepText[i].text = $"{Families[i].name} {(on ? "ON" : "OFF")}";
            }
            _list.Clear();
            var bag = Boot.Bag;
            int shown = 0;
            _list.HoldHint();
            foreach (var def in ConsumableCatalog.All)
            {
                int n = bag.CountOf(def.Id);
                if (n <= 0) continue;
                shown++;
                var row = _list.AddRow(100f);
                var d = def;
                ScrollList.Icon(row, 14f, 88f, ItemIcons.Consumable(def), ItemSlot.ConsumableFrame(def),
                    () => ItemTooltips.Consumable(d), ItemSlot.GradeBadge(def));
                ScrollList.Label(row, $"<color=#CCCCCC>보유</color> {n}", 140f, 240f, 26);
                string id = def.Id;
                ScrollList.Button(row, "사용", 14f, 130f, new Color(0.3f, 0.55f, 0.4f), () =>
                {
                    var r = ConsumableService.Use(id, PrototypeBootstrap.Player, Boot.Bag);
                    if (r == UseResult.Used) Refresh();
                    else Say(false, ConsumableService.Message(r));
                });
            }
            if (shown == 0)
            {
                var row = _list.AddRow(60f, new Color(0f, 0f, 0f, 0f));
                ScrollList.Label(row, "<color=#AAAAAA>물약이 없습니다 — 마을의 잡화상 모라에게서 구매하세요.</color>", 20f, 880f, 24);
            }
        }
    }
}
