namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>The outcome of resolving one external DMN import.</summary>
public enum DmnImportResolutionStatus
{
    /// <summary>No resolver was configured; the import remains unresolved.</summary>
    NotConfigured,

    /// <summary>One matching imported document was returned.</summary>
    Found,

    /// <summary>No matching document exists.</summary>
    NotFound,

    /// <summary>More than one document matches the supplied identifiers.</summary>
    Ambiguous,

    /// <summary>The host does not allow access to the matching document.</summary>
    Forbidden,

    /// <summary>The host cannot currently resolve the import.</summary>
    Unavailable,

    /// <summary>The resolver does not support this import type.</summary>
    Unsupported,
}
