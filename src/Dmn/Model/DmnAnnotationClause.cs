namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A table annotation column; the schema does not define an XML id for it.</summary>
public sealed record DmnAnnotationClause : DmnNode
{
    /// <summary>Annotation column name.</summary>
    public string? Name { get; init; }
}
