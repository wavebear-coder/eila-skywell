using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Modal class picker: one card per class (name, role, level). Each class keeps its own level.</summary>
    internal sealed class ClassPanel
    {
        private readonly GameObject _root;
        private readonly RectTransform _frame;
        private readonly Text _hint;
        private Image[] _cards = new Image[0];
        private Text[] _texts = new Text[0];

        public bool IsOpen => _root.activeSelf;

        public ClassPanel(RectTransform canvas)
        {
            var dim = NewImage("ClassPanel", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.95f));
            _frame = frame.rectTransform;
            Anchor(_frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500f, 560f));

            var title = NewText("Title", _frame, 40, TextAnchor.MiddleCenter);
            Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(800f, 60f));
            title.text = "직업 선택";

            _hint = NewText("Hint", _frame, 26, TextAnchor.MiddleCenter);
            Anchor(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1200f, 40f));
            _hint.text = "직업마다 레벨과 스탯이 따로 저장됩니다 (이번 실행 동안)";
            _hint.color = new Color(1f, 1f, 1f, 0.6f);

            var close = NewButton(_frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            _root.SetActive(false);
        }

        public void SetOpen(bool open)
        {
            if (open) Rebuild();
            _root.SetActive(open);
        }

        private void Rebuild()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null || boot.Classes == null) return;
            foreach (var card in _cards) if (card != null) Object.Destroy(card.gameObject);

            var classes = boot.Classes;
            _cards = new Image[classes.Length];
            _texts = new Text[classes.Length];
            const float width = 260f, gap = 20f;
            float start = -(classes.Length - 1) * (width + gap) * 0.5f;
            for (int i = 0; i < classes.Length; i++)
            {
                var data = classes[i];
                if (data == null) continue;
                bool isCurrent = boot.CurrentClass == data;
                var id = data.Id;
                var b = NewButton(_frame, $"Card{i}", "", 32,
                    isCurrent ? Color.Lerp(data.Color, Color.white, 0.25f) : Color.Lerp(data.Color, Color.black, 0.45f),
                    () =>
                    {
                        var current = PrototypeBootstrap.Instance;
                        if (current != null) current.SwitchClass(id);
                        SetOpen(false);
                    });
                Anchor(b.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(start + i * (width + gap), -10f), new Vector2(width, 320f));
                int level = boot.ProgressOf(id).Level;
                b.label.text = $"{data.DisplayName}\n<size=22>{data.Role}</size>\n\n<size=25>Lv.{level}</size>{(isCurrent ? "\n<size=20>(현재)</size>" : "")}";
                b.label.supportRichText = true;
                _cards[i] = b.background;
                _texts[i] = b.label;
            }
        }
    }
}
