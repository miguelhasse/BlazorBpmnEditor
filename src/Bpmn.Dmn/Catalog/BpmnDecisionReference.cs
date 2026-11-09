namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>A host-owned source decision and its authoring revision.</summary>
/// <remarks>
/// The opaque document ID, model namespace and decision ID are separate identities. The authoring
/// revision is not an engine deployment version and is never written to the BPMN binding.
/// </remarks>
public sealed record BpmnDecisionReference
{
    /// <summary>Creates a source decision reference.</summary>
    public BpmnDecisionReference(
        string documentId,
        string modelNamespace,
        string decisionId,
        string? displayName = null,
        string? authoringRevision = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelNamespace);
        ArgumentException.ThrowIfNullOrWhiteSpace(decisionId);
        DocumentId = documentId;
        ModelNamespace = modelNamespace;
        DecisionId = decisionId;
        DisplayName = displayName;
        AuthoringRevision = authoringRevision;
    }

    /// <summary>Opaque host document identity; not assumed to be a path or URL.</summary>
    public string DocumentId { get; }

    /// <summary>The DMN definitions namespace.</summary>
    public string ModelNamespace { get; }

    /// <summary>The decision's technical ID inside the definitions.</summary>
    public string DecisionId { get; }

    /// <summary>The optional, non-unique display name.</summary>
    public string? DisplayName { get; }

    /// <summary>An opaque host revision for the source document.</summary>
    public string? AuthoringRevision { get; }
}
