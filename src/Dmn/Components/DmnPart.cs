using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Renders instance content, a configured editor part, or fallback content, in that order.</summary>
public sealed class DmnPart : ComponentBase
{
    private DmnComponentType? _componentType;
    private (DmnEditorPart Part, DmnKitDefaults? Kit, DmnEditorComponentOptions Options,
        int Revision, int KitRevision)? _resolution;

    [CascadingParameter]
    private DmnEditorScope? Scope { get; set; }

    /// <summary>The part to resolve.</summary>
    [Parameter, EditorRequired]
    public DmnEditorPart Part { get; set; }

    /// <summary>Instance content; takes precedence even when the host removed the part.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Content used when no component is configured.</summary>
    [Parameter]
    public RenderFragment? Fallback { get; set; }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Scope is null)
        {
            throw new InvalidOperationException("DmnPart must be rendered inside a DmnEditorScope (or a DmnEditor).");
        }

        var options = Scope.Components;
        var key = (Part, Scope.KitDefaults, options, options.Revision, Scope.KitDefaults?.Components.Revision ?? 0);
        if (_resolution == key) return;
        _resolution = key;
        _componentType = options.Get(Part, Scope.KitDefaults) is { } type ? new(type) : null;
    }

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (ChildContent is not null)
        {
            builder.AddContent(0, ChildContent);
        }
        else if (_componentType is { } component)
        {
            builder.OpenComponent(1, component.Type);
            builder.CloseComponent();
        }
        else
        {
            builder.AddContent(2, Fallback);
        }
    }
}
