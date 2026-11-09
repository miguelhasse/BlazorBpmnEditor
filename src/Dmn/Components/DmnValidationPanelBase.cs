using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// The logic of the validation summary shown in the editor footer; a UI kit supplies the markup.
/// </summary>
/// <remarks>
/// It shows the host-supplied report, or the editor's own structural report, and says when that
/// report describes an earlier revision. Opening a finding selects the element it names.
/// </remarks>
public abstract class DmnValidationPanelBase : DmnEditorComponentBase
{
    /// <summary>Accessible name of the panel; a localized default when not set.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Whether individual checks are listed. Hidden by default; incomplete checks are always summarized.</summary>
    [Parameter]
    public bool ShowChecks { get; set; }

    /// <summary>The accessible name in force.</summary>
    protected string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? Text("Validation.AriaLabel") : AriaLabel;

    /// <summary>The report in force, or null before the first validation.</summary>
    protected DmnValidationReport? Report => Context.ValidationReport;

    /// <summary>Whether the report describes an earlier revision.</summary>
    protected bool IsStale => Context.IsValidationStale;

    /// <summary>The number of errors in the report.</summary>
    protected int ErrorCount => Report?.Diagnostics.Count(item => item.Severity == DmnDiagnosticSeverity.Error) ?? 0;

    /// <summary>The number of warnings in the report.</summary>
    protected int WarningCount => Report?.Diagnostics.Count(item => item.Severity == DmnDiagnosticSeverity.Warning) ?? 0;

    /// <summary>Notices about the projected diagram, such as missing geometry.</summary>
    protected IReadOnlyList<DmnDiagramProjectionDiagnostic> ProjectionDiagnostics => Context.Projection switch
    {
        { DiagramHandle: not null } projection => projection.Diagnostics
            .RemoveAll(static diagnostic => diagnostic.Code == DmnDiagramProjectionDiagnosticCode.UnplacedElement),
        { } projection => projection.Diagnostics,
        _ => [],
    };

    /// <summary>The CSS modifier for a finding.</summary>
    /// <param name="diagnostic">The finding.</param>
    /// <returns>The severity modifier.</returns>
    protected static string SeverityModifier(DmnDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return diagnostic.Severity switch
        {
            DmnDiagnosticSeverity.Error => "error",
            DmnDiagnosticSeverity.Warning => "warning",
            _ => "info",
        };
    }

    /// <summary>The localized status of a check.</summary>
    /// <param name="check">The check.</param>
    /// <returns>The localized text.</returns>
    protected string CheckStatus(DmnValidationCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        return Text($"Validation.Check.{check.Status}");
    }

    /// <summary>The location details of a finding, such as its element, property and line.</summary>
    /// <param name="diagnostic">The finding.</param>
    /// <returns>The localized details, or an empty string.</returns>
    protected string Location(DmnDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        var parts = new List<string>();
        if (diagnostic.ElementId is { } element) parts.Add(Text("Validation.Element", element));
        if (diagnostic.Property is { } property) parts.Add(Text("Validation.Property", property));
        if (diagnostic.LineNumber is { } line) parts.Add(Text("Validation.Line", line));
        if (diagnostic.LinePosition is { } position) parts.Add(Text("Validation.Position", position));
        if (diagnostic.Offset is { } offset) parts.Add(Text("Validation.Offset", offset));
        if (diagnostic.Length is { } length) parts.Add(Text("Validation.Length", length));
        return string.Join(" · ", parts);
    }

    /// <summary>The element a finding can open, or null when it names none or the report is stale.</summary>
    /// <param name="diagnostic">The finding.</param>
    /// <returns>The element handle.</returns>
    protected DmnElementHandle? TargetOf(DmnDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return IsStale ? null : Context.DiagnosticTarget(diagnostic.ElementHandle);
    }

    /// <summary>Selects the element a finding names, returning to the DRD first.</summary>
    /// <param name="element">The element.</param>
    /// <returns>A task that completes once the host has handled the navigation.</returns>
    protected Task OpenAsync(DmnElementHandle element)
    {
        Context.CloseLogic();
        return Context.OpenAsync(element);
    }
}
