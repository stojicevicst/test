using System.Collections.Generic;

namespace GeoGame.Core
{
    public sealed class Inventory
    {
        private readonly List<string> _items = new();

        public IReadOnlyList<string> Items => _items;
        public int Count => _items.Count;

        public void Add(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return;

            _items.Add(itemId);
        }
    }
}
