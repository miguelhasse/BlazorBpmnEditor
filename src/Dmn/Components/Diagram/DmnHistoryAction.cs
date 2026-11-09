namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A history operation requested by a focused DMN shortcut scope.</summary>
public enum DmnHistoryAction
{
    /// <summary>Revert the latest DMN edit.</summary>
    Undo,

    /// <summary>Reapply the latest reverted DMN edit.</summary>
    Redo,
}
