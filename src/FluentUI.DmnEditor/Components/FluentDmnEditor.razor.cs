using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>
/// A Fluent UI DMN editor over a host-owned <see cref="DmnEditorSession"/>: a toolbar, a stencil,
/// the DRD canvas with in-place decision-logic drill-down, a property panel and a validation footer,
/// each replaceable through a slot.
/// </summary>
public sealed partial class FluentDmnEditor
{
    private string EditorClass => string.IsNullOrWhiteSpace(Class)
        ? "dmn-editor fluent-dmn-editor" : $"dmn-editor fluent-dmn-editor {Class}";

    /// <summary>The host-owned editing session.</summary>
    [Parameter, EditorRequired]
    public DmnEditorSession Session { get; set; } = default!;

    /// <summary>Removes every mutation surface; navigation and drill-down stay available.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Asks the host to choose a DMN file and replace the session's document.</summary>
    [Parameter]
    public EventCallback XmlImportRequested { get; set; }

    /// <summary>Receives the exported XML; enables the export command.</summary>
    [Parameter]
    public EventCallback<DmnExportResult> XmlExported { get; set; }

    /// <summary>Receives an element the user asked to open from the outline or validation summary.</summary>
    [Parameter]
    public EventCallback<DmnEditorSelection> NavigationRequested { get; set; }

    /// <summary>A host-owned validation report; when set, the editor shows it instead of validating itself.</summary>
    [Parameter]
    public DmnValidationReport? ValidationReport { get; set; }

    /// <summary>Asks the host to validate; when set, the editor does not validate itself.</summary>
    [Parameter]
    public EventCallback ValidationRequested { get; set; }

    /// <summary>Whether the editor's own report is refreshed on open and after every document change; on by default.</summary>
    [Parameter]
    public bool ValidateOnChange { get; set; } = true;

    /// <summary>Resolves imported models during built-in validation.</summary>
    [Parameter]
    public IDmnImportResolver? ImportResolver { get; set; }

    /// <summary>Checks expressions during built-in validation.</summary>
    [Parameter]
    public IDmnExpressionValidator? ExpressionValidator { get; set; }

    /// <summary>Schemas for built-in validation.</summary>
    [Parameter]
    public XmlSchemaSet? Schemas { get; set; }

    /// <summary>Receives each refused edit.</summary>
    [Parameter]
    public EventCallback<DmnEditResult> EditRejected { get; set; }

    /// <summary>Receives the document after each committed edit, undo, redo or reset.</summary>
    [Parameter]
    public EventCallback<DmnDocument> DocumentChanged { get; set; }

    /// <summary>Extra CSS classes for the editor root.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Inline style for the editor root.</summary>
    [Parameter]
    public string? Style { get; set; }

    /// <summary>Accessible name of the editor.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The theme name written to <c>data-dmn-theme</c>, such as <c>dark</c>.</summary>
    [Parameter]
    public string? Theme { get; set; }

    /// <summary>The contrast name written to <c>data-dmn-contrast</c>, such as <c>more</c>.</summary>
    [Parameter]
    public string? Contrast { get; set; }

    /// <summary>Whether dragging a stencil entry over the canvas highlights the drop region. On by default.</summary>
    [Parameter]
    public bool HighlightDropTarget { get; set; } = true;

    private bool? _highlightDropTarget;
    private bool EffectiveHighlightDropTarget => _highlightDropTarget ?? EditingOptions.HighlightDropTarget;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (parameters.TryGetValue<bool>(nameof(HighlightDropTarget), out var highlight))
        {
            _highlightDropTarget = highlight;
        }

        return base.SetParametersAsync(parameters);
    }

    /// <summary>Component-local placement and keyboard settings.</summary>
    [Parameter]
    public DmnEditingOptions EditingOptions { get; set; } = DmnEditingOptions.Default;

    /// <summary>Whether the default stencil is shown. Never shown read-only.</summary>
    [Parameter]
    public bool ShowStencil { get; set; } = true;

    /// <summary>Whether the property panel is shown.</summary>
    [Parameter]
    public bool ShowPanel { get; set; } = true;

    /// <summary>Whether the default validation summary is shown in the footer.</summary>
    [Parameter]
    public bool ShowValidation { get; set; } = true;

    /// <summary>Accessible name of the stencil region.</summary>
    [Parameter]
    public string? StencilLabel { get; set; }

    /// <summary>Accessible name of the property panel region.</summary>
    [Parameter]
    public string? PanelLabel { get; set; }

    /// <summary>Replaces <see cref="FluentDmnToolbar"/>.</summary>
    [Parameter]
    public RenderFragment? ToolbarContent { get; set; }

    /// <summary>Replaces <see cref="FluentDmnStencilPanel"/>.</summary>
    [Parameter]
    public RenderFragment? StencilContent { get; set; }

    /// <summary>Replaces <see cref="FluentDmnPropertyPanel"/>.</summary>
    [Parameter]
    public RenderFragment? PanelContent { get; set; }

    /// <summary>Replaces <see cref="FluentDmnValidationPanel"/> in the footer.</summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    /// <summary>Host dialogs rendered at the end of the editor.</summary>
    [Parameter]
    public RenderFragment? Dialogs { get; set; }

    /// <summary>Overlays rendered above the canvas.</summary>
    [Parameter]
    public RenderFragment? CanvasOverlays { get; set; }

    /// <summary>Attributes for the editor root.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}
