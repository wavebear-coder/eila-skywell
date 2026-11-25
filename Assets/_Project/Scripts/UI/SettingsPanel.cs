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
        private readonly GameObject _root, _confirm, _detectRoot;
        private readonly Image[] _detectBgs = new Image[Core.Detection.DetectRules.AllKinds.Length];
        private readonly Text[] _detectLabels = new Text[Core.Detection.DetectRules.AllKinds.Length];
        private readonly Text _status, _shakeLabel;
        private readonly Image _shakeBg, _fpsBg, _potionBg;
        private readonly Text _fpsLabel, _potionLabel, _potionHpLabel;
        private readonly Image _dismantleBg, _recallBg;
        private readonly Text _dismantleLabel, _recallLabel, _chaseLabel;
        private readonly Image _supplyBg, _sellBg, _bagRecallBg, _returnBg, _storeBg;
        private readonly Text _supplyLabel, _supplyCountLabel, _sellLabel, _bagRecallLabel, _returnLabel, _storeLabel;

        public bool IsOpen => _root.activeSelf;

        public SettingsPanel(RectTransform canvas)
        {
            var dim = NewImage("SettingsPanel", canvas, new Color(0f, 0f, 0f, 0.5f));
            Stretch(dim.rectTransform);
            _root = dim.gameObject;

            var frame = NewImage("Frame", dim.transform, new Color(0.08f, 0.09f, 0.12f, 0.97f)).rectTransform;
            Anchor(frame, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1380f, 860f));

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

            // 물약 소진 시 자동 귀환
            var recall = NewButton(frame, "AutoRecallToggle", "", 26, Color.white, () =>
            {
                GameSettings.AutoRecallWhenOutOfPotions = !GameSettings.AutoRecallWhenOutOfPotions;
                RefreshShake();
            });
            Anchor(recall.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -470f), new Vector2(300f, 64f));
            _recallBg = recall.background;
            _recallLabel = recall.label;

            // 자동 분해: 끔 → 노말 → 매직 이하 → 고급 이하 → 끔
            var dismantle = NewButton(frame, "AutoDismantleCycle", "", 26, Color.white, () =>
            {
                int g = GameSettings.AutoDismantleGrade + 1;
                GameSettings.AutoDismantleGrade = g > GameSettings.AutoDismantleMaxGrade ? -1 : g;
                RefreshShake();
            });
            Anchor(dismantle.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -550f), new Vector2(300f, 64f));
            _dismantleBg = dismantle.background;
            _dismantleLabel = dismantle.label;
            _dismantleLabel.supportRichText = true;

            // 자동 전투 추적 범위: − [추적 7m] +
            var chaseMinus = NewButton(frame, "ChaseRangeDown", "−", 36, new Color(0.3f, 0.32f, 0.38f), () => StepChase(-1));
            Anchor(chaseMinus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-305f, -630f), new Vector2(70f, 64f));
            var chasePlus = NewButton(frame, "ChaseRangeUp", "+", 36, new Color(0.3f, 0.32f, 0.38f), () => StepChase(1));
            Anchor(chasePlus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-75f, -630f), new Vector2(70f, 64f));
            _chaseLabel = NewText("ChaseRange", frame, 26, TextAnchor.MiddleCenter);
            Anchor(_chaseLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -630f), new Vector2(160f, 64f));
            _chaseLabel.supportRichText = true;

            // 자동 보급 column (left of the toggles).
            var supplyCaption = NewText("SupplyCaption", frame, 24, TextAnchor.MiddleCenter);
            Anchor(supplyCaption.rectTransform, new Vector2(1f, 1f), new Vector2(-530f, -105f), new Vector2(300f, 34f));
            supplyCaption.text = "자동 보급 (마을 귀환 시)";
            supplyCaption.color = new Color(1f, 1f, 1f, 0.6f);
            (Image, Text) Toggle(string name, float y, System.Action onClick)
            {
                var b = NewButton(frame, name, "", 26, Color.white, () =>
                {
                    onClick();
                    RefreshShake();
                });
                Anchor(b.background.rectTransform, new Vector2(1f, 1f), new Vector2(-530f, y), new Vector2(300f, 64f));
                b.label.supportRichText = true;
                return (b.background, b.label);
            }
            (_supplyBg, _supplyLabel) = Toggle("AutoSupplyToggle", -150f, () => GameSettings.AutoSupply = !GameSettings.AutoSupply);
            var supplyMinus = NewButton(frame, "SupplyDown", "−", 36, new Color(0.3f, 0.32f, 0.38f),
                () => { GameSettings.AutoSupplyPotions -= GameSettings.SupplyPotionsStep; RefreshShake(); });
            Anchor(supplyMinus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-645f, -230f), new Vector2(70f, 64f));
            var supplyPlus = NewButton(frame, "SupplyUp", "+", 36, new Color(0.3f, 0.32f, 0.38f),
                () => { GameSettings.AutoSupplyPotions += GameSettings.SupplyPotionsStep; RefreshShake(); });
            Anchor(supplyPlus.background.rectTransform, new Vector2(1f, 1f), new Vector2(-415f, -230f), new Vector2(70f, 64f));
            _supplyCountLabel = NewText("SupplyCount", frame, 24, TextAnchor.MiddleCenter);
            Anchor(_supplyCountLabel.rectTransform, new Vector2(1f, 1f), new Vector2(-530f, -230f), new Vector2(160f, 64f));
            _supplyCountLabel.supportRichText = true;
            (_sellBg, _sellLabel) = Toggle("AutoSellCycle", -310f, () =>
            {
                int g = GameSettings.AutoSellGrade + 1;
                GameSettings.AutoSellGrade = g > GameSettings.AutoDismantleMaxGrade ? -1 : g;
            });
            (_bagRecallBg, _bagRecallLabel) = Toggle("BagFullRecallToggle", -390f,
                () => GameSettings.AutoRecallWhenBagFull = !GameSettings.AutoRecallWhenBagFull);
            (_storeBg, _storeLabel) = Toggle("AutoStoreToggle", -470f, () => GameSettings.AutoStore = !GameSettings.AutoStore);
            (_returnBg, _returnLabel) = Toggle("ReturnAfterSupplyToggle", -550f,
                () => GameSettings.ReturnAfterSupply = !GameSettings.ReturnAfterSupply);

            // 근처 탐지: 탐지하지 않을 항목 고르기.
            var detect = NewButton(frame, "DetectFilterOpen", "탐지 항목 설정", 26, new Color(0.3f, 0.45f, 0.6f, 0.95f), () => SetDetectOpen(true));
            Anchor(detect.background.rectTransform, new Vector2(1f, 1f), new Vector2(-190f, -710f), new Vector2(300f, 64f));

            var hint = NewText("Hints", frame, 22, TextAnchor.UpperLeft);
            var hrt = hint.rectTransform;
            hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 1f);
            hrt.pivot = new Vector2(0f, 1f);
            hrt.anchoredPosition = new Vector2(60f, -450f);
            hrt.sizeDelta = new Vector2(560f, 220f);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            hint.color = new Color(1f, 1f, 1f, 0.55f);
            hint.text = "· 자동 귀환: HP 물약이 다 떨어지면 마을로 돌아갑니다\n" +
                        "· 자동 분해: 주운 장비 중 선택 등급 이하를 바로 파편 조각으로 (더 좋은 장비·잠금은 제외)\n" +
                        "· 추적 범위: 자동 전투가 적을 찾아 쫓아가는 거리\n" +
                        "· 탐지 항목: 미니맵 옆 근처 탐지 목록에서 뺄 대상\n" +
                        "· 적대 플레이어: 자동 전투는 먼저 공격해 온 플레이어에게만 반격 (침입 경고의 맞서기 / 피하기는 직접)\n" +
                        "· 자동 보급: 귀환하면 잡화상 모라에게 걸어가 자동 판매(▲·잠금 제외)와 HP 물약 구매 → 그래도 가방이 가득하면 창고지기 구스타에게 보관(▲·잠금 제외) → 자동 귀환이었으면 사냥터로 복귀";
            RefreshShake();

            // Confirmation overlay.
            var confirm = NewImage("Confirm", frame, new Color(0.05f, 0.05f, 0.07f, 0.97f));
            Stretch(confirm.rectTransform);
            _confirm = confirm.gameObject;
            var question = NewText("Question", confirm.transform, 32, TextAnchor.MiddleCenter);
            Anchor(question.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), new Vector2(900f, 200f));
            question.horizontalOverflow = HorizontalWrapMode.Wrap;
            question.supportRichText = true;
            question.text = (GameSession.Active ? "이 캐릭터의 레벨·장비·가방·창고·재화가 초기화됩니다.\n<size=22><color=#AAAAAA>외형 보관함은 유지 · 기존 저장 파일은 백업(.bak)으로 남습니다.</color></size>"
                : "모든 직업의 레벨·장비·가방·재화가 초기화됩니다.\n<size=22><color=#AAAAAA>기존 저장 파일은 백업(.bak)으로 남습니다.</color></size>");
            var yes = NewButton(confirm.transform, "ConfirmReset", "초기화", 30, new Color(0.7f, 0.25f, 0.25f), () =>
            {
                var boot = PrototypeBootstrap.Instance;
                if (boot != null) boot.ResetSave();
            });
            Anchor(yes.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(-170f, 90f), new Vector2(280f, 72f));
            var no = NewButton(confirm.transform, "CancelReset", "취소", 30, new Color(0.3f, 0.3f, 0.35f), () => _confirm.SetActive(false));
            Anchor(no.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(170f, 90f), new Vector2(280f, 72f));
            _confirm.SetActive(false);

            // 탐지 항목 overlay: one toggle per kind (ON = listed).
            var detectBg = NewImage("DetectFilter", frame, new Color(0.06f, 0.07f, 0.09f, 1f));
            Stretch(detectBg.rectTransform);
            _detectRoot = detectBg.gameObject;
            var detectTitle = NewText("Title", detectBg.transform, 34, TextAnchor.MiddleCenter);
            Anchor(detectTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(900f, 60f));
            detectTitle.text = "근처 탐지 항목";
            var detectHint = NewText("Hint", detectBg.transform, 22, TextAnchor.MiddleCenter);
            Anchor(detectHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1100f, 40f));
            detectHint.text = "OFF로 둔 항목은 탐지 목록(미니맵 옆)에 나오지 않습니다";
            detectHint.color = new Color(1f, 1f, 1f, 0.6f);
            var kinds = Core.Detection.DetectRules.AllKinds;
            for (int i = 0; i < kinds.Length; i++)
            {
                var kind = kinds[i];
                int col = i % 2, row = i / 2;
                var b = NewButton(detectBg.transform, "Detect" + kind, "", 28, Color.white, () =>
                {
                    GameSettings.SetDetectEnabled(kind, !GameSettings.DetectEnabled(kind));
                    RefreshDetect();
                });
                Anchor(b.background.rectTransform, new Vector2(0.5f, 1f), new Vector2(col == 0 ? -220f : 220f, -230f - row * 100f), new Vector2(400f, 76f));
                b.label.supportRichText = true;
                _detectBgs[i] = b.background;
                _detectLabels[i] = b.label;
            }
            var detectNote = NewText("Note", detectBg.transform, 20, TextAnchor.MiddleCenter);
            Anchor(detectNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -540f), new Vector2(1100f, 40f));
            detectNote.text = "적대 · 호의 플레이어는 다른 유저가 들어오면 표시됩니다 (지금은 없음)";
            detectNote.color = new Color(1f, 1f, 1f, 0.45f);
            var detectClose = NewButton(detectBg.transform, "DetectFilterClose", "확인", 30, new Color(0.25f, 0.55f, 0.95f), () => SetDetectOpen(false));
            Anchor(detectClose.background.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 90f), new Vector2(280f, 72f));
            _detectRoot.SetActive(false);

            _root.SetActive(false);
        }

        private void StepChase(int direction)
        {
            GameSettings.AutoChaseRange = GameSettings.StepChaseRange(GameSettings.AutoChaseRange, direction);
            RefreshShake();
        }

        private static string DismantleText(int grade) =>
            grade < 0 ? "자동 분해 끔"
            : grade == 0 ? $"자동 분해: {Core.Items.ItemGrades.DisplayName(Core.Items.ItemGrade.Normal)}"
            : $"자동 분해: {Core.Items.ItemGrades.DisplayName((Core.Items.ItemGrade)grade)} 이하";

        private void StepPotionHp(int direction)
        {
            GameSettings.AutoPotionHpPercent += direction * GameSettings.AutoPotionHpStep;
            RefreshShake();
        }

        private void SetDetectOpen(bool open)
        {
            _detectRoot.SetActive(open);
            if (open)
            {
                _detectRoot.transform.SetAsLastSibling();
                RefreshDetect();
            }
        }

        private void RefreshDetect()
        {
            var kinds = Core.Detection.DetectRules.AllKinds;
            for (int i = 0; i < kinds.Length; i++)
            {
                bool on = GameSettings.DetectEnabled(kinds[i]);
                var c = DetectionPanel.KindColor(kinds[i]);
                _detectBgs[i].color = on ? new Color(c.r * 0.55f, c.g * 0.55f, c.b * 0.55f, 0.95f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
                _detectLabels[i].text = $"{Core.Detection.DetectRules.KindName(kinds[i])}  {(on ? "<color=#FFFFFF>ON</color>" : "<color=#888888>OFF</color>")}";
            }
        }

        public void SetOpen(bool open)
        {
            _root.SetActive(open);
            _confirm.SetActive(false);
            if (_detectRoot != null) _detectRoot.SetActive(false);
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
                                      (auto ? "" : "\n<size=16><color=#888888>(꺼짐)</color></size>");
            if (_recallBg == null) return; // built after the potion rows
            bool recall = GameSettings.AutoRecallWhenOutOfPotions;
            _recallBg.color = recall ? new Color(0.25f, 0.62f, 0.95f, 0.9f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            _recallLabel.text = recall ? "물약 소진 시 귀환 ON" : "물약 소진 시 귀환 OFF";
            if (_dismantleBg == null) return;
            int grade = GameSettings.AutoDismantleGrade;
            _dismantleBg.color = grade >= 0 ? new Color(0.3f, 0.45f, 0.6f, 0.95f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            _dismantleLabel.text = DismantleText(grade);
            if (_chaseLabel != null) _chaseLabel.text = $"추적 <color=#FFD25A>{GameSettings.AutoChaseRange}m</color>";
            if (_supplyBg == null) return;
            Color On(bool on) => on ? new Color(0.25f, 0.62f, 0.95f, 0.9f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            bool supply = GameSettings.AutoSupply;
            _supplyBg.color = On(supply);
            _supplyLabel.text = supply ? "자동 보급 ON" : "자동 보급 OFF";
            _supplyCountLabel.text = $"HP 물약 <color=#FFD25A>{GameSettings.AutoSupplyPotions}</color>개";
            int sell = GameSettings.AutoSellGrade;
            _sellBg.color = sell >= 0 ? new Color(0.85f, 0.55f, 0.2f, 0.95f) : new Color(0.2f, 0.2f, 0.24f, 0.9f);
            _sellLabel.text = sell < 0 ? "자동 판매 끔"
                : sell == 0 ? $"자동 판매: {Core.Items.ItemGrades.DisplayName(Core.Items.ItemGrade.Normal)}"
                : $"자동 판매: {Core.Items.ItemGrades.DisplayName((Core.Items.ItemGrade)sell)} 이하";
            _bagRecallBg.color = On(GameSettings.AutoRecallWhenBagFull);
            _bagRecallLabel.text = GameSettings.AutoRecallWhenBagFull ? "가방 가득 시 귀환 ON" : "가방 가득 시 귀환 OFF";
            _storeBg.color = On(GameSettings.AutoStore);
            _storeLabel.text = GameSettings.AutoStore ? "판매 후 가득하면 창고 보관 ON" : "판매 후 가득하면 창고 보관 OFF";
            _returnBg.color = On(GameSettings.ReturnAfterSupply);
            _returnLabel.text = GameSettings.ReturnAfterSupply ? "보급 후 사냥터 복귀 ON" : "보급 후 사냥터 복귀 OFF";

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
