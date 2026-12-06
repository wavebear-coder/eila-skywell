using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 스킬 창: the five HUD skill slots on top and every class skill below (state, 자동 사용 switch).
    /// Equip flow: tap a skill row to select it → 장착하기 → tap the HUD slot to put it in (a skill already on the HUD swaps
    /// places with the slot's skill; one from outside pushes the slot's skill off the HUD). Tapping a filled slot without equipping selects its skill; 빼기 empties a slot.
    /// HUD 밖 skills with 자동 사용 on are cast by themselves in any fight; HUD skills only in 자동 AUTO mode.
    /// </summary>
    internal sealed class SkillPanel
    {
        private readonly GameObject _root;
        private readonly Text _title, _hint, _selectedText, _equipLabel;
        private readonly Image _equipBg;
        private readonly Button _equip;
        private readonly Image[] _slotBg = new Image[PlayerProgression.HotbarSize];
        private readonly Text[] _slotText = new Text[PlayerProgression.HotbarSize];
        private readonly GameObject[] _slotClear = new GameObject[PlayerProgression.HotbarSize];
        private readonly ScrollList _list;
        private PlayerProgression _progression;
        private int _selected = -1;
        private bool _placing;

        public bool IsOpen => _root.activeSelf;
        /// <summary>Selected skill index (−1 = none).</summary>
        public int Selected => _selected;
        /// <summary>True after 장착하기: the next slot tap puts the selected skill there.</summary>
        public bool IsPlacing => _placing && _selected >= 0;

        public SkillPanel(RectTransform canvas)
        {
            var dim = NewImage("SkillPanel", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 860f));

            _title = NewText("Title", frame, 38, TextAnchor.MiddleLeft);
            Anchor(_title.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -50f), new Vector2(600f, 60f));
            _title.supportRichText = true;
            var close = NewButton(frame, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -50f), new Vector2(140f, 60f));

            var caption = NewText("HudCaption", frame, 24, TextAnchor.MiddleLeft);
            Anchor(caption.rectTransform, new Vector2(0f, 1f), new Vector2(170f, -115f), new Vector2(300f, 34f));
            caption.text = "HUD 스킬 칸 (직접 누르기)";
            caption.color = new Color(1f, 1f, 1f, 0.6f);
            var rules = NewText("Rules", frame, 20, TextAnchor.MiddleLeft);
            Anchor(rules.rectTransform, new Vector2(0f, 1f), new Vector2(690f, -115f), new Vector2(700f, 34f));
            rules.text = "HUD 밖 스킬: 자동 ON이면 전투 중 쿨마다 자동  ·  HUD 스킬: 자동 전투 AUTO일 때 자동";
            rules.color = new Color(1f, 1f, 1f, 0.5f);

            for (int s = 0; s < PlayerProgression.HotbarSize; s++)
            {
                int slot = s;
                var b = NewButton(frame, $"Slot{s + 1}", "", 24, Color.white, () => OnSlot(slot));
                Anchor(b.background.rectTransform, new Vector2(0f, 1f), new Vector2(125f + s * 205f, -185f), new Vector2(190f, 84f));
                b.label.supportRichText = true;
                _slotBg[s] = b.background;
                _slotText[s] = b.label;
                var clear = NewButton(frame, $"Clear{s + 1}", "빼기", 20, new Color(0.35f, 0.3f, 0.3f), () => Clear(slot));
                Anchor(clear.background.rectTransform, new Vector2(0f, 1f), new Vector2(125f + s * 205f, -248f), new Vector2(110f, 36f));
                _slotClear[s] = clear.background.gameObject;
            }

            // Right of the slots: the selected skill and 장착하기.
            _selectedText = NewText("Selected", frame, 24, TextAnchor.MiddleCenter);
            Anchor(_selectedText.rectTransform, new Vector2(0f, 1f), new Vector2(1170f, -150f), new Vector2(230f, 40f));
            _selectedText.supportRichText = true;
            var equip = NewButton(frame, "Equip", "장착하기", 28, new Color(0.45f, 0.4f, 0.75f), OnEquip);
            Anchor(equip.background.rectTransform, new Vector2(0f, 1f), new Vector2(1170f, -205f), new Vector2(210f, 64f));
            _equip = equip.button;
            _equipBg = equip.background;
            _equipLabel = equip.label;
            _hint = NewText("Hint", frame, 20, TextAnchor.UpperCenter);
            Anchor(_hint.rectTransform, new Vector2(0f, 1f), new Vector2(1170f, -272f), new Vector2(240f, 40f));
            _hint.supportRichText = true;
            _hint.horizontalOverflow = HorizontalWrapMode.Wrap;

            _list = new ScrollList(frame, new Vector2(0f, -150f), new Vector2(1240f, 520f));
            _root.SetActive(false);
        }

        public void Bind(PlayerProgression progression)
        {
            _progression = progression;
            _selected = -1;
            _placing = false;
            Refresh();
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            _placing = false;
            if (open)
            {
                _root.transform.SetAsLastSibling();
                Refresh();
            }
        }

        public void Refresh()
        {
            if (!IsOpen || _progression == null || _progression.Class == null) return;
            var cls = _progression.Class;
            var skills = cls.Skills;
            if (_selected >= skills.Length) _selected = -1;
            _title.text = $"스킬 <size=25><color=#AAAAAA>{cls.DisplayName} Lv.{_progression.Level}</color></size>";

            for (int s = 0; s < PlayerProgression.HotbarSize; s++)
            {
                int i = _progression.HotbarSkill(s);
                bool filled = i >= 0 && i < skills.Length && skills[i] != null;
                _slotText[s].text = filled
                    ? $"<size=16><color=#BBBBBB>{s + 1}번</color></size>\n{skills[i].DisplayName}"
                    : $"<size=16><color=#BBBBBB>{s + 1}번</color></size>\n<color=#888888>비어 있음</color>";
                var c = filled ? Color.Lerp(skills[i].EffectColor, Color.black, 0.45f) : new Color(0.18f, 0.19f, 0.23f, 0.95f);
                if (IsPlacing) c = Color.Lerp(c, new Color(1f, 0.85f, 0.4f), 0.35f);
                else if (filled && i == _selected) c = Color.Lerp(c, Color.white, 0.25f);
                _slotBg[s].color = c;
                _slotClear[s].SetActive(filled && !IsPlacing);
            }

            bool has = _selected >= 0 && skills[_selected] != null;
            _selectedText.text = has
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(skills[_selected].EffectColor, Color.white, 0.4f))}>{skills[_selected].DisplayName}</color>"
                : "<color=#888888>스킬을 선택하세요</color>";
            _equip.interactable = has;
            _equipBg.color = !has ? new Color(0.25f, 0.25f, 0.28f) : IsPlacing ? new Color(0.85f, 0.55f, 0.2f) : new Color(0.45f, 0.4f, 0.75f);
            _equipLabel.text = IsPlacing ? "취소" : "장착하기";
            _hint.text = IsPlacing ? "<color=#FFD25A>바꿀 칸을 누르세요</color>"
                : has && _progression.IsOnHotbar(_selected) ? $"<color=#8FD3FF>지금 HUD {_progression.HotbarSlotOf(_selected) + 1}번</color>"
                : has ? "<color=#AAAAAA>HUD 밖</color>" : "";

            _list.Clear();
            for (int i = 0; i < skills.Length; i++)
            {
                var skill = skills[i];
                if (skill == null) continue;
                int index = i;
                var row = _list.AddRow(96f, index == _selected ? new Color(0.45f, 0.4f, 0.75f, 0.35f) : (Color?)null);
                var rowButton = row.gameObject.AddComponent<Button>();
                rowButton.targetGraphic = row.GetComponent<Image>();
                rowButton.onClick.AddListener(() => Select(index));

                string state = !_progression.MeetsLevel(skill) ? $"<color=#FF8C78>Lv.{skill.UnlockLevel} 필요</color>"
                    : !_progression.IsLearned(skill) ? (skill.IsAwakening ? $"<color=#FFB27A>{skill.AwakeningStage}차 각성 필요</color>" : "<color=#FFB27A>스킬서 필요</color>")
                    : "<color=#8CFFA0>사용 가능</color>";
                string tag = skill.IsAwakening ? $" · <color=#FFD25A>{skill.AwakeningStage}차 각성</color>" : "";
                string color = ColorUtility.ToHtmlStringRGB(Color.Lerp(skill.EffectColor, Color.white, 0.4f));
                ScrollList.Label(row, $"<color=#{color}>{skill.DisplayName}</color>  <size=20>{state}</size>\n" +
                                      $"<size=18><color=#AAAAAA>Lv.{skill.UnlockLevel} · 쿨 {skill.Cooldown:0.#}초 · MP {skill.EffectiveManaCost}</color>{tag}</size>",
                    20f, 600f, 28);
                int hud = _progression.HotbarSlotOf(index);
                ScrollList.Label(row, hud >= 0 ? $"<color=#8FD3FF>HUD {hud + 1}번</color>" : "<color=#888888>HUD 밖</color>", 680f, 200f, 24);

                bool auto = _progression.AutoUse(index);
                ScrollList.Button(row, auto ? "자동 ON" : "자동 OFF", 14f, 170f,
                    auto ? new Color(0.25f, 0.62f, 0.95f) : new Color(0.3f, 0.3f, 0.34f), () => ToggleAuto(index));
            }
        }

        /// <summary>Tap on a skill row.</summary>
        public void Select(int skillIndex)
        {
            _selected = skillIndex;
            _placing = false;
            Refresh();
        }

        /// <summary>장착하기 (or 취소 while choosing a slot).</summary>
        public void OnEquip()
        {
            if (_selected < 0) return;
            _placing = !_placing;
            Refresh();
        }

        /// <summary>Tap on HUD slot <paramref name="slot"/>: places the selected skill after 장착하기, else selects that slot's skill.</summary>
        public void OnSlot(int slot)
        {
            if (_progression == null) return;
            if (IsPlacing)
            {
                _progression.SetHotbar(slot, _selected);
                _placing = false;
            }
            else
            {
                int i = _progression.HotbarSkill(slot);
                if (i >= 0) _selected = i;
            }
            Refresh();
        }

        private void Clear(int slot)
        {
            if (_progression == null) return;
            _progression.ClearHotbar(slot);
            Refresh();
        }

        private void ToggleAuto(int skillIndex)
        {
            if (_progression == null) return;
            _progression.SetAutoUse(skillIndex, !_progression.AutoUse(skillIndex));
            Refresh();
        }
    }
}
