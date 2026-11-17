using System;

namespace ProjectJ.Core.Spatial
{
    /// <summary>Ground-plane (XZ) helpers used by skill hit tests.</summary>
    public static class Geometry2D
    {
        /// <summary>Shortest distance from point P to segment AB on the XZ plane.</summary>
        public static float DistancePointToSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            float abx = bx - ax, abz = bz - az;
            float lengthSq = abx * abx + abz * abz;
            float t = lengthSq <= 1e-8f ? 0f : ((px - ax) * abx + (pz - az) * abz) / lengthSq;
            t = Math.Max(0f, Math.Min(1f, t));
            float cx = ax + abx * t - px, cz = az + abz * t - pz;
            return (float)Math.Sqrt(cx * cx + cz * cz);
        }
    }
}
