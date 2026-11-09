namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>The semantic owner of a newly created DRD relationship.</summary>
public enum DmnRelationshipOwner
{
    /// <summary>The target DRG element owns the requirement.</summary>
    Target,

    /// <summary>The definitions element owns the association artifact.</summary>
    Definitions,
}
