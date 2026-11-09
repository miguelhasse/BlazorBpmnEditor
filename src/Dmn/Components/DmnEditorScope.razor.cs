using System.Xml.Schema;
using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// Cascades one typed session, its immutable state, the shared <see cref="DmnEditorContext"/> and the
/// <see cref="DmnCanvasSurface"/> within an interactive composition.
/// </summary>
/// <remarks>
/// Editor kits wrap their shell in a scope; hosts can also compose their own layout of kit parts
/// inside one. Keep the whole composition in one interactive component: cascades do not cross
/// render-mode boundaries.
/// </remarks>
public sealed partial class DmnEditorScope : IDisposable
{
    private readonly DmnCanvasSurface _surface = new();
    private readonly DmnEditorComponentOptions _fallbackComponents = new();
    private DmnEditorContext _context = default!;
    private DmnEditorSession? _subscribedSession;
    private bool _disposed;

    [Inject]
    private IServiceProvider Services { get; set; } = default!;

    /// <summary>The host-owned editing session.</summary>
    [Parameter, EditorRequired]
    public DmnEditorSession Session { get; set; } = default!;

    /// <summary>Defaults of this composition's UI kit; never stored on the shared session.</summary>
    [Parameter]
    public DmnKitDefaults? KitDefaults { get; set; }

    internal DmnEditorComponentOptions Components =>
        Services.GetService<IOptions<DmnOptions>>()?.Value.Components ?? _fallbackComponents;

    /// <summary>Disables edits in addition to the session's own read-only mode.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Resolves imported models during the editor's own validation.</summary>
    [Parameter]
    public IDmnImportResolver? ImportResolver { get; set; }

    /// <summary>Validates FEEL expressions during the editor's own validation.</summary>
    [Parameter]
    public IDmnExpressionValidator? ExpressionValidator { get; set; }

    /// <summary>Optional schemas used by the editor's own validation.</summary>
    [Parameter]
    public XmlSchemaSet? Schemas { get; set; }

    /// <summary>A host-owned validation report; when null the editor shows its own report.</summary>
    [Parameter]
    public DmnValidationReport? ValidationReport { get; set; }

    /// <summary>When set, validation is delegated to the host instead of running structural validation.</summary>
    [Parameter]
    public EventCallback ValidationRequested { get; set; }

    /// <summary>
    /// Whether the editor's own report is refreshed on open and after every document change. On by default,
    /// like the BPMN editor; ignored while the host supplies <see cref="ValidationReport"/> or handles
    /// <see cref="ValidationRequested"/>.
    /// </summary>
    [Parameter]
    public bool ValidateOnChange { get; set; } = true;

    /// <summary>Asks the host to open XML; the host resets or replaces the session.</summary>
    [Parameter]
    public EventCallback XmlImportRequested { get; set; }

    /// <summary>Receives loss-aware export results, including refused exports.</summary>
    [Parameter]
    public EventCallback<DmnExportResult> XmlExported { get; set; }

    /// <summary>Receives a selection when the user opens an element or diagnostic.</summary>
    [Parameter]
    public EventCallback<DmnEditorSelection> NavigationRequested { get; set; }

    /// <summary>Receives refused edits and failed host callbacks.</summary>
    [Parameter]
    public EventCallback<DmnEditResult> EditRejected { get; set; }

    /// <summary>Receives the document after every edit, undo, redo and reset.</summary>
    [Parameter]
    public EventCallback<DmnDocument> DocumentChanged { get; set; }

    /// <summary>Editor parts in the same interactive render boundary.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _surface.Changed += OnSurfaceChanged;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        ArgumentNullException.ThrowIfNull(Session);
        if (_context is null)
        {
            _context = new DmnEditorContext(Session, DmnText.Create(Services));
            _context.Changed += OnContextChanged;
        }

        _context.XmlImportRequested = XmlImportRequested;
        _context.XmlExported = XmlExported;
        _context.NavigationRequested = NavigationRequested;
        _context.ValidationRequested = ValidationRequested;
        _context.EditRejected = EditRejected;
        _context.DocumentChanged = DocumentChanged;
        _context.ImportResolver = ImportResolver;
        _context.ExpressionValidator = ExpressionValidator;
        _context.Schemas = Schemas;
        _context.ValidateOnChange = ValidateOnChange;
        _context.Configure(Session, ReadOnly, ValidationReport);
        _ = _context.ValidateIfOutdatedAsync();
        if (ReferenceEquals(_subscribedSession, Session)) return;
        if (_subscribedSession is not null) _subscribedSession.Changed -= OnSessionChanged;
        _subscribedSession = Session;
        _subscribedSession.Changed += OnSessionChanged;
    }

    /// <summary>Stops observing the session without disposing the host-owned session.</summary>
    public void Dispose()
    {
        _disposed = true;
        _surface.Changed -= OnSurfaceChanged;
        if (_context is not null)
        {
            _context.Changed -= OnContextChanged;
            _context.Dispose();
        }

        if (_subscribedSession is not null)
        {
            _subscribedSession.Changed -= OnSessionChanged;
            _subscribedSession = null;
        }
    }

    private void OnSessionChanged(object? sender, DmnSessionChangedEventArgs args)
    {
        if (_disposed || !ReferenceEquals(sender, _subscribedSession)) return;
        _ = InvokeAsync(async () =>
        {
            if (_disposed || !ReferenceEquals(sender, _subscribedSession)) return;
            var notification = _context.SessionChangedAsync(args);
            StateHasChanged();
            await notification;
            await _context.ValidateIfOutdatedAsync();
        });
    }

    private void OnContextChanged(object? sender, EventArgs args) => Rerender();

    private void OnSurfaceChanged(object? sender, EventArgs args) => Rerender();

    private void Rerender()
    {
        if (_disposed) return;
        _ = InvokeAsync(() =>
        {
            if (!_disposed) StateHasChanged();
        });
    }
}
