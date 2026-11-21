using ProjectJ.Core.Save;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;
using static ProjectJ.UI.HudKit;

namespace ProjectJ.UI
{
    /// <summary>Settings window: save status, manual save, data reset (two-step confirm), version info.</summary>
    internal sealed class SettingsPanel
    {
        private readonly GameObject _root, _confirm;
        private readonly Text _status, _shakeLabel;
        private readonly Image _shakeBg, _fpsBg, _potionBg;
        private readonly Text _fpsLabel, _potionLabel, _potionHpLabel;

        public bool IsOpen => _root.activeSelf;

        public SettingsPanel(RectTransform canvas)
        {
            var dim = NewImage("SettingsPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000f, 600f));

            var title = NewText("Title", frame, 40, TextAnchor.MiddleLeft);
            Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(200f, -55f), new Vector2(300f, 60f));
            title.text = "설정";

            var close = NewButton(frame, "SettingsClose", "닫기", 30, new Color(0.5f, 0.3f, 0.3f), () => SetOpen(false));
            Anchor(close.background.rectTransform, new Vector2(1f, 1f), new Vector2(-100f, -55f), new Vector2(140f, 60f));

            _status = NewText("Status", frame, 26, TextAnchor.UpperLeft);
            var rt = _status.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(60f, -120f);
            rt.sizeDelta = new Vector2(580f, 300f); // right side: toggles
            _status.horizontalOverflow = HorizontalWrapMode.Wrap;
            _status.supportRichText = true;

            var save = NewButton(frame, "SaveNow", "지금 저장", 30, new Color(0.25f, 0.55f, 0.95f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.SaveNow();
                Refresh();
            });
            Anchor(save.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-200f, 80f), new Vector2(320f, 72f));

            var reset = NewButton(frame, "ResetData", "데이터 초기화", 30, new Color(0.6f, 0.25f, 0.25f), () => _confirm.SetActive(true));
            Anchor(reset.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(200f, 80f), new Vector2(320f, 72f));

            var shake = NewButton(frame, "ScreenShakeToggle", "", 28, Color.white, () =>
            {
                GameSettings.ScreenShake = !GameSettings.ScreenShake;
                RefreshShake();
            });
            Anchor(shake.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -150f), new Vector2(300f, 64f));
            _shakeBg = shake.background;
            _shakeLabel = shake.label;
            var fps = NewButton(frame, "FrameRateToggle", "", 28, Color.white, () =>
            {
                GameSettings.HighFrameRate = !GameSettings.HighFrameRate;
                RefreshShake();
            });
            Anchor(fps.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -230f), new Vector2(300f, 64f));
            _fpsBg = fps.background;
            _fpsLabel = fps.label;

            var potion = NewButton(frame, "AutoPotionToggle", "", 28, Color.white, () =>
            {
                GameSettings.AutoPotion = !GameSettings.AutoPotion;
                RefreshShake();
            });
            Anchor(potion.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -310f), new Vector2(300f, 64f));
            _potionBg = potion.background;
            _potionLabel = potion.label;

            // 자동 물약 HP 기준: − [HP 40% 이하] +
            var minus = NewButton(frame, "AutoPotionHpDown", "−", 36, new Color(0.3f, 0.32f, 0.38f), () => StepPotionHp(-1));
            Anchor(minus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-305f, -390f), new Vector2(70f, 64f));
            var plus = NewButton(frame, "AutoPotionHpUp", "+", 36, new Color(0.3f, 0.32f, 0.38f), () => StepPotionHp(1));
            Anchor(plus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-75f, -390f), new Vector2(70f, 64f));
            _potionHpLabel = NewText("AutoPotionHp", frame, 26, TextAnchor.MiddleCenter);
            Anchor(_potionHpLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -390f), new Vector2(160f, 64f));
            _potionHpLabel.supportRichText = true;
            RefreshShake();

            // Confirmation overlay.
            var confirm = NewImage("Confirm", frame, new Color(0.05f, 0.05f, 0.07f, 0.97f));
            Stretch(confirm.rectTransform);
            _confirm = confirm.gameObject;
            var question = NewText("Question", confirm.transform, 32, TextAnchor.MiddleCenter);
            Anchor(question.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(900f, 200f));
            question.horizontalOverflow = HorizontalWrapMode.Wrap;
            question.supportRichText = true;
            question.text = "모든 직업의 레벨·장비·가방·재화가 초기화됩니다.\n<size=24><color=#AAAAAA>기존 저장 파일은 백업(.bak)으로 남습니다.</color></size>";
            var yes = NewButton(confirm.transform, "ConfirmReset", "초기화", 30, new Color(0.7f, 0.25f, 0.25f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.ResetSave();
            });
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-170f, 90f), new Vector2(280f, 72f));
            var no = NewButton(confirm.transform, "CancelReset", "취소", 30, new Color(0.3f, 0.3f, 0.35f), () => _confirm.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(170f, 90f), new Vector2(280f, 72f));
            _confirm.SetActive(false);

            _root.SetActive(false);
        }

        private void StepPotionHp(int direction)
        {
            GameSettings.AutoPotionHpPercent += direction * GameSettings.AutoPotionHpStep;
            RefreshShake();
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            _confirm.SetActive(false);
            if (open) Refresh();
        }

        private void RefreshShake()
        {
            bool on = GameSettings.ScreenShake;
            _shakeBg.color = on ? new Color(0.25f, 0.62f, 0.95f, 0.9f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            _shakeLabel.text = on ? "화면 흔들림 ON" : "화면 흔들림 OFF";
            if (_fpsBg == null) return; // first call happens before the other toggles exist
            bool high = GameSettings.HighFrameRate;
            _fpsBg.color = high ? new Color(0.85f, 0.55f, 0.25f, 0.9f) : new Color(0.25f, 0.62f, 0.95f, 0.9f);
            _fpsLabel.text = high ? "60 FPS (고성능)" : "30 FPS (절전)";
            bool auto = GameSettings.AutoPotion;
            _potionBg.color = auto ? new Color(0.25f, 0.62f, 0.95f, 0.9f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            _potionLabel.text = auto ? "자동 물약 ON" : "자동 물약 OFF";
            if (_potionHpLabel != null)
                _potionHpLabel.text = $"HP <color=#FFD25A>{GameSettings.AutoPotionHpPercent}%</color> 이하" +
                                      (auto ? "" : "\n<size=18><color=#888888>(꺼짐)</color></size>");
        }

        public void Refresh()
        {
            if (!IsOpen) return;
            var boot = PrototypeBootstrap.Instance;
            if (boot == null) return;

            string saved = boot.LastSavedAt.HasValue ? boot.LastSavedAt.Value.ToString("HH:mm:ss") : "아직 없음";
            string mode = boot.UseSaveFile ? "켜짐 (변경 후 2초 뒤 · 앱 전환/종료 시)" : "<color=#FF8C78>꺼짐 (테스트 모드)</color>";
            string load;
            switch (boot.LoadStatus)
            {
                case SaveLoadStatus.Loaded: load = "저장 데이터를 불러왔습니다"; break;
                case SaveLoadStatus.RecoveredFromCorrupt: load = "<color=#FF8C78>저장 파일이 손상되어 새로 시작했습니다 (백업 보관)</color>"; break;
                case SaveLoadStatus.NewerVersion: load = "<color=#FF8C78>더 새로운 버전의 저장 파일이라 불러오지 않았습니다</color>"; break;
                default: load = "새 계정"; break;
            }
            _status.text =
                $"자동 저장: {mode}\n마지막 저장: {saved}\n시작 상태: {load}\n\n" +
                $"<color=#AAAAAA>버전 {Application.version} · 저장 형식 v{SaveData.CurrentVersion}\n" +
                $"{(boot.Saves != null ? boot.Saves.Path : "-")}\n" +
                "한글 글꼴: 나눔고딕 (SIL Open Font License 1.1)</color>";
        }
    }
}
