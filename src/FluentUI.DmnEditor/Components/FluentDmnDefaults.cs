using Hasseware.AspNetCore.Components.Dmn.Configuration;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>Fluent UI editor defaults.</summary>
public static class FluentDmnDefaults
{
    /// <summary>Defaults used by the Fluent editor, regardless of service registration order.</summary>
    public static DmnKitDefaults Kit { get; } = CreateKit();

    /// <summary>Registers kit defaults without replacing host choices.</summary>
    public static void Register(DmnOptions options) => Register(options.Components);

    private static DmnKitDefaults CreateKit()
    {
        var kit = new DmnKitDefaults();
        Register(kit.Components);
        return kit;
    }

    private static void Register(DmnEditorComponentOptions components) => components
        .UseDefault<FluentDmnToolbar>(DmnEditorPart.Toolbar)
        .UseDefault<FluentDmnStencilPanel>(DmnEditorPart.Stencil)
        .UseDefault<FluentDmnPropertyPanel>(DmnEditorPart.PropertyPanel)
        .UseDefault<FluentDmnValidationPanel>(DmnEditorPart.ValidationPanel)
        .UseDefault<FluentDmnContextualActions>(DmnEditorPart.ContextualActions)
        .UseDefault<FluentDmnContextMenu>(DmnEditorPart.ContextMenu);
}
