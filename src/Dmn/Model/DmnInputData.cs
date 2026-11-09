namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>An input-data node.</summary>
public sealed record DmnInputData : DmnDrgElement
{
    /// <summary>Optional input variable.</summary>
    public DmnInformationItem? Variable { get; init; }
}
