using GeoGame.Core;
using NUnit.Framework;

namespace GeoGame.Core.Tests
{
    public class WebMercatorTests
    {
        private static readonly GeoCoordinate SanFrancisco = new(37.774929, -122.419416);

        [Test]
        public void ToTile_ZoomZero_IsSingleWorldTile()
        {
            MapTileId tile = WebMercator.ToTile(SanFrancisco, 0);
            Assert.AreEqual(0, tile.Zoom);
            Assert.AreEqual(0, tile.X);
            Assert.AreEqual(0, tile.Y);
        }

        [Test]
        public void Contains_SanFranciscoZoom17_IsInsideOwnTile()
        {
            MapTileId tile = WebMercator.ToTile(SanFrancisco, 17);
            Assert.AreEqual(17, tile.Zoom);
            Assert.IsTrue(WebMercator.Contains(tile, SanFrancisco));
        }

        [Test]
        public void TileBounds_SanFranciscoZoom17_SurroundThePoint()
        {
            MapTileId tile = WebMercator.ToTile(SanFrancisco, 17);
            GeoCoordinate nw = WebMercator.TileNorthWest(tile);
            GeoCoordinate se = WebMercator.TileSouthEast(tile);

            Assert.Greater(nw.Latitude, SanFrancisco.Latitude);
            Assert.Less(se.Latitude, SanFrancisco.Latitude);
            Assert.Less(nw.Longitude, SanFrancisco.Longitude);
            Assert.Greater(se.Longitude, SanFrancisco.Longitude);
        }

        [Test]
        public void NeighborEast_IsOneTileAway()
        {
            MapTileId origin = WebMercator.ToTile(SanFrancisco, 16);
            GeoCoordinate east = GeoProjection.OffsetMeters(SanFrancisco, 400.0, 0.0);
            MapTileId eastTile = WebMercator.ToTile(east, 16);

            int distance = WebMercator.ChebyshevDistance(origin, eastTile);
            Assert.GreaterOrEqual(distance, 0);
            Assert.LessOrEqual(distance, 2);
        }

        [Test]
        public void ChebyshevDistance_SameTile_IsZero()
        {
            MapTileId tile = WebMercator.ToTile(SanFrancisco, 15);
            Assert.AreEqual(0, WebMercator.ChebyshevDistance(tile, tile));
        }

        [Test]
        public void TileCount_Zoom17_Is131072()
        {
            Assert.AreEqual(131072, WebMercator.TileCount(17));
        }
    }
}
