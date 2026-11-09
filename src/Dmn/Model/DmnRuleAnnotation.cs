namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A table-rule annotation entry, which has no schema-defined XML id.</summary>
public sealed record DmnRuleAnnotation : DmnNode
{
    /// <summary>Optional annotation text.</summary>
    public string? Text { get; init; }
}
