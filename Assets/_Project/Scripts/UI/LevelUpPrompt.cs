using System;
using System.Collections.Generic;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// "Lv.12 달성!" card at the top centre for <see cref="Seconds"/> seconds after a level-up: offers walking to the new
    /// level's hunting spot (one spot per level) and, when a skill unlocked at this level still needs its 스킬서, walking to
    /// the 스킬서 상인. Buttons only appear when they apply.
    /// </summary>
    internal sealed class LevelUpPrompt
    {
        public const float Seconds = 8f;

        private readonly GameObject _root;
        private readonly Text _text;
        private readonly GameObject _zoneButton, _bookButton;
        private readonly Text _zoneLabel;
        private readonly Image _timer;
        private float _shownAt;
        private int _level;

        public bool IsShowing => _root.activeSelf;
        public int Level => IsShowing ? _level : 0;
        public bool OffersZone => IsShowing && _zoneButton.activeSelf;
        public bool OffersSkillBook => IsShowing && _bookButton.activeSelf;

        public event Action<string, Color> Message;

        public LevelUpPrompt(RectTransform canvas)
        {
            var bg = NewImage("LevelUpPrompt", canvas, new Color(0.07f, 0.08f, 0.11f, 0.92f));
            // Below the menu row (y ≈ −121…−179) and right of the toast feed (x ≤ 640); clear of the minimap.
            Anchor(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(130f, -300f), new Vector2(780f, 150f));
            _root = bg.gameObject;
            var outline = bg.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.8f, 0.3f, 0.8f);
            outline.effectDistance = new Vector2(2f, -2f);

            _text = NewText("Text", bg.transform, 26, TextAnchor.MiddleLeft);
            Anchor(_text.rectTransform, new Vector2(0f, 0.5f), new Vector2(305f, 4f), new Vector2(570f, 130f));
            _text.supportRichText = true;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;

            var zone = NewButton(bg.transform, "GoZone", "", 24, new Color(0.25f, 0.55f, 0.95f), GoZone);
            Anchor(zone.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-95f, 30f), new Vector2(170f, 58f));
            _zoneButton = zone.background.gameObject;
            _zoneLabel = zone.label;
            var book = NewButton(bg.transform, "GoSkillBooks", "스킬서 상인", 24, new Color(0.55f, 0.45f, 0.95f), GoSkillBooks);
            Anchor(book.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-95f, -34f), new Vector2(170f, 58f));
            _bookButton = book.background.gameObject;

            _timer = NewImage("Timer", bg.transform, new Color(0.95f, 0.8f, 0.3f, 0.9f));
            var trt = _timer.rectTransform;
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(1f, 0f);
            trt.pivot = new Vector2(0f, 0f);
            trt.sizeDelta = new Vector2(0f, 6f);
            trt.anchoredPosition = Vector2.zero;
            _timer.raycastTarget = false;
            _timer.type = Image.Type.Filled;
            _timer.fillMethod = Image.FillMethod.Horizontal;

            _root.SetActive(false);
        }

        /// <summary>Shows the card for <paramref name="level"/>. Returns false in a raid (nothing to offer there).</summary>
        public bool Offer(PlayerProgression progression, int level)
        {
            var boot = PrototypeBootstrap.Instance;
            if (progression == null || boot == null || (boot.Raid != null && boot.Raid.IsActive)) return false;
            _level = level;

            bool zone = boot.HasHuntingGrounds && level >= HuntingGrounds.MinLevel && level <= HuntingGrounds.MaxLevel;
            _zoneButton.SetActive(zone);
            _zoneLabel.text = $"Lv.{level} 구역 이동";

            var needBooks = new List<string>();
            var caster = progression.GetComponent<SkillCaster>();
            if (caster != null)
                foreach (var skill in caster.Skills)
                    if (skill != null && skill.UnlockLevel == level && !progression.IsLearned(skill)) needBooks.Add(skill.DisplayName);
            _bookButton.SetActive(needBooks.Count > 0 && boot.HasTown);

            string text = $"<size=36><color=#FFD25A>Lv.{level} 달성!</color></size>";
            if (needBooks.Count > 0) text += $"\n새 스킬: <color=#C8B8FF>{string.Join(", ", needBooks)}</color> <size=22>— 스킬서 필요</size>";
            else if (zone) text += $"\n<size=24><color=#CFE3FF>{HuntingGrounds.SpotName(level)}</color>에서 사냥하기 좋습니다</size>";
            _text.text = text;

            if (!zone && needBooks.Count == 0) return false; // nothing to offer: the level-up flash is enough
            _shownAt = Time.unscaledTime;
            _timer.fillAmount = 1f;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            return true;
        }

        public void Hide() => _root.SetActive(false);

        public void Tick()
        {
            if (!IsShowing) return;
            float left = Seconds - (Time.unscaledTime - _shownAt);
            if (left <= 0f)
            {
                Hide();
                return;
            }
            _timer.fillAmount = left / Seconds;
        }

        private void GoZone()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            var to = HuntingGrounds.PositionOf(_level) + new Vector3(0f, 0f, HuntingGrounds.SpotRadius * 0.5f);
            boot.BeginTravel(to, HuntingGrounds.SpotName(_level), out string message);
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message, new Color(0.6f, 0.9f, 1f));
            Hide();
        }

        private void GoSkillBooks()
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;
            boot.TravelToNpc(NpcRole.SkillBooks, out string message);
            if (!string.IsNullOrEmpty(message)) Message?.Invoke(message, new Color(0.6f, 0.9f, 1f));
            Hide();
        }
    }
}
