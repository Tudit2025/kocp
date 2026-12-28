using System;
using System.Collections.Generic;

namespace Kocp.Consumables
{
    /// <summary>One stock owner. Grid placement, partial pickup and successful-effect payment share this ledger.</summary>
    public sealed class ConsumableInventory
    {
        public sealed class Stack
        {
            public ConsumableDefinition Item { get; internal set; }
            public int Count { get; internal set; }
            public int X { get; internal set; }
            public int Y { get; internal set; }
        }
        readonly List<Stack> stacks = new List<Stack>();
        readonly System.Collections.ObjectModel.ReadOnlyCollection<Stack> view;
        bool committing;
        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<Stack> Stacks => view;
        public ConsumableInventory(int width = 6, int height = 5)
        {
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width));
            Width = width; Height = height; view = stacks.AsReadOnly();
        }
        public int Count(ConsumableDefinition item)
        { int n = 0; foreach (var s in stacks) if (s.Item == item) n += s.Count; return n; }
        public int Add(ConsumableDefinition item, int count)
        {
            if (!item || count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            item.Validate(); if (committing) return 0;
            int left = count;
            foreach (var s in stacks) if (s.Item == item)
            { int n = Math.Min(left, item.StackLimit - s.Count); s.Count += n; left -= n; }
            for (int y = 0; y <= Height - item.Height && left > 0; y++)
            for (int x = 0; x <= Width - item.Width && left > 0; x++)
            {
                bool free = true;
                foreach (var s in stacks)
                    if (x < s.X + s.Item.Width && x + item.Width > s.X && y < s.Y + s.Item.Height && y + item.Height > s.Y) { free = false; break; }
                if (!free) continue;
                int n = Math.Min(left, item.StackLimit);
                stacks.Add(new Stack { Item = item, Count = n, X = x, Y = y }); left -= n;
            }
            return count - left;
        }
        public int Remove(ConsumableDefinition item, int count)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
            if (committing) return 0;
            return RemoveCore(item, count);
        }
        int RemoveCore(ConsumableDefinition item, int count)
        {
            int left = count;
            for (int i = stacks.Count - 1; i >= 0 && left > 0; i--)
            {
                var s = stacks[i]; if (s.Item != item) continue;
                int n = Math.Min(s.Count, left); s.Count -= n; left -= n;
                if (s.Count == 0) stacks.RemoveAt(i);
            }
            return count - left;
        }
        public bool TryCommit(ConsumableDefinition item, Func<bool> apply)
        {
            if (apply == null) throw new ArgumentNullException(nameof(apply));
            if (committing || Count(item) == 0) return false;
            committing = true;
            try { if (!apply()) return false; RemoveCore(item, 1); return true; }
            finally { committing = false; }
        }
        public Stack[] Drain()
        {
            if (committing) throw new InvalidOperationException("Cannot drain stock during effect resolution.");
            var result = stacks.ToArray(); stacks.Clear(); return result;
        }
    
        public ConsumableStackReplica[] CaptureReplica()
        {
            var result = new ConsumableStackReplica[stacks.Count];
            for (int i = 0; i < result.Length; i++) result[i] = new ConsumableStackReplica {
                Id = stacks[i].Item.Id, Count = stacks[i].Count, X = stacks[i].X, Y = stacks[i].Y };
            return result;
        }
        public void ApplyReplica(ConsumableCatalog catalog, ConsumableStackReplica[] value)
        {
            if (committing || !catalog || value == null || value.Length > Width * Height) throw new ArgumentException("Invalid inventory replica.");
            var validated = new List<Stack>(); var occupied = new bool[Width, Height];
            foreach (var s in value)
            {
                var item = Array.Find(catalog.Items, x => x && x.Id == s.Id);
                if (!item || s.Count < 1 || s.Count > item.StackLimit || s.X < 0 || s.Y < 0 ||
                    s.X + item.Width > Width || s.Y + item.Height > Height) throw new ArgumentException("Invalid inventory stack.");
                for (int x = s.X; x < s.X + item.Width; x++) for (int y = s.Y; y < s.Y + item.Height; y++)
                { if (occupied[x, y]) throw new ArgumentException("Overlapping inventory stacks."); occupied[x, y] = true; }
                validated.Add(new Stack { Item = item, Count = s.Count, X = s.X, Y = s.Y });
            }
            stacks.Clear(); stacks.AddRange(validated);
        }
    
    }
}
