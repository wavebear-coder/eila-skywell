using System;

namespace ProjectJ.Core.Spatial
{
    /// <summary>Screen-relative facing. South = toward the camera (down on screen). Clockwise order.</summary>
    public enum Direction8
    {
        South = 0,
        SouthWest = 1,
        West = 2,
        NorthWest = 3,
        North = 4,
        NorthEast = 5,
        East = 6,
        SouthEast = 7,
    }

    public static class Direction8Util
    {
        /// <summary>Number of distinct sprite rows needed (S, SW, W, NW, N). East-side reuses west rows flipped.</summary>
        public const int SpriteRowCount = 5;

        /// <summary>
        /// Converts a facing vector expressed in camera space (x = screen right, z = screen up/away from camera)
        /// into one of 8 directions.
        /// </summary>
        public static Direction8 FromCameraSpace(float x, float z)
        {
            if (Math.Abs(x) < 1e-5f && Math.Abs(z) < 1e-5f) return Direction8.South;

            // Angle measured clockwise from South (0, -1) ... toward West (-1, 0).
            double angle = Math.Atan2(-x, -z) * (180.0 / Math.PI); // South = 0, West = +90
            if (angle < 0) angle += 360.0;
            int index = (int)Math.Round(angle / 45.0) % 8;
            return (Direction8)index;
        }

        /// <summary>Sprite row (0..4) and whether to mirror horizontally. Rows: S, SW, W, NW, N.</summary>
        public static (int row, bool flipX) ToSpriteRow(Direction8 direction)
        {
            int d = (int)direction;
            return d <= 4 ? (d, false) : (8 - d, true);
        }
    }
}
