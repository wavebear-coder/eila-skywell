using System;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Player-facing options, persisted locally (PlayerPrefs). Will move into the save file in Phase 6.</summary>
    public static class GameSettings
    {
        private const string AutoCombatKey = "settings.autoCombat";

        private static bool _loaded;
        private static bool _autoCombat;

        /// <summary>Raised with the new value whenever <see cref="AutoCombat"/> changes.</summary>
        public static event Action<bool> AutoCombatChanged;

        /// <summary>
        /// When on, an idle player auto-targets the nearest enemy, chases it and basic-attacks.
        /// When off, the player only acts on manual input (movement and skills).
        /// </summary>
        public static bool AutoCombat
        {
            get
            {
                Load();
                return _autoCombat;
            }
            set
            {
                Load();
                if (_autoCombat == value) return;
                _autoCombat = value;
                PlayerPrefs.SetInt(AutoCombatKey, value ? 1 : 0);
                PlayerPrefs.Save();
                AutoCombatChanged?.Invoke(value);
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

        /// <summary>Drink an HP potion below 40% HP and an MP potion below 20% MP automatically (default on).</summary>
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
            _autoCombat = PlayerPrefs.GetInt(AutoCombatKey, 1) != 0; // default: on
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _loaded = false;
            _shakeLoaded = false;
            AutoCombatChanged = null;
            FrameRateChanged = null;
            _autoPotion = null;
        }
    }
}
