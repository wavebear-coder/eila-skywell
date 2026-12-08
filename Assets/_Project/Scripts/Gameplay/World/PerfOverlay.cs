using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>측정용 (개발 빌드 · 에디터만): FPS and active monsters in the bottom-left corner.</summary>
    public sealed class PerfOverlay : MonoBehaviour
    {
        private const float Interval = 0.5f;
        private float _since;
        private int _frames;
        private GUIStyle _style;

        public string Text { get; private set; } = "";

        private void Update()
        {
            _frames++;
            float elapsed = Time.unscaledTime - _since;
            if (elapsed < Interval) return;
            int monsters = 0;
            var all = CombatantRegistry.Combatants;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].Team == Team.Monster) monsters++;
            Text = $"FPS {_frames / elapsed:0} · 몬스터 {monsters}";
            _since = Time.unscaledTime;
            _frames = 0;
        }

        private void OnGUI()
        {
            if (_style == null) _style = new GUIStyle(GUI.skin.label);
            _style.fontSize = Mathf.Max(14, Screen.height / 45);
            float height = _style.fontSize * 1.6f;
            GUI.Label(new Rect(8f, Screen.height - height, Screen.width * 0.4f, height), Text, _style);
        }
    }
}
