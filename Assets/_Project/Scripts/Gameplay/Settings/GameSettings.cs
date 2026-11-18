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
            AutoCombatChanged = null;
        }
    }
}
