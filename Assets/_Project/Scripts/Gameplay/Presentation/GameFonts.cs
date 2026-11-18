using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// UI / world-text font. Bundles Nanum Gothic (SIL OFL 1.1, see Resources/Fonts/NanumGothic-OFL.txt) so Korean
    /// renders on every device instead of relying on OS font fallback (unreliable on Android).
    /// </summary>
    public static class GameFonts
    {
        public const string ResourcePath = "Fonts/NanumGothic-Regular";
        private static Font _ui;

        public static Font Ui
        {
            get
            {
                if (_ui != null) return _ui;
                _ui = Resources.Load<Font>(ResourcePath);
                if (_ui == null) _ui = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _ui;
            }
        }
    }
}
