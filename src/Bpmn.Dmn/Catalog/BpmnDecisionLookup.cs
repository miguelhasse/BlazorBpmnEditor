namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Identifies a decision to resolve through a host catalog.</summary>
/// <param name="ProfileId">The selected runtime profile.</param>
/// <param name="DecisionId">A decision ID, not a document name or deployment version.</param>
/// <param name="DocumentId">Optional opaque source-document restriction.</param>
/// <param name="ModelNamespace">Optional source namespace restriction.</param>
/// <param name="Binding">Optional original engine binding; a host can examine its policy and expressions.</param>
public sealed record BpmnDecisionLookup(
    string ProfileId,
    string DecisionId,
    string? DocumentId = null,
    string? ModelNamespace = null,
    BpmnDecisionBinding? Binding = null);

/// <summary>Filters a host's authorized decision catalog.</summary>
/// <param name="SearchText">Optional human-facing search text.</param>
/// <param name="DocumentId">Optional opaque source-document restriction.</param>
/// <param name="ModelNamespace">Optional source namespace restriction.</param>
public sealed record BpmnDecisionCatalogQuery(
    string? SearchText = null,
    string? DocumentId = null,
    string? ModelNamespace = null);
