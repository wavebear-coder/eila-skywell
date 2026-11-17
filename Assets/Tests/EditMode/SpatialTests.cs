using NUnit.Framework;
using ProjectJ.Core.Spatial;

namespace ProjectJ.Tests.EditMode
{
    public class SpatialTests
    {
        [TestCase(0f, -1f, Direction8.South)]
        [TestCase(-1f, -1f, Direction8.SouthWest)]
        [TestCase(-1f, 0f, Direction8.West)]
        [TestCase(-1f, 1f, Direction8.NorthWest)]
        [TestCase(0f, 1f, Direction8.North)]
        [TestCase(1f, 1f, Direction8.NorthEast)]
        [TestCase(1f, 0f, Direction8.East)]
        [TestCase(1f, -1f, Direction8.SouthEast)]
        [TestCase(0f, 0f, Direction8.South)]
        [TestCase(-0.3f, -1f, Direction8.South)] // within ±22.5° of South
        public void FromCameraSpace_MapsToNearestDirection(float x, float z, Direction8 expected)
        {
            Assert.AreEqual(expected, Direction8Util.FromCameraSpace(x, z));
        }

        [TestCase(Direction8.South, 0, false)]
        [TestCase(Direction8.West, 2, false)]
        [TestCase(Direction8.North, 4, false)]
        [TestCase(Direction8.NorthEast, 3, true)]
        [TestCase(Direction8.East, 2, true)]
        [TestCase(Direction8.SouthEast, 1, true)]
        public void ToSpriteRow_EastSideMirrorsWestRows(Direction8 dir, int row, bool flip)
        {
            var (r, f) = Direction8Util.ToSpriteRow(dir);
            Assert.AreEqual(row, r);
            Assert.AreEqual(flip, f);
        }

        [Test]
        public void PointToSegment_Perpendicular()
        {
            Assert.AreEqual(2f, Geometry2D.DistancePointToSegment(5f, 2f, 0f, 0f, 10f, 0f), 1e-5f);
        }

        [Test]
        public void PointToSegment_BeyondEnd_UsesEndpoint()
        {
            Assert.AreEqual(5f, Geometry2D.DistancePointToSegment(13f, 4f, 0f, 0f, 10f, 0f), 1e-5f);
        }

        [Test]
        public void PointToSegment_DegenerateSegment()
        {
            Assert.AreEqual(5f, Geometry2D.DistancePointToSegment(3f, 4f, 0f, 0f, 0f, 0f), 1e-5f);
        }
    }
}
