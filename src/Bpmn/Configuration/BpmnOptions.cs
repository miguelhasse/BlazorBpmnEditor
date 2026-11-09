namespace Hasseware.AspNetCore.Components.Bpmn.Configuration;

/// <summary>
/// Editor options, registered application-wide through
/// <see cref="BpmnServiceCollectionExtensions.AddBpmnComponents"/> or supplied per editor.
/// </summary>
/// <remarks>
/// Resolution order is library defaults, effective options, then component parameters. A
/// per-editor options instance replaces the registered one rather than merging with it.
/// </remarks>
public sealed class BpmnOptions
{
    private BpmnEditorComponentOptions? _components;

    /// <summary>Creates default options including the template property binding factory.</summary>
    public BpmnOptions()
    {
        Properties.BindingCommandFactories.Add(new Editing.BpmnTemplateBindingCommandFactory(Templates.Registry));
    }

    /// <summary>The components that render the editor's parts.</summary>
    public BpmnEditorComponentOptions Components =>
        LazyInitializer.EnsureInitialized(ref _components, BpmnCoreDefaults.CreateComponents);

    /// <summary>Property panel providers and editor overrides.</summary>
    public BpmnPropertyPanelOptions Properties { get; } = new();

    /// <summary>Canvas surface options applied to every editor unless overridden.</summary>
    public CanvasOptions Canvas { get; set; } = CanvasOptions.Default;

    /// <summary>Grid options applied to every editor unless overridden.</summary>
    public GridOptions Grid { get; set; } = GridOptions.Default;

    /// <summary>Viewport options applied to every editor unless overridden.</summary>
    public ViewportOptions Viewport { get; set; } = ViewportOptions.Default;

    /// <summary>Keyboard shortcuts applied to every editor unless overridden.</summary>
    public KeyboardOptions Keyboard { get; set; } = KeyboardOptions.Default;

    /// <summary>Alignment guide options applied to every editor unless overridden.</summary>
    public SnappingOptions Snapping { get; set; } = SnappingOptions.Default;

    /// <summary>Editing options applied to every editor unless overridden.</summary>
    public EditingOptions Editing { get; set; } = EditingOptions.Default;

    /// <summary>Routing options applied to every editor unless overridden.</summary>
    public RoutingOptions Routing { get; set; } = RoutingOptions.Default;

    /// <summary>Execution overlay options applied to every editor unless overridden.</summary>
    public ExecutionOptions Execution { get; set; } = ExecutionOptions.Default;

    /// <summary>Storage behaviour used when creating a document binding, such as the response to external changes.</summary>
    /// <remarks>An editor's options do not reconfigure a binding that the host has already created.</remarks>
    public StorageOptions Storage { get; set; } = StorageOptions.Default;

    /// <summary>Element-template registry and loading options.</summary>
    public BpmnTemplateOptions Templates { get; } = new();
    /// <summary>Opt-in extension schemas used by extension editors.</summary>
    public BpmnExtensionOptions Extensions { get; } = new();
}
