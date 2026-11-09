namespace Hasseware.AspNetCore.Components.Dmn.Configuration;

/// <summary>Composition-local defaults, independent of registration order and session ownership.</summary>
public sealed class DmnKitDefaults
{
    /// <summary>The components supplied by the enclosing UI kit.</summary>
    public DmnEditorComponentOptions Components { get; } = new();
}
