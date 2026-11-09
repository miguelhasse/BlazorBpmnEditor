namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A transient identity, distinct from an optional XML id.</summary>
/// <param name="Value">The transient value, never written to DMN XML.</param>
public readonly record struct DmnElementHandle(Guid Value)
{
    /// <summary>Creates a handle for a new or imported element.</summary>
    public static DmnElementHandle Create() => new(Guid.NewGuid());

    /// <inheritdoc />
    public override string ToString() => Value.ToString("N");
}
