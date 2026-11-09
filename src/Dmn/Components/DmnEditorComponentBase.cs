using Hasseware.AspNetCore.Components.Dmn.Resources;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic-only base of every part that belongs to a DMN editor: it requires the editor's session,
/// state, context and canvas surface, and supplies the localizer and shared presentation parameters.
/// </summary>
/// <remarks>
/// A UI kit derives from the specific base, such as <see cref="DmnToolbarBase"/> or
/// <see cref="DmnStencilPanelBase"/>, and supplies markup only. Rendered outside a
/// <see cref="DmnEditorScope"/> the part throws rather than silently doing nothing.
/// </remarks>
public abstract class DmnEditorComponentBase : ComponentBase
{
    [CascadingParameter]
    private DmnEditorSession? CascadedSession { get; set; }

    [CascadingParameter]
    private DmnEditorState? CascadedState { get; set; }

    [CascadingParameter]
    private DmnEditorContext? CascadedContext { get; set; }

    [CascadingParameter]
    private DmnCanvasSurface? CascadedSurface { get; set; }

    /// <summary>Extra CSS classes for the component's root element.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>Attributes the component does not declare, for the root element.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>The localizer for the shared DMN strings.</summary>
    [Inject]
    protected IStringLocalizer<DmnStrings> L { get; set; } = default!;

    /// <summary>The editor's session.</summary>
    protected DmnEditorSession Session => CascadedSession ?? throw MissingParent();

    /// <summary>The editor's current immutable state.</summary>
    protected DmnEditorState State => CascadedState ?? throw MissingParent();

    /// <summary>The editor's commands, host callbacks and read models.</summary>
    protected DmnEditorContext Context => CascadedContext ?? throw MissingParent();

    /// <summary>The canvas viewport.</summary>
    protected DmnCanvasSurface Surface => CascadedSurface ?? throw MissingParent();

    /// <summary>Whether edits are disabled.</summary>
    protected bool IsReadOnly => Context.IsReadOnly;

    /// <summary>The name used in the error raised when the required parent is absent.</summary>
    protected virtual string ComponentName => GetType().Name;

    /// <summary>Verifies the component is inside an editor before any derived logic runs.</summary>
    /// <exception cref="InvalidOperationException">There is no <see cref="DmnEditorScope"/> above the component.</exception>
    protected override void OnParametersSet()
    {
        if (CascadedSession is null || CascadedState is null || CascadedContext is null || CascadedSurface is null)
        {
            throw MissingParent();
        }
    }

    /// <summary>Joins the optional <see cref="Class"/> onto a component's own classes.</summary>
    /// <param name="own">The component's own classes.</param>
    /// <returns>The combined class string.</returns>
    protected string CssClass(string own) => string.IsNullOrWhiteSpace(Class) ? own : $"{own} {Class}";

    /// <summary>The localized string for a key.</summary>
    /// <param name="key">The resource key.</param>
    /// <returns>The localized text.</returns>
    protected string Text(string key) => L[key];

    /// <summary>The localized, formatted string for a key.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The format arguments.</param>
    /// <returns>The localized text.</returns>
    protected string Text(string key, params object[] arguments) => L[key, arguments];

    /// <summary>The localized string for a key, or <paramref name="fallback"/> when there is none.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="fallback">The text to use when the key is not defined.</param>
    /// <returns>The localized text.</returns>
    protected string TextOr(string key, string fallback)
    {
        var value = L[key];
        return value.ResourceNotFound ? fallback : value.Value;
    }

    /// <summary>The localized name of an element kind, such as <c>Decision</c>.</summary>
    /// <param name="kind">The diagram shape kind.</param>
    /// <returns>The localized name.</returns>
    protected string KindLabel(DmnDiagramShapeKind kind) => Text($"Diagram.{kind}");

    private InvalidOperationException MissingParent() => new(
        $"{ComponentName} must be rendered inside a DmnEditorScope (or a DmnEditor).");
}
