namespace Hasseware.AspNetCore.Components.Dmn.Model.Di;

/// <summary>A shape or edge in a particular DMNDI diagram.</summary>
public abstract record DmnDiagramElement : DmnNode
{
    /// <summary>Optional DI element id.</summary>
    public string? Id { get; init; }

    /// <summary>QName of the represented semantic element.</summary>
    public DmnQualifiedName? DmnElementRef { get; init; }

    /// <summary>Optional shared style id reference.</summary>
    public string? SharedStyle { get; init; }

    /// <summary>Optional diagram label.</summary>
    public DmnDiagramLabel? Label { get; init; }
}
