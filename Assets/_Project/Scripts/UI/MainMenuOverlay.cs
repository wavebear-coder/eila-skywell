using System;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 전체 메뉴 (top-right ≡): covers the screen. Left = character card (name · Lv · 직업 · 전투력 · 서버);
    /// right = icon tiles grouped by section (성장 · 콘텐츠 · 상점 · 보관), plus a bottom row (설정 · 절전 · 캐릭터 변경).
    /// A tile closes the menu, then runs its action.
    /// </summary>
    internal sealed class MainMenuOverlay
    {
        private const int Columns = 5;
        private const float TileW = 150f, TileH = 132f, StepX = 172f, RightMargin = 60f;

        private readonly GameObject _root;
        private readonly RectTransform _panel;
        private readonly Text _cardName, _cardInfo, _cardPower;
        private float _y = -150f;
        private int _col;
        private bool _bottom;

        public bool IsOpen => _root.activeSelf;
        public event Action<bool> OpenChanged;

        public MainMenuOverlay(RectTransform canvas)
        {
            var dim = NewImage("MainMenu", canvas, new Color(0.03f, 0.04f, 0.07f, 1f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;
            _panel = dim.rectTransform;

            var close = IconButton(_panel, "MainMenuClose", ItemIcons.Menu("close"), "닫기", Vector2.one * HudTop.IconSize, () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(HudTop.IconX(0), HudTop.IconY), Vector2.one * HudTop.IconSize);

            // Character card (left).
            var card = NewImage("CharacterCard", _panel, new Color(0.1f, 0.12f, 0.17f, 0.95f));
            Anchor(card.rectTransform, new Vector2(0f, 1f), new Vector2(60f + 250f, -150f - 170f), new Vector2(500f, 340f));
            var portrait = NewImage("Portrait", card.transform, new Color(0.16f, 0.19f, 0.26f, 1f));
            Anchor(portrait.rectTransform, new Vector2(0f, 1f), new Vector2(30f + 90f, -30f - 110f), new Vector2(180f, 220f));
            var face = NewImage("Icon", portrait.transform, Color.white, ItemIcons.Menu("character"));
            face.preserveAspect = true;
            Stretch(face.rectTransform, 24f);
            _cardName = NewText("Name", card.transform, 34, TextAnchor.UpperLeft);
            Anchor(_cardName.rectTransform, new Vector2(0f, 1f), new Vector2(230f + 125f, -30f - 25f), new Vector2(250f, 50f));
            _cardName.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardInfo = NewText("Info", card.transform, 24, TextAnchor.UpperLeft);
            Anchor(_cardInfo.rectTransform, new Vector2(0f, 1f), new Vector2(230f + 125f, -90f - 50f), new Vector2(250f, 100f));
            _cardInfo.supportRichText = true;
            _cardInfo.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardPower = NewText("Power", card.transform, 28, TextAnchor.MiddleLeft);
            Anchor(_cardPower.rectTransform, new Vector2(0f, 0f), new Vector2(30f + 220f, 45f), new Vector2(440f, 50f));
            _cardPower.supportRichText = true;

            _root.SetActive(false);
        }

        /// <summary>Starts a new section header (성장, 콘텐츠 …) on the right.</summary>
        public void Section(string title)
        {
            if (_col > 0) _y -= TileH * 0.5f + 30f;
            var t = NewText("Section", _panel, 26, TextAnchor.MiddleLeft);
            float width = Columns * StepX;
            Anchor(t.rectTransform, new Vector2(1f, 1f), new Vector2(-RightMargin - width * 0.5f + 10f, _y), new Vector2(width, 40f));
            t.text = title;
            t.color = new Color(1f, 0.82f, 0.45f, 0.9f);
            var line = NewImage("Line", t.transform, new Color(1f, 1f, 1f, 0.12f));
            Anchor(line.rectTransform, new Vector2(0.5f, 0f), new Vector2(-10f, -2f), new Vector2(width, 2f));
            line.raycastTarget = false;
            _y -= 20f + 12f + TileH * 0.5f;
            _col = 0;
        }

        /// <summary>Adds a tile in the current section; returns its (hidden) red dot.</summary>
        public Image Tile(string name, string icon, string caption, Action action)
        {
            if (_col >= Columns)
            {
                _y -= TileH + 14f;
                _col = 0;
            }
            var b = MakeTile(name, icon, caption, action);
            float x = -RightMargin - TileW * 0.5f - (Columns - 1 - _col) * StepX;
            Anchor(b.rectTransform, new Vector2(1f, 1f), new Vector2(x, _y), new Vector2(TileW, TileH));
            _col++;
            return Dot(b.transform);
        }

        /// <summary>Bottom-row tile along the lower edge, placed from the left of the tile area.</summary>
        public Image BottomTile(string name, string icon, string caption, Action action)
        {
            if (!_bottom)
            {
                _bottom = true;
                _col = 0;
                var bar = NewImage("BottomBar", _panel, new Color(0.08f, 0.09f, 0.13f, 1f));
                var rt = bar.rectTransform;
                rt.anchorMin = new Vector2(0f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(0f, TileH + 40f);
                bar.raycastTarget = false;
                bar.transform.SetAsFirstSibling();
            }
            var b = MakeTile(name, icon, caption, action);
            float x = -RightMargin - TileW * 0.5f - (Columns - 1 - _col) * StepX;
            Anchor(b.rectTransform, new Vector2(1f, 0f), new Vector2(x, 20f + TileH * 0.5f), new Vector2(TileW, TileH));
            _col++;
            return Dot(b.transform);
        }

        private Image MakeTile(string name, string icon, string caption, Action action) =>
            IconButton(_panel, name, ItemIcons.Menu(icon), caption, new Vector2(TileW, TileH), () =>
            {
                SetOpen(false);
                action?.Invoke();
            }, new Color(0.13f, 0.15f, 0.21f, 0.95f), 24).background;

        public void SetOpen(bool open)
        {
            if (open == IsOpen) return;
            _root.SetActive(open);
            if (open)
            {
                _root.transform.SetAsLastSibling();
                RefreshCard();
            }
            OpenChanged?.Invoke(open);
        }

        private void RefreshCard()
        {
            var player = PrototypeBootstrap.Player;
            var progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            var entry = GameSession.Entry;
            _cardName.text = entry != null ? entry.Name : progression != null ? progression.Class.DisplayName : "";
            if (progression == null)
            {
                _cardInfo.text = "";
                _cardPower.text = "";
                return;
            }
            _cardInfo.text = $"Lv.{progression.Level}  {progression.Class.DisplayName}" +
                             (entry != null ? $"\n<color=#AAAAAA>{GameSession.ServerName} 서버</color>" : "");
            _cardPower.text = $"<color=#FFD25A>전투력 {GearBalance.PowerScore(progression):N0}</color>";
        }
    }
}
