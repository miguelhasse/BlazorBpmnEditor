using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn.Configuration;

/// <summary>Resolves host choices before composition-local and global defaults.</summary>
public sealed class DmnEditorComponentOptions
{
    private readonly Dictionary<DmnEditorPart, DmnComponentType> _explicit = [];
    private readonly Dictionary<DmnEditorPart, DmnComponentType> _defaults = [];
    private readonly HashSet<DmnEditorPart> _removed = [];

    internal int Revision { get; private set; }

    /// <summary>The required component base for a part.</summary>
    public static Type RequiredBase(DmnEditorPart part) => part switch
    {
        DmnEditorPart.Toolbar => typeof(DmnToolbarBase),
        DmnEditorPart.Stencil => typeof(DmnStencilPanelBase),
        DmnEditorPart.PropertyPanel => typeof(DmnPropertyPanelBase),
        DmnEditorPart.ValidationPanel => typeof(DmnValidationPanelBase),
        DmnEditorPart.ContextualActions => typeof(DmnContextualActionsBase),
        DmnEditorPart.ContextMenu => typeof(DmnContextMenuBase),
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown editor part."),
    };

    /// <summary>The host's component, then the enclosing kit's default, then the global default.</summary>
    [return: DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
    public Type? Get(DmnEditorPart part, DmnKitDefaults? kit = null)
    {
        _ = RequiredBase(part);
        if (_removed.Contains(part)) return null;
        if (_explicit.TryGetValue(part, out var component)) return component.Type;
        return (kit?.Components._defaults.GetValueOrDefault(part) ?? _defaults.GetValueOrDefault(part))?.Type;
    }

    /// <summary>Overrides a part with a concrete component deriving from its required base.</summary>
    public DmnEditorComponentOptions Use<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        DmnEditorPart part) where TComponent : IComponent
    {
        Validate(part, typeof(TComponent));
        _explicit[part] = new(typeof(TComponent));
        _removed.Remove(part);
        Revision++;
        return this;
    }

    /// <summary>Registers a default without overriding a host choice or reviving a removed part.</summary>
    public DmnEditorComponentOptions UseDefault<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] TComponent>(
        DmnEditorPart part) where TComponent : IComponent
    {
        Validate(part, typeof(TComponent));
        if (_defaults.TryAdd(part, new(typeof(TComponent)))) Revision++;
        return this;
    }

    /// <summary>Suppresses a part regardless of kit or global default registrations.</summary>
    public DmnEditorComponentOptions Remove(DmnEditorPart part)
    {
        _ = RequiredBase(part);
        _explicit.Remove(part);
        _defaults.Remove(part);
        _removed.Add(part);
        Revision++;
        return this;
    }

    private static void Validate(DmnEditorPart part, Type component)
    {
        var required = RequiredBase(part);
        if (component.IsAbstract || component.ContainsGenericParameters || !required.IsAssignableFrom(component))
        {
            throw new ArgumentException(
                $"{component.Name} cannot render {part}: it must be a concrete component deriving from {required.Name}.",
                nameof(component));
        }
    }
}
