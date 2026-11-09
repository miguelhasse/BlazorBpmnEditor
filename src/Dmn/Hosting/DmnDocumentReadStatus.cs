namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>The outcome of reading a host-managed DMN document.</summary>
public enum DmnDocumentReadStatus
{
    /// <summary>The document and its revision were returned.</summary>
    Found,

    /// <summary>No document exists for the supplied identity.</summary>
    NotFound,

    /// <summary>The host does not allow access to the document.</summary>
    Forbidden,

    /// <summary>The document source is temporarily unavailable.</summary>
    Unavailable,
}
