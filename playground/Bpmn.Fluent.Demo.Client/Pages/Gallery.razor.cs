using Bpmn.Demo.Shared;
using Hasseware.AspNetCore.Components.Bpmn.Interop;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Microsoft.AspNetCore.Components;

namespace Bpmn.Fluent.Demo.Client.Pages;

/// <summary>
/// Renders every notation combination the specification defines, from hand-built models.
/// </summary>
/// <remarks>
/// This is the M1 exit criterion made visible: all event trigger and context pairs, every gateway,
/// every activity marker combination, both Pool orientations with zero or more Lanes, all
/// connector styles and all artifacts. Sample files exercise whatever their author happened to
/// draw; this covers the legal matrix deliberately, leaving unsupported cells blank.
/// </remarks>
public sealed partial class Gallery : ComponentBase
{
    private BpmnDocument? _document;
    private GallerySheet _sheet = null!;
    private string _status = string.Empty;

    private static IReadOnlyList<GallerySheet> Sheets { get; } = new DemoGallery().Sheets;

    protected override void OnInitialized()
    {
        _sheet = Sheets[0];
        _document = _sheet.Build();
    }

    /// <summary>
    /// Shows a sheet, identified by its invariant title.
    /// </summary>
    /// <remarks>
    /// Fluent UI 5's select binds an option's value rather than the option itself. Invariant
    /// identifiers remain stable values when the displayed titles change culture.
    /// </remarks>
    private Task ShowAsync(string title)
    {
        var sheet = Sheets.FirstOrDefault(candidate => candidate.Title == title);
        if (sheet is null) return Task.CompletedTask;

        _sheet = sheet;
        _document = sheet.Build();

        return Task.CompletedTask;
    }

    private void OnDocumentLoaded(DocumentLoaded payload) =>
        _status = Localizer["Gallery.Rendered", payload.ShapeCount, payload.EdgeCount];
}
