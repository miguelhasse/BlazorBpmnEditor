namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Whether a host-resolved import was safely read as the requested DMN model.</summary>
public enum DmnImportReadStatus
{
    /// <summary>The host did not resolve an imported document.</summary>
    Unresolved,

    /// <summary>The document was parsed and its model namespace matches the import.</summary>
    Read,

    /// <summary>The returned bytes are not safe, well-formed, supported XML.</summary>
    InvalidXml,

    /// <summary>The document uses an unsupported DMN or DMNDI version.</summary>
    UnsupportedVersion,

    /// <summary>The parsed definitions namespace differs from the requested namespace.</summary>
    NamespaceMismatch,
}
