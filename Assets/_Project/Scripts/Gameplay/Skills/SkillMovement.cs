using System;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Skill-driven movement (순간이동 · 후방 돌진 · 밀쳐내기): how far a body may go along a line without crossing a wall,
    /// leaving the raid arena or a caller-set limit, and moving it there.
    /// </summary>
    public static class SkillMovement
    {
        private const float Skin = 0.3f, Step = 0.5f;

        /// <summary>Moves shorter than this are not worth a cast (nothing happens, no cooldown).</summary>
        public const float MinMove = 1f;

        /// <summary>
        /// The farthest distance ≤ <paramref name="wanted"/> the body can travel along <paramref name="direction"/>: stops in front
        /// of walls (any non-trigger collider that isn't a combatant or the floor), inside the raid arena, and at points
        /// <paramref name="allowed"/> accepts. Enemies are passed through.
        /// </summary>
        public static float ClearDistance(CharacterController body, Vector3 direction, float wanted, Func<Vector3, bool> allowed = null)
        {
            if (body == null || wanted <= 0f || direction.sqrMagnitude < 1e-6f) return 0f;
            direction.y = 0f;
            direction.Normalize();
            Vector3 origin = body.transform.position;
            float limit = wanted;

            float radius = Mathf.Max(0.05f, body.radius * 0.9f);
            Vector3 center = origin + body.center;
            float half = Mathf.Max(0f, body.height * 0.5f - radius - 0.1f); // lifted a little: the floor is not a wall
            Vector3 top = center + Vector3.up * half, bottom = center - Vector3.up * half + Vector3.up * 0.1f;
            foreach (var hit in Physics.CapsuleCastAll(top, bottom, radius, direction, wanted + Skin, ~0, QueryTriggerInteraction.Ignore))
            {
                var c = hit.collider;
                if (c == null || c == body || c.GetComponentInParent<Combatant>() != null) continue;
                if (hit.normal.y > 0.6f) continue; // ground
                limit = Mathf.Min(limit, Mathf.Max(0f, hit.distance - Skin));
            }

            while (limit > 0f)
            {
                Vector3 end = origin + direction * limit;
                if (RaidHazard.InsideArena(end) && (allowed == null || allowed(end))) break;
                limit -= Step;
            }
            return Mathf.Max(0f, limit);
        }

        /// <summary>Puts the body at <paramref name="position"/> at once (a CharacterController must be off to be moved).</summary>
        public static void Place(CharacterController body, Vector3 position)
        {
            if (body == null) return;
            bool was = body.enabled;
            body.enabled = false;
            body.transform.position = position;
            body.enabled = was;
        }
    }
}
