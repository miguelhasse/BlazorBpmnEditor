using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>
/// Supplies a host BPMN revision and optional custom profile editor to decision controls.
/// Place this scope and the BPMN composition in the same interactive render boundary.
/// </summary>
public sealed partial class BpmnDecisionIntegrationScope
{
    private BpmnDecisionIntegrationContext _context = new(null, null, null, null, null, null);

    /// <summary>The host's opaque revision for the BPMN document, not a DMN deployment version.</summary>
    [Parameter]
    public string? SourceRevision { get; set; }

    /// <summary>An opaque catalog revision; changing it invalidates outstanding decision work.</summary>
    [Parameter]
    public string? CatalogRevision { get; set; }

    /// <summary>Optional catalog for this editor, overriding the service registration.</summary>
    [Parameter]
    public IBpmnDecisionCatalog? Catalog { get; set; }

    /// <summary>Optional resolver for this editor, overriding the service registration.</summary>
    [Parameter]
    public IBpmnDecisionResolver? Resolver { get; set; }

    /// <summary>Optional navigator for this editor, overriding the service registration.</summary>
    [Parameter]
    public IBpmnDecisionNavigator? Navigator { get; set; }

    /// <summary>
    /// Optional editor for a profile-specific typed draft. When supplied it replaces the built-in
    /// profile fields; it must return a binding for the same profile.
    /// </summary>
    [Parameter]
    public RenderFragment<BpmnDecisionDraftEditorContext>? BindingEditor { get; set; }

    /// <summary>The editor composition receiving this context.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet() =>
        _context = new(SourceRevision, CatalogRevision, Catalog, Resolver, Navigator, BindingEditor);
}
