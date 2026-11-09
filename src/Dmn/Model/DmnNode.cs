namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A source-addressable node, including nodes without an XML id.</summary>
public abstract record DmnNode
{
    /// <summary>Stable identity for the lifetime of an immutable document and its revisions.</summary>
    public DmnElementHandle Handle { get; init; } = DmnElementHandle.Create();

    // Prevent detached or re-keyed source nodes from silently losing preserved XML.
    internal object? SourceIdentity { get; init; }

    internal DmnElementHandle? SourceHandle { get; init; }
}
