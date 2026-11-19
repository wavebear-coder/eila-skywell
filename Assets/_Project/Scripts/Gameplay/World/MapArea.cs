using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>A labelled circle (or ring when <see cref="InnerRadius"/> &gt; 0) drawn on the map.</summary>
    public readonly struct MapArea
    {
        public readonly string Name;
        public readonly Vector3 Center;
        public readonly float Radius, InnerRadius;
        public readonly Color Color;
        public readonly bool Safe;

        public MapArea(string name, Vector3 center, float radius, float innerRadius, Color color, bool safe)
        {
            Name = name;
            Center = center;
            Radius = radius;
            InnerRadius = innerRadius;
            Color = color;
            Safe = safe;
        }
    }
}
