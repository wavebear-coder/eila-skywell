using ProjectJ.Core.Growth;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Modal stat window: spend stat points (+ buttons), see derived combat stats, reset allocation.</summary>
    internal sealed class StatPanel
    {
        private static readonly (PrimaryStat stat, string label)[] Rows =
        {
            (PrimaryStat.Strength, "힘"), (PrimaryStat.Agility, "민첩"), (PrimaryStat.Intelligence, "지능"),
            (PrimaryStat.Vitality, "체력"), (PrimaryStat.Spirit, "정신"), (PrimaryStat.Luck, "행운"),
        };

        private readonly GameObject _root;
        private readonly Text _title, _derived;
        private readonly Text[] _values = new Text[Rows.Length];
        private readonly Button[] _plus = new Button[Rows.Length];
        private PlayerProgression _progression;

        public bool IsOpen => _root.activeSelf;

        public StatPanel(RectTransform canvas)
        {
            var dim = NewImage("StatPanel", canvas, new Color(0f, 0f, 0f, 0.45f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.95f));
            Anchor(frame.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860f, 640f));

            _title = NewText("Title", frame.transform, 40, TextAnchor.MiddleLeft);
            Anchor(_title.rectTransform, new Vector2(0f, 1f), new Vector2(330f, -50f), new Vector2(600f, 60f));

            for (int i = 0; i < Rows.Length; i++)
            {
                int index = i;
                float y = -130f - i * 74f;
                var name = NewText($"Name{i}", frame.transform, 34, TextAnchor.MiddleLeft);
                Anchor(name.rectTransform, new Vector2(0f, 1f), new Vector2(110f, y), new Vector2(140f, 60f));
                name.text = Rows[i].label;

                _values[i] = NewText($"Value{i}", frame.transform, 34, TextAnchor.MiddleRight);
                Anchor(_values[i].rectTransform, new Vector2(0f, 1f), new Vector2(250f, y), new Vector2(120f, 60f));

                var plus = NewButton(frame.transform, $"Plus{i}", "+", 40, new Color(0.25f, 0.55f, 0.95f), () => Allocate(index));
                Anchor(plus.background.rectTransform, new Vector2(0f, 1f), new Vector2(370f, y), new Vector2(64f, 60f));
                _plus[i] = plus.button;
            }

            _derived = NewText("Derived", frame.transform, 30, TextAnchor.UpperLeft);
            Anchor(_derived.rectTransform, new Vector2(0f, 1f), new Vector2(640f, -300f), new Vector2(380f, 420f));

            var reset = NewButton(frame.transform, "Reset", "초기화", 30, new Color(0.35f, 0.35f, 0.4f), Reset);
            Anchor(reset.background.rectTransform, new Vector2(1f, 0f), new Vector2(-300f, 60f), new Vector2(160f, 64f));
            var close = NewButton(frame.transform, "Close", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 0f), new Vector2(-110f, 60f), new Vector2(160f, 64f));

            _root.SetActive(false);
        }

        public void Bind(PlayerProgression progression) => _progression = progression;

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            if (open) Refresh();
        }

        public void Refresh()
        {
            if (!IsOpen || _progression == null) return;
            var progress = _progression.Progress;
            _title.text = $"{_progression.Class.DisplayName} Lv.{progress.Level}   남은 포인트 {progress.FreePoints}";
            var primary = _progression.TotalPrimary;
            var fromGear = _progression.TotalPrimary + _progression.Primary * -1f;
            for (int i = 0; i < Rows.Length; i++)
            {
                int gear = Mathf.RoundToInt(fromGear[Rows[i].stat]);
                _values[i].text = gear > 0
                    ? $"{Mathf.RoundToInt(primary[Rows[i].stat])} <size=22><color=#7CFF9A>(+{gear})</color></size>"
                    : Mathf.RoundToInt(primary[Rows[i].stat]).ToString();
                _plus[i].interactable = progress.FreePoints > 0;
            }

            var s = _progression.GetComponent<Combatant>().Stats;
            _derived.text =
                $"최대 HP   {Mathf.RoundToInt(s.MaxHealth)}\n" +
                $"공격력    {s.Attack:0.#}\n" +
                $"방어력    {s.Defense:0.#}\n" +
                $"치명타    {s.CritChance * 100f:0.#}%\n" +
                $"공격 간격 {s.AttackInterval:0.00}s\n" +
                $"회복량    ×{StatFormula.HealPower(primary):0.00}\n" +
                $"명중      {s.Accuracy * 100f:0.#}%\n" +
                $"회피      {s.Evasion * 100f:0.#}%\n" +
                $"이동 속도 {s.MoveSpeed:0.##}";
        }

        private void Allocate(int index)
        {
            if (_progression != null && _progression.TryAllocate(Rows[index].stat)) Refresh();
        }

        private void Reset()
        {
            if (_progression == null) return;
            _progression.ResetAllocation();
            Refresh();
        }
    }
}
