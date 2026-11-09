using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Host context cascaded to the optional decision controls.</summary>
/// <param name="SourceRevision">Opaque BPMN source revision, if the host tracks one.</param>
/// <param name="CatalogRevision">Opaque catalog revision, if the host tracks one.</param>
/// <param name="Catalog">Optional catalog for this editor.</param>
/// <param name="Resolver">Optional resolver for this editor.</param>
/// <param name="Navigator">Optional navigator for this editor.</param>
/// <param name="BindingEditor">Optional profile-specific editor supplied by the host.</param>
public sealed record BpmnDecisionIntegrationContext(
    string? SourceRevision,
    string? CatalogRevision,
    IBpmnDecisionCatalog? Catalog,
    IBpmnDecisionResolver? Resolver,
    IBpmnDecisionNavigator? Navigator,
    RenderFragment<BpmnDecisionDraftEditorContext>? BindingEditor);

/// <summary>A selected source decision and editable, profile-specific binding draft.</summary>
/// <param name="Decision">The source decision selected in the catalog, or null when editing a manual binding.</param>
/// <param name="Binding">The original or updated typed binding, without implicit defaults.</param>
/// <param name="BindingChanged">Submits a replacement draft for the same profile.</param>
public sealed record BpmnDecisionDraftEditorContext(
    BpmnDecisionReference? Decision,
    BpmnDecisionBinding Binding,
    EventCallback<BpmnDecisionBinding> BindingChanged);
