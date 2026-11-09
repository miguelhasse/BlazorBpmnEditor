namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Explicitly registered decision-binding profiles.</summary>
public sealed class BpmnDecisionBindingRegistry
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, IBpmnDecisionBindingAdapter> _adapters = new(StringComparer.Ordinal);

    /// <summary>A snapshot of registered adapters in registration order.</summary>
    public IReadOnlyList<IBpmnDecisionBindingAdapter> Adapters
    {
        get
        {
            lock (_gate) return Array.AsReadOnly(_adapters.Values.ToArray());
        }
    }

    /// <summary>Registers a built-in or host adapter; duplicate profile IDs are rejected.</summary>
    public BpmnDecisionBindingRegistry Register(IBpmnDecisionBindingAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        ArgumentException.ThrowIfNullOrWhiteSpace(adapter.ProfileId);
        lock (_gate)
        {
            if (_adapters.TryGetValue(adapter.ProfileId, out var existing))
            {
                if (ReferenceEquals(existing, adapter)) return this;
                throw new InvalidOperationException($"Decision profile '{adapter.ProfileId}' is already registered.");
            }

            _adapters.Add(adapter.ProfileId, adapter);
        }
        return this;
    }

    /// <summary>Finds an adapter without implicitly selecting a default profile.</summary>
    public IBpmnDecisionBindingAdapter? Find(string profileId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        lock (_gate) return _adapters.GetValueOrDefault(profileId);
    }
}
