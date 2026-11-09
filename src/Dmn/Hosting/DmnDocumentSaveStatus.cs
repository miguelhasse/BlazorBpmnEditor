namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>The outcome of a conditional DMN document save.</summary>
public enum DmnDocumentSaveStatus
{
    /// <summary>The host saved the content and returned its new revision.</summary>
    Saved,

    /// <summary>The expected revision did not match, or create-only found a document.</summary>
    Conflict,

    /// <summary>An update expected a document that no longer exists.</summary>
    NotFound,

    /// <summary>The host does not allow the write.</summary>
    Forbidden,

    /// <summary>The document destination is temporarily unavailable.</summary>
    Unavailable,
}
