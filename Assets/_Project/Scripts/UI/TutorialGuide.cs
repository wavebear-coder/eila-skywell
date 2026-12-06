using System;
using ProjectJ.Core.Items;
using ProjectJ.Core.Tutorial;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 첫 접속 안내: a one-line banner under the location line and a frame around the control it talks about.
    /// Blocks nothing but its own two buttons; doing the thing moves on. Hidden in instances, while dead,
    /// during an 침입 경고 and while a window is open. Enter = 확인, Backspace = 건너뛰기.
    /// </summary>
    internal sealed class TutorialGuide
    {
        private const float MoveSeconds = 0.5f, HintSeconds = 15f, Edge = 6f;
        private static readonly Color FrameColor = new Color(1f, 0.82f, 0.3f, 0.95f);

        private readonly RectTransform _canvas, _frame;
        private readonly GameObject _banner, _skip, _next;
        private readonly Text _text;
        private readonly Func<bool> _invaded;

        private PrototypeBootstrap _boot;
        private PlayerController _player;
        private PlayerProgression _progression;
        private SkillCaster _caster;
        private EquipmentSet _equipment;
        private TutorialHint? _hint;
        private float _hintLeft, _moved, _nextCheck;

        public TutorialGuide(RectTransform canvas, Func<bool> invaded)
        {
            _canvas = canvas;
            _invaded = invaded;

            _frame = NewRect("TutorialHighlight", canvas);
            _frame.anchorMin = _frame.anchorMax = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < 4; i++)
            {
                var line = NewImage($"Edge{i}", _frame, FrameColor);
                line.raycastTarget = false;
                var rt = line.rectTransform;
                bool horizontal = i < 2;
                float side = i % 2; // 0 = bottom / left, 1 = top / right
                rt.anchorMin = horizontal ? new Vector2(0f, side) : new Vector2(side, 0f);
                rt.anchorMax = horizontal ? new Vector2(1f, side) : new Vector2(side, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(Edge, Edge);
            }

            var bg = NewImage("TutorialBanner", canvas, new Color(0.06f, 0.08f, 0.13f, 0.9f));
            bg.raycastTarget = false;
            Anchor(bg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(760f, 84f));
            _banner = bg.gameObject;

            _text = NewText("Text", bg.transform, 22, TextAnchor.MiddleLeft);
            Anchor(_text.rectTransform, new Vector2(0f, 0.5f), new Vector2(16f + 235f, 0f), new Vector2(470f, 76f));
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.supportRichText = true;

            var next = NewButton(bg.transform, "TutorialNext", TutorialText.Next, 24, new Color(0.25f, 0.55f, 0.95f), () => Press(OnNext));
            Anchor(next.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-150f - 60f, 0f), new Vector2(110f, 60f));
            _next = next.background.gameObject;
            var skip = NewButton(bg.transform, "TutorialSkip", TutorialText.Skip, 22, new Color(0.3f, 0.3f, 0.35f), () => Press(OnSkip));
            Anchor(skip.background.rectTransform, new Vector2(1f, 0.5f), new Vector2(-12f - 65f, 0f), new Vector2(130f, 60f));
            _skip = skip.background.gameObject;

            Hide();
        }

        /// <summary>Pairs with <see cref="Dispose"/>: call from the HUD's OnEnable. The next Tick binds the rest.</summary>
        public void Enable()
        {
            Combatant.AnyDied += OnAnyDied;
            GameSettings.AutoCombatModeChanged += OnAutoModeChanged;
        }

        public void Dispose()
        {
            Combatant.AnyDied -= OnAnyDied;
            GameSettings.AutoCombatModeChanged -= OnAutoModeChanged;
            Bind(null, null);
        }

        /// <summary>A selected button would take the next Space / Enter as another press.</summary>
        private static void Press(Action action)
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            action();
        }

        private void OnNext()
        {
            if (_hint.HasValue) _hint = null;
            else Complete(_boot != null ? _boot.Tutorial.Current : TutorialStep.Done);
            _nextCheck = 0f;
        }

        private void OnSkip()
        {
            if (_boot != null) _boot.Tutorial.Skip();
            _nextCheck = 0f;
        }

        private void Complete(TutorialStep step)
        {
            if (_boot != null && _boot.TutorialEnabled && _boot.Tutorial.Complete(step)) _nextCheck = 0f;
        }

        private void Bind(PrototypeBootstrap boot, PlayerController player)
        {
            if (_boot != null) _boot.QuestTravelUsed -= OnQuestTravel;
            if (_caster != null) _caster.ManualSkillCast -= OnSkillCast;
            if (_equipment != null) _equipment.Equipped -= OnEquipped;
            _boot = boot;
            _player = player;
            _progression = player != null ? player.GetComponent<PlayerProgression>() : null;
            _caster = player != null ? player.GetComponent<SkillCaster>() : null;
            _equipment = _progression != null ? _progression.Equipment : null;
            _hint = null;
            _moved = 0f;
            _nextCheck = 0f;
            if (_boot != null) _boot.QuestTravelUsed += OnQuestTravel;
            if (_caster != null) _caster.ManualSkillCast += OnSkillCast;
            if (_equipment != null) _equipment.Equipped += OnEquipped;
        }

        private void OnAnyDied(Combatant victim, Combatant killer)
        {
            if (_player != null && victim != null && killer == _player.Self && victim.Team == Team.Monster) Complete(TutorialStep.Hunt);
        }

        private void OnAutoModeChanged(AutoCombatMode mode) => Complete(TutorialStep.AutoCombat);
        private void OnSkillCast(int slot) => Complete(TutorialStep.Skill);
        private void OnEquipped() => Complete(TutorialStep.Equip);
        private void OnQuestTravel() => Complete(TutorialStep.Quest);

        public void Tick(PlayerController player, bool windowOpen)
        {
            var boot = PrototypeBootstrap.Instance;
            if (boot != _boot || player != _player) Bind(boot, player);
            if (_boot == null || _player == null || !_boot.TutorialEnabled || !_boot.Tutorial.Started ||
                _boot.InInstance || _player.Self.IsDead || _invaded() || windowOpen)
            {
                Hide();
                _nextCheck = 0f;
                return;
            }

            var state = _boot.Tutorial;
            if (state.Active && state.Current == TutorialStep.Move && _player.IsSteering)
            {
                _moved += Time.deltaTime;
                if (_moved >= MoveSeconds) Complete(TutorialStep.Move);
            }
            else if (!state.Active || state.Current != TutorialStep.Move) _moved = 0f;

            var keyboard = Keyboard.current;
            if (_banner.activeSelf && keyboard != null)
            {
                if (_next.activeSelf && keyboard.enterKey.wasPressedThisFrame) Press(OnNext);
                else if (_skip.activeSelf && keyboard.backspaceKey.wasPressedThisFrame) Press(OnSkip);
            }
            if (_hint.HasValue && (_hintLeft -= Time.unscaledDeltaTime) <= 0f) _hint = null;

            if (Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 0.2f;
            if (state.Active) ShowStep(state.Current);
            else ShowHint(state);
        }

        private void ShowStep(TutorialStep step)
        {
            _hint = null;
            _banner.SetActive(true);
            _skip.SetActive(true);
            // 확인 only where there may be nothing to do.
            bool next = step == TutorialStep.Potion || step == TutorialStep.Wrap ||
                        step == TutorialStep.Equip && !HasUpgrade() ||
                        step == TutorialStep.Quest && !CanTravel();
            _next.SetActive(next);
            Show($"<color=#FFD25A>{(int)step + 1}/{(int)TutorialStep.Done}</color>  {TutorialText.Step(step)}");
            Highlight(TargetOf(step));
        }

        private void ShowHint(TutorialState state)
        {
            if (!_hint.HasValue)
                foreach (TutorialHint hint in Enum.GetValues(typeof(TutorialHint)))
                    if (!state.HintSeen(hint) && Applies(hint))
                    {
                        _hint = hint;
                        _hintLeft = HintSeconds;
                        state.MarkHint(hint);
                        break;
                    }
            if (!_hint.HasValue)
            {
                Hide();
                return;
            }
            _banner.SetActive(true);
            _skip.SetActive(false);
            _next.SetActive(true);
            Show(TutorialText.Hint(_hint.Value));
            Highlight(null);
        }

        private void Show(string line)
        {
            if (_text.text != line) _text.text = line;
        }

        private void Hide()
        {
            _banner.SetActive(false);
            _frame.gameObject.SetActive(false);
        }

        private bool HasUpgrade()
        {
            if (_progression == null) return false;
            foreach (var item in _boot.Bag.Items)
                if (InventoryPanel.IsUpgrade(item, _progression)) return true;
            return false;
        }

        private bool CanTravel()
        {
            var def = _boot.Quests.CurrentMain(_boot.QuestBook);
            return def != null && _boot.PlayerLevel >= def.Level;
        }

        private bool Applies(TutorialHint hint)
        {
            switch (hint)
            {
                case TutorialHint.Enhance:
                    var bag = _boot.Bag;
                    return bag.WeaponScrolls + bag.ArmorScrolls + bag.AccessoryScrolls > 0;
                case TutorialHint.SkillBook:
                    if (_caster == null || _progression == null) return false;
                    for (int i = 0; i < _caster.Skills.Count; i++)
                        if (!_caster.Skills[i].IsAwakening && _progression.Level >= _caster.Skills[i].UnlockLevel && !_caster.IsUnlocked(i)) return true;
                    return false;
                case TutorialHint.Raid:
                    return _boot.Raid != null && _boot.PlayerLevel >= RaidCatalog.All[0].Level;
                case TutorialHint.Pvp:
                    return _boot.PvpStateAt(_player.transform.position) == true;
                case TutorialHint.PetDungeon:
                    return _boot.PetDungeon != null && _boot.PlayerLevel >= Core.Cosmetics.PetDungeonRules.FirstLevel;
                default:
                    return false;
            }
        }

        private RectTransform TargetOf(TutorialStep step)
        {
            switch (step)
            {
                case TutorialStep.Move: return Find("Joystick");
                case TutorialStep.Hunt: return Find("AttackButton");
                case TutorialStep.AutoCombat: return Find("AutoCombatToggle");
                case TutorialStep.Skill: return Find("Skills/Skill1");
                case TutorialStep.Potion: return Find("HpPotion");
                case TutorialStep.Equip: return Find("BagButton");
                case TutorialStep.Quest: return Find("MissionTracker/Row0") ?? Find("SideTab1");
                case TutorialStep.Wrap: return Find("MenuButton");
                default: return null;
            }
        }

        private RectTransform Find(string path)
        {
            var t = _canvas.Find(path) as RectTransform;
            return t != null && t.gameObject.activeInHierarchy ? t : null;
        }

        private readonly Vector3[] _corners = new Vector3[4];

        private void Highlight(RectTransform target)
        {
            _frame.gameObject.SetActive(target != null);
            if (target == null) return;
            target.GetWorldCorners(_corners);
            Vector3 min = _canvas.InverseTransformPoint(_corners[0]), max = _canvas.InverseTransformPoint(_corners[2]);
            _frame.localPosition = (min + max) * 0.5f;
            _frame.sizeDelta = new Vector2(max.x - min.x + 2f * Edge, max.y - min.y + 2f * Edge);
        }
    }
}
