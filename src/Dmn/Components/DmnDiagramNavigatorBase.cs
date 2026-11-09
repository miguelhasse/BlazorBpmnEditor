using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Microsoft.AspNetCore.Components;
using DiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic of the diagram navigator: switches the shown DRD and creates, renames and deletes
/// diagrams. A UI kit supplies the markup.
/// </summary>
/// <remarks>
/// Switching stays available in a read-only editor; creating, renaming and deleting do not. Deleting
/// asks for confirmation against the session state it was requested in, so a confirmation that
/// outlives an edit, undo or reset is refused.
/// </remarks>
public abstract class DmnDiagramNavigatorBase : DmnEditorComponentBase
{
    private DmnSessionGuard? _deleteGuard;
    private DmnElementHandle? _deleteTarget;

    /// <summary>Accessible name of the navigator; a localized default when not set.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The accessible name in force.</summary>
    protected string EffectiveAriaLabel =>
        string.IsNullOrWhiteSpace(AriaLabel) ? Text("DiagramNavigator.Label") : AriaLabel;

    /// <summary>The diagrams the user can choose between.</summary>
    protected IReadOnlyList<DmnDiagramChoice> Diagrams =>
    [
        .. AllDiagrams.Select((diagram, index) =>
            new DmnDiagramChoice(diagram.Handle, LabelOf(diagram, index), diagram.Handle == ActiveDiagram)),
    ];

    /// <summary>The shown diagram, or null when the document has none.</summary>
    protected DmnElementHandle? ActiveDiagram => Context.Projection?.DiagramHandle;

    /// <summary>The shown diagram's handle as option value text.</summary>
    protected string ActiveDiagramValue => ActiveDiagram?.ToString() ?? string.Empty;

    /// <summary>The editable properties of the shown diagram.</summary>
    protected IReadOnlyList<DmnPropertyField> Fields => ActiveModel is { } diagram
        ?
        [
            new DmnPropertyField($"{diagram.Handle}:Name", Text("Properties.Name"), diagram.Name,
                IsReadOnly ? null : value => new DmnDiagramSetNameCommand(diagram.Handle, value)),
            new DmnPropertyField($"{diagram.Handle}:Id", Text("Properties.Id"), diagram.Id,
                IsReadOnly ? null : value => new DmnDiagramAssignDiagramIdCommand(diagram.Handle, value ?? string.Empty), CanClear: false),
        ]
        : [];

    /// <summary>Whether a diagram can be created.</summary>
    protected bool CanCreate => !IsReadOnly;

    /// <summary>Whether the shown diagram can be deleted.</summary>
    protected bool CanDelete => !IsReadOnly && ActiveDiagram is not null;

    /// <summary>Whether a deletion is waiting for confirmation.</summary>
    protected bool IsDeletePending => _deleteTarget is not null && AllDiagrams.Any(diagram => diagram.Handle == _deleteTarget);

    /// <summary>The name of the diagram waiting to be deleted.</summary>
    protected string? PendingDeleteLabel => Diagrams.FirstOrDefault(choice => choice.Handle == _deleteTarget)?.Label;

    private IReadOnlyList<DiagramModel> AllDiagrams =>
        Context.IsSessionDisposed || State.Document.DiagramInterchange is not { } interchange || interchange.Diagrams.IsDefault
            ? []
            : interchange.Diagrams;

    private DiagramModel? ActiveModel => AllDiagrams.FirstOrDefault(diagram => diagram.Handle == ActiveDiagram);

    /// <summary>Shows the diagram whose handle text is given.</summary>
    /// <param name="value">The handle text; empty or unknown shows no particular diagram.</param>
    /// <returns>A task that completes once the selection has been applied.</returns>
    protected Task SelectAsync(string? value)
    {
        var target = AllDiagrams.FirstOrDefault(diagram => diagram.Handle.ToString() == value);
        CancelDelete();
        return Context.SelectDiagramAsync(target?.Handle);
    }

    /// <summary>Creates an empty diagram and shows it.</summary>
    /// <returns>A task that completes once the diagram is shown or the refusal reported.</returns>
    protected async Task CreateAsync()
    {
        if (!CanCreate) return;
        var diagram = new DiagramModel
        {
            Id = $"DMNDiagram_{Guid.NewGuid():N}",
            Name = Text("DiagramNavigator.NewName", AllDiagrams.Count + 1),
        };
        var result = await Context.ExecuteAsync(new DmnDiagramCreateCommand(diagram));
        if (result.IsSuccess) await Context.SelectDiagramAsync(diagram.Handle);
    }

    /// <summary>Applies a diagram property value against the state its draft began from.</summary>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value; null removes an optional value.</param>
    /// <param name="guard">The session state the draft began from.</param>
    /// <param name="isStale">Whether the field saw the editor change while the draft was open.</param>
    /// <returns>The edit outcome.</returns>
    protected Task<DmnEditResult> ApplyAsync(DmnPropertyField field, string? value, DmnSessionGuard? guard, bool isStale = false) =>
        Context.ApplyFieldAsync(field, value, guard, isStale);

    /// <summary>Records the outcome of an edit a field applied itself.</summary>
    /// <param name="result">The outcome.</param>
    /// <returns>A task that completes once a refusal has been reported.</returns>
    protected Task ReportAsync(DmnEditResult result) => Context.ReportAsync(result);

    /// <summary>Asks to delete the shown diagram; nothing changes until confirmed.</summary>
    protected void RequestDelete()
    {
        if (!CanDelete) return;
        _deleteTarget = ActiveDiagram;
        _deleteGuard = Session.CaptureGuard();
    }

    /// <summary>Deletes the diagram the user asked to delete, then shows the first remaining one.</summary>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    protected async Task ConfirmDeleteAsync()
    {
        if (_deleteTarget is not { } target || _deleteGuard is not { } guard) return;
        CancelDelete();
        if (IsReadOnly)
        {
            await Context.ReportAsync(DmnEditResult.Reject("DMN_READ_ONLY", Text("Editor.ReadOnly")));
            return;
        }

        var result = await Context.ExecuteAsync(new DmnDiagramDeleteCommand(target), guard);
        if (result.IsSuccess) await Context.SelectDiagramAsync(AllDiagrams.Count > 0 ? AllDiagrams[0].Handle : null);
    }

    /// <summary>Abandons a pending deletion.</summary>
    protected void CancelDelete()
    {
        _deleteTarget = null;
        _deleteGuard = null;
    }

    private string LabelOf(DiagramModel diagram, int index) =>
        !string.IsNullOrWhiteSpace(diagram.Name) ? diagram.Name
        : !string.IsNullOrWhiteSpace(diagram.Id) ? diagram.Id
        : Text("DiagramNavigator.NewName", index + 1);
}
