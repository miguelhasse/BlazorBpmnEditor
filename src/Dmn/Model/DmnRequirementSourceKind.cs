namespace Hasseware.AspNetCore.Components.Dmn.Model;

/// <summary>The referenced source of a requirement.</summary>
public enum DmnRequirementSourceKind
{
    /// <summary>A required decision.</summary>
    Decision,
    /// <summary>Required input data.</summary>
    Input,
    /// <summary>Required business knowledge.</summary>
    Knowledge,
    /// <summary>A required authority.</summary>
    Authority,
}
