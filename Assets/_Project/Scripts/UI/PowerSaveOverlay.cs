using System;
using ProjectJ.Core.Items;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>
    /// 절전 모드 for long auto-hunting: a black screen with a small summary (location, level, what was gained since it
    /// started), the world camera switched off and <see cref="Application.targetFrameRate"/> lowered to
    /// <see cref="FrameRate"/>. The game keeps running underneath; 해제 restores everything.
    /// </summary>
    internal sealed class PowerSaveOverlay
    {
        public const int FrameRate = 15;

        private readonly GameObject _root;
        private readonly Text _clock, _summary;
        private Camera _camera;
        private int _frameRateBefore;
        private long _goldAtStart;
        private int _expLevelAtStart, _itemsAtStart;
        private float _expAtStart, _startedAt, _nextRefresh;

        public bool IsOn => _root.activeSelf;

        public PowerSaveOverlay(RectTransform canvas)
        {
            var bg = NewImage("PowerSave", canvas, Color.black);
            Stretch(bg.rectTransform, -200f); // also covers the safe-area margins
            _root = bg.gameObject;

            _clock = NewText("Clock", bg.transform, 96, TextAnchor.MiddleCenter);
            Anchor(_clock.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(900f, 140f));
            _clock.color = new Color(1f, 1f, 1f, 0.7f);

            var title = NewText("Title", bg.transform, 34, TextAnchor.MiddleCenter);
            Anchor(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 95f), new Vector2(900f, 60f));
            title.text = "절전 모드 · 자동 사냥 중";
            title.color = new Color(0.55f, 0.85f, 0.65f, 0.8f);

            _summary = NewText("Summary", bg.transform, 30, TextAnchor.UpperCenter);
            Anchor(_summary.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1000f, 200f));
            _summary.supportRichText = true;
            _summary.color = new Color(1f, 1f, 1f, 0.75f);

            var exit = NewButton(bg.transform, "PowerSaveExit", "해제", 32, new Color(0.2f, 0.22f, 0.26f), () => SetOn(false));
            Anchor(exit.background.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -250f), new Vector2(300f, 80f));

            _root.SetActive(false);
        }

        public void SetOn(bool on)
        {
            if (on == IsOn) return;
            _root.SetActive(on);
            if (on)
            {
                _root.transform.SetAsLastSibling();
                _camera = Camera.main;
                if (_camera != null) _camera.enabled = false;
                _frameRateBefore = Application.targetFrameRate;
                Application.targetFrameRate = FrameRate;
                var boot = PrototypeBootstrap.Instance;
                var progression = PrototypeBootstrap.Player != null ? PrototypeBootstrap.Player.GetComponent<PlayerProgression>() : null;
                _goldAtStart = boot != null ? boot.Bag.Gold : 0;
                _itemsAtStart = boot != null ? boot.Bag.Items.Count : 0;
                _expLevelAtStart = progression != null ? progression.Level : 0;
                _expAtStart = progression != null ? progression.Progress.ExpFraction : 0f;
                _startedAt = Time.unscaledTime;
                _nextRefresh = 0f;
                Tick();
            }
            else
            {
                if (_camera != null) _camera.enabled = true;
                Application.targetFrameRate = _frameRateBefore;
            }
        }

        public void Tick()
        {
            if (!IsOn || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1f;
            _clock.text = DateTime.Now.ToString("HH:mm");
            var boot = PrototypeBootstrap.Instance;
            var player = PrototypeBootstrap.Player;
            if (boot == null || player == null) return;
            var progression = player.GetComponent<PlayerProgression>();
            string where = boot.DescribeLocation(player.transform.position, out _);
            int minutes = Mathf.FloorToInt((Time.unscaledTime - _startedAt) / 60f);
            int levels = progression != null ? progression.Level - _expLevelAtStart : 0;
            float expPct = progression != null ? (levels + progression.Progress.ExpFraction - _expAtStart) * 100f : 0f;
            string state = player.Self.IsDead ? "<color=#FF7766>쓰러짐</color>" : $"HP {player.Self.HealthFraction * 100f:0}%";
            _summary.text =
                $"{where} · Lv.{(progression != null ? progression.Level : 0)} · {state}\n" +
                $"<color=#AAAAAA>{minutes}분 동안</color>  EXP +{expPct:0.0}%  ·  골드 +{boot.Bag.Gold - _goldAtStart:N0}  ·  " +
                $"장비 +{Mathf.Max(0, boot.Bag.Items.Count - _itemsAtStart)}\n" +
                $"<color=#AAAAAA>HP 물약 {boot.Bag.CountOf(ConsumableCatalog.HpPotion)}개 · 가방 {boot.Bag.Items.Count}/{boot.Bag.Capacity}</color>";
        }
    }
}
