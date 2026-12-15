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
        /// <summary>Shown when the area is tapped on the world map (e.g. which monsters live there). Null = not tappable.</summary>
        public readonly string Detail;
        /// <summary>A zone's name label (world layout): wins a label overlap over region and spot names.</summary>
        public readonly bool IsZoneName;

        public MapArea(string name, Vector3 center, float radius, float innerRadius, Color color, bool safe, string detail = null, bool isZoneName = false)
        {
            IsZoneName = isZoneName;
            Detail = detail;
            Name = name;
            Center = center;
            Radius = radius;
            InnerRadius = innerRadius;
            Color = color;
            Safe = safe;
        }
    }
}
