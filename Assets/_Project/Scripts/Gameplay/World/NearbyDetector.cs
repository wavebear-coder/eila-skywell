using System.Collections.Generic;
using ProjectJ.Core.Detection;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>Gathers everything 근처 탐지 can list: combatants (monsters, bosses, players, 동료) and town NPCs.</summary>
    public static class NearbyDetector
    {
        private static readonly List<DetectCandidate> Buffer = new List<DetectCandidate>();

        /// <summary>What a living combatant counts as (other than <paramref name="self"/>).</summary>
        public static DetectKind KindOf(Combatant c)
        {
            if (c.Team == Team.Monster) return c.IsBoss ? DetectKind.Boss : DetectKind.Monster;
            var other = c.GetComponent<FieldPlayer>();
            if (other != null) return other.Hostile ? DetectKind.HostilePlayer : DetectKind.FriendlyPlayer;
            if (c.Team == Team.Rival) return DetectKind.HostilePlayer;
            if (c.GetComponent<CompanionController>() != null) return DetectKind.Companion;
            // Any other character on the player's side.
            return DetectKind.FriendlyPlayer;
        }

        public static string NameOf(Combatant c)
        {
            var other = c.GetComponent<FieldPlayer>();
            if (other != null) return other.DisplayName;
            var data = c.Data;
            if (data == null) return c.name;
            return c.Team == Team.Monster ? $"{data.DisplayName} Lv.{data.Level}" : data.DisplayName;
        }

        /// <summary>The nearest things around <paramref name="self"/>, filtered by the 설정 탐지 항목.</summary>
        public static List<DetectEntry> Scan(Combatant self)
        {
            Buffer.Clear();
            var all = CombatantRegistry.Combatants;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                if (c == null || c == self || c.IsDead) continue;
                var p = c.transform.position;
                Buffer.Add(new DetectCandidate(KindOf(c), NameOf(c), p.x, p.z, c));
            }
            foreach (var n in TownNpc.All)
            {
                if (n == null) continue;
                var p = n.transform.position;
                Buffer.Add(new DetectCandidate(DetectKind.Npc, string.IsNullOrEmpty(n.Title) ? n.DisplayName : $"{n.Title} {n.DisplayName}", p.x, p.z, n));
            }
            Vector3 o = self != null ? self.transform.position : Vector3.zero;
            return DetectRules.Select(Buffer, o.x, o.z, GameSettings.DetectEnabled);
        }
    }
}
