using System;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 일괄 판매 / 일괄 분해 confirmation: tick grades (노말 … 신화), see how many unlocked bag items that covers and
    /// what it gives, then confirm — and confirm once more ("정말 …하시겠습니까?"). Used by the 잡화상 (sell) and the bag
    /// (dismantle). Locked items, worn items and items better than what the character wears (▲) are never included.
    /// </summary>
    internal sealed class BulkActionPopup
    {
        private static readonly int GradeCount = Enum.GetValues(typeof(ItemGrade)).Length;

        private readonly GameObject _root;
        private readonly Text _title, _summary, _confirmLabel;
        private readonly Image[] _gradeBg = new Image[GradeCount];
        private readonly Button _confirm;
        private readonly GameObject _ask;
        private readonly Text _askText, _askYesLabel;
        private string _verb;
        private readonly bool[] _grades = new bool[GradeCount];
        private Func<bool[], (int count, string reward)> _preview;
        private Func<bool[], string> _apply;

        public bool IsOpen => _root.activeSelf;

        /// <summary>Feedback after confirming (HUD toast).</summary>
        public event Action<string, Color> Message;

        public BulkActionPopup(RectTransform parent)
        {
            var dim = NewImage("BulkPopup", parent, new Color(0f, 0f, 0f, 0.6f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.1f, 0.11f, 0.15f, 0.98f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 460f));

            _title = NewText("Title", frame, 34, TextAnchor.MiddleCenter);
            Anchor(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900f, 60f));

            for (int g = 0; g < GradeCount; g++)
            {
                int grade = g;
                var b = NewButton(frame, $"Grade{g}", ItemGrades.DisplayName((ItemGrade)g), 26, Color.white, () => Toggle(grade));
                Anchor(b.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(-425f + g * 170f, -140f), new Vector2(150f, 64f));
                _gradeBg[g] = b.background;
            }
            _grades[(int)ItemGrade.Normal] = _grades[(int)ItemGrade.Magic] = true; // 노말 · 매직 by default

            _summary = NewText("Summary", frame, 28, TextAnchor.MiddleCenter);
            Anchor(_summary.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(960f, 90f));
            _summary.supportRichText = true;
            _summary.horizontalOverflow = HorizontalWrapMode.Wrap;

            var confirm = NewButton(frame, "Confirm", "", 30, new Color(0.85f, 0.55f, 0.2f), Confirm);
            Anchor(confirm.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-170f, 70f), new Vector2(300f, 72f));
            _confirm = confirm.button;
            _confirmLabel = confirm.label;
            var cancel = NewButton(frame, "Cancel", "취소", 30, new Color(0.3f, 0.3f, 0.35f), Close);
            Anchor(cancel.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(170f, 70f), new Vector2(300f, 72f));

            // Second step: "정말 N개를 판매하시겠습니까?" over the whole popup.
            var ask = NewImage("Ask", frame, new Color(0.05f, 0.05f, 0.07f, 1f));
            Stretch(ask.rectTransform);
            _ask = ask.gameObject;
            _askText = NewText("Question", ask.transform, 32, TextAnchor.MiddleCenter);
            Anchor(_askText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(960f, 200f));
            _askText.supportRichText = true;
            _askText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var yes = NewButton(ask.transform, "AskYes", "", 30, new Color(0.8f, 0.3f, 0.25f), Apply);
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-170f, 70f), new Vector2(300f, 72f));
            _askYesLabel = yes.label;
            var no = NewButton(ask.transform, "AskNo", "아니오", 30, new Color(0.3f, 0.3f, 0.35f), () => _ask.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(170f, 70f), new Vector2(300f, 72f));
            _ask.SetActive(false);

            _root.SetActive(false);
        }

        /// <summary>
        /// Opens for one action. <paramref name="preview"/> → (items covered, reward text); <paramref name="apply"/> does it and
        /// returns the toast text (null = nothing happened).
        /// </summary>
        public void Open(string title, string verb, Func<bool[], (int count, string reward)> preview, Func<bool[], string> apply)
        {
            _title.text = title;
            _verb = verb;
            _confirmLabel.text = verb;
            _ask.SetActive(false);
            _preview = preview;
            _apply = apply;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            Refresh();
        }

        public bool IsAsking => IsOpen && _ask.activeSelf;

        public void Close()
        {
            _ask.SetActive(false);
            _root.SetActive(false);
        }

        private void Toggle(int grade)
        {
            _grades[grade] = !_grades[grade];
            Refresh();
        }

        private void Refresh()
        {
            for (int g = 0; g < GradeCount; g++)
            {
                var c = ItemCatalog.GradeColor((ItemGrade)g);
                _gradeBg[g].color = _grades[g] ? Color.Lerp(c, Color.black, 0.15f) : new Color(0.18f, 0.19f, 0.23f, 0.95f);
            }
            var (count, reward) = _preview != null ? _preview(_grades) : (0, "");
            _summary.text = count > 0
                ? $"선택한 등급 <color=#FFD25A>{count}개</color> → {reward}\n<size=22><color=#AAAAAA>{Excluded}</color></size>"
                : $"<color=#AAAAAA>선택한 등급의 아이템이 없습니다.\n<size=22>{Excluded}</size></color>";
            _confirm.interactable = count > 0;
        }

        private const string Excluded = "잠금 · 착용 중 · 지금 장비보다 좋은 아이템(▲)은 제외됩니다.";

        /// <summary>First 판매/분해 press: ask once more before anything happens.</summary>
        public void Confirm()
        {
            var (count, reward) = _preview != null ? _preview(_grades) : (0, "");
            if (count <= 0) return;
            _askText.text = $"정말 <color=#FFD25A>{count}개</color>를 {_verb}하시겠습니까?\n{reward}\n<size=24><color=#FF9C8C>되돌릴 수 없습니다.</color></size>";
            _askYesLabel.text = _verb;
            _ask.SetActive(true);
        }

        /// <summary>Second press (정말 …): do it.</summary>
        public void Apply()
        {
            string message = _apply?.Invoke(_grades);
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message, new Color(1f, 0.82f, 0.3f));
            Close();
        }
    }
}
