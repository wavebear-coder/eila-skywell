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

        /// <summary>Even-odd point-in-polygon test on the XZ plane. Vertices as parallel x/z arrays.</summary>
        public static bool PointInPolygon(float px, float pz, float[] xs, float[] zs, int count)
        {
            if (xs == null || zs == null || count < 3) return false;
            bool inside = false;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                if ((zs[i] > pz) != (zs[j] > pz) &&
                    px < (xs[j] - xs[i]) * (pz - zs[i]) / (zs[j] - zs[i]) + xs[i])
                    inside = !inside;
            }
            return inside;
        }
    }
}
