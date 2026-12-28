using System;

namespace GeoGame.Core
{
    public static class WebMercator
    {
        public const int MinZoom = 0;
        public const int MaxZoom = 22;
        private const double MaxLatitude = 85.05112878;
        private const double DegToRad = Math.PI / 180.0;
        private const double RadToDeg = 180.0 / Math.PI;

        public static MapTileId ToTile(GeoCoordinate coordinate, int zoom)
        {
            int n = TileCount(zoom);
            double lat = Math.Clamp(coordinate.Latitude, -MaxLatitude, MaxLatitude);
            double lon = WrapLongitude(coordinate.Longitude);
            double latRad = lat * DegToRad;

            int x = (int)Math.Floor((lon + 180.0) / 360.0 * n);
            double mercN = Math.Log(Math.Tan(latRad) + (1.0 / Math.Cos(latRad)));
            int y = (int)Math.Floor((1.0 - mercN / Math.PI) / 2.0 * n);

            x = WrapIndex(x, n);
            y = Math.Clamp(y, 0, n - 1);
            return new MapTileId(zoom, x, y);
        }

        public static GeoCoordinate TileNorthWest(MapTileId tile)
        {
            return TileCorner(tile.Zoom, tile.X, tile.Y);
        }

        public static GeoCoordinate TileSouthEast(MapTileId tile)
        {
            return TileCorner(tile.Zoom, tile.X + 1, tile.Y + 1);
        }

        public static bool Contains(MapTileId tile, GeoCoordinate point)
        {
            return ToTile(point, tile.Zoom).Equals(tile);
        }

        public static int WrapIndex(int index, int tileCount)
        {
            int wrapped = index % tileCount;
            return wrapped < 0 ? wrapped + tileCount : wrapped;
        }

        public static int ChebyshevDistance(MapTileId a, MapTileId b)
        {
            if (a.Zoom != b.Zoom)
                return int.MaxValue;

            int n = TileCount(a.Zoom);
            int dx = Math.Abs(a.X - b.X);
            dx = Math.Min(dx, n - dx);
            int dy = Math.Abs(a.Y - b.Y);
            return Math.Max(dx, dy);
        }

        public static int TileCount(int zoom)
        {
            if (zoom < MinZoom || zoom > MaxZoom)
                throw new ArgumentOutOfRangeException(nameof(zoom), zoom, "Zoom must be 0-22.");
            return 1 << zoom;
        }

        private static GeoCoordinate TileCorner(int zoom, int x, int y)
        {
            int n = TileCount(zoom);
            double lon = x / (double)n * 360.0 - 180.0;
            double latRad = Math.Atan(Math.Sinh(Math.PI * (1.0 - 2.0 * y / (double)n)));
            return new GeoCoordinate(latRad * RadToDeg, lon);
        }

        private static double WrapLongitude(double longitude)
        {
            while (longitude < -180.0)
                longitude += 360.0;
            while (longitude >= 180.0)
                longitude -= 360.0;
            return longitude;
        }
    }
}
