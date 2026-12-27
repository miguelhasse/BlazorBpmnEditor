namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>Per-element ordered items consumed by a cursor that can be rewound.</summary>
/// <typeparam name="T">The item type.</typeparam>
internal sealed class ElementScript<T>
    where T : class
{
    private readonly Dictionary<string, List<T>> _items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _cursors = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    public void Add(string elementId, T item)
    {
        lock (_gate)
        {
            if (!_items.TryGetValue(elementId, out var list))
            {
                list = [];
                _items.Add(elementId, list);
            }

            list.Add(item);
        }
    }

    public T? Next(string elementId, bool repeatLast)
    {
        lock (_gate)
        {
            if (!_items.TryGetValue(elementId, out var list) || list.Count == 0)
            {
                return null;
            }

            var cursor = _cursors.GetValueOrDefault(elementId);
            if (cursor < list.Count)
            {
                _cursors[elementId] = cursor + 1;
                return list[cursor];
            }

            return repeatLast ? list[^1] : null;
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            _cursors.Clear();
        }
    }
}
