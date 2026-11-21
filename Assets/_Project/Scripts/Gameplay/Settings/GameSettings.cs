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
            _autoPotion = null;
        }
    }
}
