using Hasseware.AspNetCore.Components.Dmn.Configuration;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Standard HTML editor defaults.</summary>
public static class DmnStandardDefaults
{
    /// <summary>Defaults used by the standard editor, regardless of service registration order.</summary>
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
        .UseDefault<DmnToolbar>(DmnEditorPart.Toolbar)
        .UseDefault<DmnStencilPanel>(DmnEditorPart.Stencil)
        .UseDefault<DmnPropertyPanel>(DmnEditorPart.PropertyPanel)
        .UseDefault<DmnValidationPanel>(DmnEditorPart.ValidationPanel)
        .UseDefault<DmnContextualActions>(DmnEditorPart.ContextualActions)
        .UseDefault<DmnContextMenu>(DmnEditorPart.ContextMenu);
}
