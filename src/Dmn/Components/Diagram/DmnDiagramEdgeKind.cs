namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Standard DRD relationship notations.</summary>
public enum DmnDiagramEdgeKind
{
    /// <summary>An unknown or unsupported relationship.</summary>
    Unknown,
    /// <summary>An information requirement.</summary>
    InformationRequirement,
    /// <summary>A knowledge requirement.</summary>
    KnowledgeRequirement,
    /// <summary>An authority requirement.</summary>
    AuthorityRequirement,
    /// <summary>An association artifact.</summary>
    Association,
}
