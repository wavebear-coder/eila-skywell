using System;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>The 자동 전투 button's three states (saved as ints: 0 off, 1 full, 2 basic only).</summary>
    public enum AutoCombatMode
    {
        Off = 0,
        /// <summary>AUTO: chase, basic-attack and cast every skill as soon as it is ready.</summary>
        Full = 1,
        /// <summary>평타만: chase and basic-attack only; skills stay manual.</summary>
        BasicOnly = 2,
    }

    /// <summary>Player-facing options, persisted locally (PlayerPrefs). Will move into the save file in Phase 6.</summary>
    public static class GameSettings
    {
        private const string AutoCombatKey = "settings.autoCombat";

        private static bool _loaded;
        private static AutoCombatMode _autoCombatMode;

        /// <summary>Raised with the new value whenever <see cref="AutoCombat"/> (on/off) changes.</summary>
        public static event Action<bool> AutoCombatChanged;
        /// <summary>Raised with the new mode whenever <see cref="AutoCombatMode"/> changes.</summary>
        public static event Action<AutoCombatMode> AutoCombatModeChanged;

        /// <summary>자동 전투 mode. The button cycles Off → AUTO (skills too) → 평타만 → Off (<see cref="NextAutoCombatMode"/>).</summary>
        public static AutoCombatMode AutoCombatMode
        {
            get
            {
                Load();
                return _autoCombatMode;
            }
            set
            {
                Load();
                if (value < AutoCombatMode.Off || value > AutoCombatMode.BasicOnly) value = AutoCombatMode.Off;
                if (_autoCombatMode == value) return;
                bool wasOn = _autoCombatMode != AutoCombatMode.Off;
                _autoCombatMode = value;
                PlayerPrefs.SetInt(AutoCombatKey, (int)value);
                PlayerPrefs.Save();
                AutoCombatModeChanged?.Invoke(value);
                if (wasOn != (value != AutoCombatMode.Off)) AutoCombatChanged?.Invoke(value != AutoCombatMode.Off);
            }
        }

        /// <summary>The mode after one more press of the 자동 전투 button.</summary>
        public static AutoCombatMode NextAutoCombatMode(AutoCombatMode mode)
        {
            switch (mode)
            {
                case AutoCombatMode.Off: return AutoCombatMode.Full;
                case AutoCombatMode.Full: return AutoCombatMode.BasicOnly;
                default: return AutoCombatMode.Off;
            }
        }

        /// <summary>True in AUTO mode: skills are cast automatically when ready.</summary>
        public static bool AutoSkills => AutoCombatMode == AutoCombatMode.Full;

        /// <summary>
        /// On (AUTO or 평타만): an idle player auto-targets the nearest enemy, chases it and basic-attacks.
        /// Off: the player only acts on manual input. Setting true from Off picks 평타만 (the old behaviour);
        /// setting true while already on keeps the current mode.
        /// </summary>
        public static bool AutoCombat
        {
            get => AutoCombatMode != AutoCombatMode.Off;
            set
            {
                if (value == AutoCombat) return;
                AutoCombatMode = value ? AutoCombatMode.BasicOnly : AutoCombatMode.Off;
            }
        }

        private const string ScreenShakeKey = "settings.screenShake";
        private static bool _shakeLoaded, _screenShake;

        /// <summary>Camera shake on hits (on by default).</summary>
        public static bool ScreenShake
        {
            get
            {
                if (!_shakeLoaded)
                {
                    _shakeLoaded = true;
                    _screenShake = PlayerPrefs.GetInt(ScreenShakeKey, 1) != 0;
                }
                return _screenShake;
            }
            set
            {
                _shakeLoaded = true;
                if (_screenShake == value) return;
                _screenShake = value;
                PlayerPrefs.SetInt(ScreenShakeKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private const string HighFpsKey = "settings.highFps";
        private const string AutoPotionKey = "settings.autoPotion";

        /// <summary>Raised with the new value when <see cref="HighFrameRate"/> changes.</summary>
        public static event Action<bool> FrameRateChanged;

        /// <summary>60 fps when on; 30 fps (default) saves battery and heat on phones.</summary>
        public static bool HighFrameRate
        {
            get => PlayerPrefs.GetInt(HighFpsKey, 0) != 0;
            set
            {
                if (HighFrameRate == value) return;
                PlayerPrefs.SetInt(HighFpsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                FrameRateChanged?.Invoke(value);
            }
        }

        /// <summary>Drink an HP potion below <see cref="AutoPotionHpPercent"/> HP automatically, one per second (default on).</summary>
        public static bool AutoPotion
        {
            // Cached: read several times a second, and PlayerPrefs is a JNI call on Android.
            get => _autoPotion ??= PlayerPrefs.GetInt(AutoPotionKey, 1) != 0;
            set
            {
                _autoPotion = value;
                PlayerPrefs.SetInt(AutoPotionKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static bool? _autoPotion;

        private const string AutoPotionHpKey = "settings.autoPotionHp";
        public const int AutoPotionHpMin = 10, AutoPotionHpMax = 90, AutoPotionHpStep = 10, AutoPotionHpDefault = 40;

        /// <summary>자동 물약: drink an HP potion when HP falls below this percent (10–90, steps of 10, default 40).</summary>
        public static int AutoPotionHpPercent
        {
            get => _autoPotionHp ??= Clamp(PlayerPrefs.GetInt(AutoPotionHpKey, AutoPotionHpDefault));
            set
            {
                _autoPotionHp = Clamp(value);
                PlayerPrefs.SetInt(AutoPotionHpKey, _autoPotionHp.Value);
                PlayerPrefs.Save();
            }
        }

        private static int? _autoPotionHp;

        private static int Clamp(int percent) =>
            Math.Max(AutoPotionHpMin, Math.Min(AutoPotionHpMax, (int)Math.Round(percent / (double)AutoPotionHpStep) * AutoPotionHpStep));

        // ---------- 자동 분해 ----------
        private const string AutoDismantleKey = "settings.autoDismantle";
        /// <summary>Highest grade 자동 분해 can be set to (고급 = Rare).</summary>
        public const int AutoDismantleMaxGrade = 2;

        /// <summary>
        /// 자동 분해: picked-up equipment of this grade (as int: 0 노말, 1 매직, 2 고급) or lower is dismantled at once,
        /// unless it would make the current class stronger. −1 = off (default).
        /// </summary>
        public static int AutoDismantleGrade
        {
            get => _autoDismantle ??= Math.Max(-1, Math.Min(AutoDismantleMaxGrade, PlayerPrefs.GetInt(AutoDismantleKey, -1)));
            set
            {
                _autoDismantle = Math.Max(-1, Math.Min(AutoDismantleMaxGrade, value));
                PlayerPrefs.SetInt(AutoDismantleKey, _autoDismantle.Value);
                PlayerPrefs.Save();
            }
        }

        private static int? _autoDismantle;

        // ---------- 물약 소진 시 자동 귀환 ----------
        private const string AutoRecallKey = "settings.autoRecallNoPotion";

        /// <summary>When HP 물약 run out in the field, start the return to town by itself (default on).</summary>
        public static bool AutoRecallWhenOutOfPotions
        {
            get => _autoRecall ??= PlayerPrefs.GetInt(AutoRecallKey, 1) != 0;
            set
            {
                _autoRecall = value;
                PlayerPrefs.SetInt(AutoRecallKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        private static bool? _autoRecall;

        // ---------- 자동 전투 추적 범위 ----------
        private const string ChaseRangeKey = "settings.autoChaseRange";
        /// <summary>Selectable 추적 범위 (m).</summary>
        public static readonly int[] AutoChaseRanges = { 5, 7, 10, 15, 20 };
        public const int AutoChaseRangeDefault = 7;

        /// <summary>자동 전투 추적 범위 in metres: how far an idle player looks for and chases enemies (5/7/10/15/20, default 7).</summary>
        public static int AutoChaseRange
        {
            get => _chaseRange ??= SnapChase(PlayerPrefs.GetInt(ChaseRangeKey, AutoChaseRangeDefault));
            set
            {
                _chaseRange = SnapChase(value);
                PlayerPrefs.SetInt(ChaseRangeKey, _chaseRange.Value);
                PlayerPrefs.Save();
            }
        }

        private static int? _chaseRange;

        /// <summary>One step up/down the <see cref="AutoChaseRanges"/> list (clamped at the ends).</summary>
        public static int StepChaseRange(int current, int direction)
        {
            int i = Array.IndexOf(AutoChaseRanges, SnapChase(current));
            return AutoChaseRanges[Math.Max(0, Math.Min(AutoChaseRanges.Length - 1, i + Math.Sign(direction)))];
        }

        private static int SnapChase(int metres)
        {
            int best = AutoChaseRanges[0];
            foreach (int r in AutoChaseRanges)
                if (Math.Abs(r - metres) < Math.Abs(best - metres)) best = r;
            return best;
        }

        // ---------- 자동 보급 루프 · 버프 자동 유지 ----------
        private static readonly System.Collections.Generic.Dictionary<string, int> IntCache = new System.Collections.Generic.Dictionary<string, int>();

        private static int GetInt(string key, int fallback)
        {
            if (!IntCache.TryGetValue(key, out int v)) IntCache[key] = v = PlayerPrefs.GetInt(key, fallback);
            return v;
        }

        private static void SetInt(string key, int value)
        {
            IntCache[key] = value;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }

        // ---------- HUD 오른쪽 탭 ----------
        /// <summary>Which top-right side tab is open: 0 = none, 1 = 과제, 2 = 탐지 (default).</summary>
        public static int HudSideTab
        {
            get => Math.Max(0, Math.Min(2, GetInt("settings.hudSideTab", 2)));
            set => SetInt("settings.hudSideTab", Math.Max(0, Math.Min(2, value)));
        }

        // ---------- UI 크기 ----------
        /// <summary>UI 크기 단계 (매우 작게 … 매우 크게) → HUD scale.</summary>
        public static readonly float[] UiScales = { 0.86f, 0.93f, 1f, 1.04f, 1.08f };
        public static readonly string[] UiScaleNames = { "매우 작게", "작게", "보통", "크게", "매우 크게" };
        public const int UiScaleDefault = 2;
        public static event Action UiScaleChanged;

        public static int UiScaleLevel
        {
            get => Math.Max(0, Math.Min(UiScales.Length - 1, GetInt("settings.uiScale", UiScaleDefault)));
            set
            {
                int v = Math.Max(0, Math.Min(UiScales.Length - 1, value));
                if (v == UiScaleLevel) return;
                SetInt("settings.uiScale", v);
                UiScaleChanged?.Invoke();
            }
        }

        public static float UiScale => UiScales[UiScaleLevel];

        /// <summary>자동 보급: after returning to town, walk to the 잡화상, sell (see <see cref="AutoSellGrade"/>) and buy HP 물약 (default on).</summary>
        public static bool AutoSupply
        {
            get => GetInt("settings.autoSupply", 1) != 0;
            set => SetInt("settings.autoSupply", value ? 1 : 0);
        }

        public const int SupplyPotionsMin = 10, SupplyPotionsMax = 200, SupplyPotionsStep = 10, SupplyPotionsDefault = 30;

        /// <summary>자동 보급 buys HP 물약 up to this many (10–200, steps of 10, default 30).</summary>
        public static int AutoSupplyPotions
        {
            get => SnapSupply(GetInt("settings.autoSupplyPotions", SupplyPotionsDefault));
            set => SetInt("settings.autoSupplyPotions", SnapSupply(value));
        }

        private static int SnapSupply(int n) =>
            Math.Max(SupplyPotionsMin, Math.Min(SupplyPotionsMax, (int)Math.Round(n / (double)SupplyPotionsStep) * SupplyPotionsStep));

        /// <summary>자동 보급 sells equipment of this grade or lower (0 노말, 1 매직, 2 고급) — never locked/worn/▲ items. −1 = off (default).</summary>
        public static int AutoSellGrade
        {
            get => Math.Max(-1, Math.Min(AutoDismantleMaxGrade, GetInt("settings.autoSellGrade", -1)));
            set => SetInt("settings.autoSellGrade", Math.Max(-1, Math.Min(AutoDismantleMaxGrade, value)));
        }

        /// <summary>가방이 가득 차면 자동 귀환 (default on).</summary>
        public static bool AutoRecallWhenBagFull
        {
            get => GetInt("settings.autoRecallBagFull", 1) != 0;
            set => SetInt("settings.autoRecallBagFull", value ? 1 : 0);
        }

        /// <summary>자동 보관: when the bag is still full after 자동 판매, walk to the 창고지기 and store items (default on).</summary>
        public static bool AutoStore
        {
            get => GetInt("settings.autoStore", 1) != 0;
            set => SetInt("settings.autoStore", value ? 1 : 0);
        }

        /// <summary>After an automatic return (물약 소진 / 가방 가득) and 자동 보급, walk back to the last hunting spot (default on).</summary>
        public static bool ReturnAfterSupply
        {
            get => GetInt("settings.returnAfterSupply", 1) != 0;
            set => SetInt("settings.returnAfterSupply", value ? 1 : 0);
        }

        /// <summary>버프 자동 유지 for one family (힘·명중·회피·방어): re-drink the best owned grade when it runs out in a fight.</summary>
        public static bool BuffAutoKeep(Core.Items.ConsumableKind kind) => GetInt($"settings.buffKeep.{kind}", 0) != 0;

        public static void SetBuffAutoKeep(Core.Items.ConsumableKind kind, bool on) => SetInt($"settings.buffKeep.{kind}", on ? 1 : 0);

        // ---------- 근처 탐지 ----------
        /// <summary>Raised when a 탐지 항목 is switched on/off (the list re-scans at once).</summary>
        public static event Action DetectFilterChanged;

        /// <summary>탐지 대상 on/off per kind (all on by default).</summary>
        public static bool DetectEnabled(Core.Detection.DetectKind kind) => GetInt($"settings.detect.{(int)kind}", 1) != 0;

        public static void SetDetectEnabled(Core.Detection.DetectKind kind, bool on)
        {
            if (DetectEnabled(kind) == on) return;
            SetInt($"settings.detect.{(int)kind}", on ? 1 : 0);
            DetectFilterChanged?.Invoke();
        }

        /// <summary>탐지 방식: 자동 (default) or 수동.</summary>
        public static Core.Detection.DetectMode DetectMode
        {
            get => GetInt("settings.detectMode", 0) == 1 ? Core.Detection.DetectMode.Manual : Core.Detection.DetectMode.Auto;
            set => SetInt("settings.detectMode", value == Core.Detection.DetectMode.Manual ? 1 : 0);
        }

        /// <summary>자동 탐지 ON/OFF (default on).</summary>
        public static bool DetectAutoOn
        {
            get => GetInt("settings.detectAutoOn", 1) != 0;
            set => SetInt("settings.detectAutoOn", value ? 1 : 0);
        }

        private const string LastClassKey = "player.lastClass";

        public static ClassId LastClass(ClassId fallback)
        {
            int v = PlayerPrefs.GetInt(LastClassKey, (int)fallback);
            return System.Enum.IsDefined(typeof(ClassId), v) ? (ClassId)v : fallback;
        }

        public static void SetLastClass(ClassId id)
        {
            PlayerPrefs.SetInt(LastClassKey, (int)id);
            PlayerPrefs.Save();
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            int stored = PlayerPrefs.GetInt(AutoCombatKey, (int)AutoCombatMode.Off); // fresh install: OFF (old saves: 1 = on → AUTO)
            _autoCombatMode = stored >= 0 && stored <= (int)AutoCombatMode.BasicOnly ? (AutoCombatMode)stored : AutoCombatMode.Off;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _shakeLoaded = false;
            AutoCombatChanged = null;
            AutoCombatModeChanged = null;
            FrameRateChanged = null;
            DetectFilterChanged = null;
            _autoPotion = null;
            _autoPotionHp = null;
            _autoDismantle = null;
            _autoRecall = null;
            _chaseRange = null;
            IntCache.Clear();
        }
    }
}
