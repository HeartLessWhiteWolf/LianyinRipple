namespace Ripple;

// Thread-safe LRU for decoded artwork, dominant colors and waveform peaks.
internal sealed class RecentCache<T>(int capacity)
{
    private readonly Dictionary<string, LinkedListNode<(string Key, T Value)>> entries = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<(string Key, T Value)> order = new();
    public int Count
    {
        get
        {
            lock (order)
                return entries.Count;
        }
    }
    public bool TryGetValue(string key, out T value)
    {
        lock (order)
        {
            if (!entries.TryGetValue(key, out var node))
            {
                value = default!;
                return false;
            }
            order.Remove(node);
            order.AddFirst(node);
            value = node.Value.Value;
            return true;
        }
    }
    public void Remove(string key)
    {
        lock (order)
            if (entries.Remove(key, out var node))
                order.Remove(node);
    }
    public T this[string key]
    {
        set
        {
            lock (order)
            {
                Remove(key);
                entries[key] = order.AddFirst((key, value));
                if (entries.Count > capacity)
                    Remove(order.Last!.Value.Key);
            }
        }
    }
}
