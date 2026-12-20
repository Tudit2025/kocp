using System;
using System.Collections.Generic;

namespace Kocp.Health
{
    internal sealed class DeferredDamageQueue
    {
        sealed class Entry
        {
            internal double End, Rate, Remaining;
            internal int Source;
        }
        readonly List<Entry> entries = new List<Entry>();
        internal float Pending
        {
            get { double value = 0; foreach (var entry in entries) value += entry.Remaining; return (float)Math.Min(float.MaxValue, value); }
        }
        internal void Add(float amount, double now, float window, int source)
        {
            if (amount <= 0) return;
            entries.Add(new Entry { End = now + window, Rate = amount / (double)window, Remaining = amount, Source = source });
        }
        internal double LimitStep(double now, double step)
        {
            foreach (var entry in entries) if (entry.End > now + 1e-9) step = Math.Min(step, entry.End - now);
            return step;
        }
        internal float Take(double from, double to, out int source)
        {
            double total = 0, largest = -1; source = 0;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var entry = entries[i];
                double amount = Math.Min(entry.Remaining, entry.Rate * Math.Max(0, Math.Min(to, entry.End) - from));
                if (to >= entry.End - 1e-9) amount = entry.Remaining;
                entry.Remaining = Math.Max(0, entry.Remaining - amount); total += amount;
                if (amount > largest) { largest = amount; source = entry.Source; }
                if (entry.Remaining <= 1e-9) entries.RemoveAt(i);
            }
            return (float)total;
        }
        internal void Clear() => entries.Clear();
    }
}
