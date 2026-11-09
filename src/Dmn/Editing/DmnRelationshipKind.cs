namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>A DMN decision-requirements relationship or association.</summary>
public enum DmnRelationshipKind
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
