namespace Hasseware.AspNetCore.Components.Dmn.Configuration;

/// <summary>Replaceable components of a DMN editor composition.</summary>
public enum DmnEditorPart
{
    /// <summary>The command toolbar.</summary>
    Toolbar,
    /// <summary>The shape stencil.</summary>
    Stencil,
    /// <summary>The semantic property panel.</summary>
    PropertyPanel,
    /// <summary>The validation summary.</summary>
    ValidationPanel,
    /// <summary>The selected shape's actions.</summary>
    ContextualActions,
    /// <summary>The canvas context menu.</summary>
    ContextMenu,
}
