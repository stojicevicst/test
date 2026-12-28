using System;

namespace GeoGame.Core
{
    public readonly struct MapTileId : IEquatable<MapTileId>
    {
        public MapTileId(int zoom, int x, int y)
        {
            Zoom = zoom;
            X = x;
            Y = y;
        }

        public int Zoom { get; }
        public int X { get; }
        public int Y { get; }

        public bool Equals(MapTileId other) =>
            Zoom == other.Zoom && X == other.X && Y == other.Y;

        public override bool Equals(object obj) =>
            obj is MapTileId other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Zoom, X, Y);

        public override string ToString() => $"{Zoom}/{X}/{Y}";
    }
}
