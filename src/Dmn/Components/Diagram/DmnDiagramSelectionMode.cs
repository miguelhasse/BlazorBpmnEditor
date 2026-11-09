namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>How the owner may apply a selection request.</summary>
public enum DmnDiagramSelectionMode
{
    /// <summary>Replace the current selection.</summary>
    Replace,
    /// <summary>Toggle the target in the current selection.</summary>
    Toggle,
    /// <summary>Extend the current selection.</summary>
    Extend,
}
