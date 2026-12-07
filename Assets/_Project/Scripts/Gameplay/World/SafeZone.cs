using System.Collections.Generic;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Town / sanctuary circle. Inside it nobody can be targeted or damaged (see <see cref="Combatant.ReceiveDamage"/>
    /// and <see cref="CombatantRegistry"/>), so monsters lose their target and walk home; players regenerate quickly.
    /// </summary>
    public sealed class SafeZone : MonoBehaviour
    {
        private static readonly List<SafeZone> Active = new List<SafeZone>();

        public string DisplayName = "마을";
        [Min(0.5f)] public float Radius = 12f;
        [Tooltip("Fraction of max health restored per second for players inside.")]
        [Range(0f, 1f)] public float RegenPerSecond = 0.08f;

        public Vector3 Center => transform.position;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        public bool Contains(Vector3 position) => CombatantRegistry.FlatSqrDistance(position, Center) <= Radius * Radius;

        /// <summary>The safe zone containing <paramref name="position"/>, or null (out in the danger zone).</summary>
        public static SafeZone At(Vector3 position)
        {
            for (int i = 0; i < Active.Count; i++)
                if (Active[i].Contains(position)) return Active[i];
            return null;
        }

        public static bool IsSafe(Vector3 position) => Active.Count > 0 && At(position) != null;

        public static bool IsSafe(Combatant c) => c != null && IsSafe(c.transform.position);

        private void Update()
        {
            if (RegenPerSecond <= 0f) return;
            var all = CombatantRegistry.Combatants;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (c.Team != Team.Player || c.IsDead || !Contains(c.transform.position)) continue;
                c.Regenerate(c.Stats.MaxHealth * RegenPerSecond * Time.deltaTime, environment: true);
            }
        }

        /// <summary>Creates the zone plus its ground markings (soft fill + border ring).</summary>
        public static SafeZone Create(string name, Vector3 center, float radius)
        {
            var go = new GameObject($"SafeZone ({name})");
            go.transform.position = new Vector3(center.x, 0f, center.z);
            var zone = go.AddComponent<SafeZone>();
            zone.DisplayName = name;
            zone.Radius = radius;
            GroundDecal.Disc(go.transform, center, radius * 2f, new Color(1f, 0.92f, 0.6f, 0.10f));
            var ring = GroundDecal.Disc(go.transform, center, radius * 2f, new Color(1f, 0.85f, 0.45f, 0.55f), PlaceholderSprites.Ring);
            ring.transform.position += Vector3.up * 0.005f;
            return zone;
        }
    }
}
