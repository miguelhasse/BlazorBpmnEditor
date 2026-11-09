namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>A variable or other information item.</summary>
public sealed record DmnInformationItem : DmnNamedElement
{
    /// <summary>Type reference as written; the DMN schema permits arbitrary strings here.</summary>
    public string? TypeRef { get; init; }
}
