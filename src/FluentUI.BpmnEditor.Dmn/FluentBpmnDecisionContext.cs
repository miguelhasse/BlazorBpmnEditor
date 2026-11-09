using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Per-editor host services and revisions for decision selection and navigation.</summary>
/// <remarks>
/// Cascade an immutable instance around one editor. Replace it when either opaque revision changes.
/// Increment <see cref="CatalogRevision"/> for changes to authorization, catalog contents or host
/// draft-editor behavior not otherwise represented by a BPMN document change. The profile adapter
/// comes from the editor session's effective BPMN options, not this context.
/// </remarks>
public sealed record FluentBpmnDecisionContext
{
    /// <summary>Authorized host catalog; required for searching.</summary>
    public IBpmnDecisionCatalog? Catalog { get; init; }

    /// <summary>Authorized host resolver; required for searching and navigation.</summary>
    public IBpmnDecisionResolver? Resolver { get; init; }

    /// <summary>Host-owned navigation callback; required only for opening a decision.</summary>
    public IBpmnDecisionNavigator? Navigator { get; init; }

    /// <summary>Opaque revision of the host's BPMN source, separate from a decision revision.</summary>
    public string? BpmnRevision { get; init; }

    /// <summary>Opaque revision of catalog authorization, contents, or other host-side context.</summary>
    public string? CatalogRevision { get; init; }

    /// <summary>
    /// Optional editor for a typed binding, overriding the native fields of built-in profiles.
    /// The fragment must report changes through <see cref="FluentBpmnDecisionDraftContext.OnChanged"/>.
    /// </summary>
    public RenderFragment<FluentBpmnDecisionDraftContext>? CustomDraftEditor { get; init; }
}
