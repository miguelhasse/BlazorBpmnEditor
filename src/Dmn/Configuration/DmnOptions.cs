namespace Hasseware.AspNetCore.Components.Dmn.Configuration;

/// <summary>Host configuration shared by DMN editor compositions.</summary>
public sealed class DmnOptions
{
    /// <summary>Replaceable editor components.</summary>
    public DmnEditorComponentOptions Components { get; } = new();
}
