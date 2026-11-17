using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Builds a character GameObject (physics body + combatant + 2.5D view). Controllers are added by callers.</summary>
    public static class CharacterFactory
    {
        public static Combatant Create(CharacterData data, Team team, Vector3 position, string name = null)
        {
            var go = new GameObject(name ?? (data != null ? data.DisplayName : "Character"));
            go.transform.position = position;

            float scale = data != null ? data.Scale : 1f;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.6f * scale;
            cc.radius = 0.35f * scale;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.stepOffset = Mathf.Min(0.3f, cc.height * 0.3f);
            cc.skinWidth = 0.02f;
            // Default (0.001) silently drops small per-frame moves, so speed would depend on frame rate.
            cc.minMoveDistance = 0f;

            var combatant = go.AddComponent<Combatant>();
            combatant.Initialize(data, team);

            Sprite[] rows = data != null && data.Sprites != null && data.Sprites.IsValid
                ? data.Sprites.Rows
                : PlaceholderSprites.CharacterRows(data != null ? data.PlaceholderColor : Color.white);
            go.AddComponent<DirectionalSpriteView>().Setup(rows, scale);

            var bar = go.AddComponent<WorldHealthBar>();
            bar.AlwaysVisible = team == Team.Player;
            bar.HeightOffset = 1.75f * scale + 0.25f;

            AddBlobShadow(go.transform, 0.9f * scale);
            return combatant;
        }

        private static void AddBlobShadow(Transform parent, float diameter)
        {
            var shadow = new GameObject("BlobShadow");
            shadow.transform.SetParent(parent, false);
            shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(diameter, diameter * 0.75f, 1f);
            var sr = shadow.AddComponent<SpriteRenderer>();
            sr.sprite = PlaceholderSprites.SoftCircle;
            sr.color = new Color(0f, 0f, 0f, 0.4f);
            sr.sortingOrder = -2; // below characters and ground effects
        }
    }
}
