namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Immutable, component-local placement and keyboard settings for a DMN canvas.</summary>
public sealed record DmnEditingOptions
{
    /// <summary>The default options, matching BPMN's grid and collision defaults.</summary>
    public static DmnEditingOptions Default { get; } = new();

    /// <summary>Grid spacing in diagram units, greater than zero.</summary>
    public double GridSize { get; init; } = 10d;

    /// <summary>Whether newly placed elements snap to the grid.</summary>
    public bool SnapEnabled { get; init; }

    /// <summary>Whether placement searches for a free position.</summary>
    public bool PreventCollisions { get; init; } = true;

    /// <summary>Minimum spacing between placement peers, in diagram units.</summary>
    public double CollisionClearance { get; init; }

    /// <summary>Whether a stencil drag highlights its drop target.</summary>
    public bool HighlightDropTarget { get; init; } = true;

    /// <summary>Keyboard bindings and movement increments.</summary>
    public DmnKeyboardOptions Keyboard { get; init; } = DmnKeyboardOptions.Default;

    /// <summary>Rejects invalid options before they cross the JavaScript boundary.</summary>
    public void Validate()
    {
        if (!double.IsFinite(GridSize) || GridSize <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(GridSize));
        }

        if (!double.IsFinite(CollisionClearance) || CollisionClearance < 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(CollisionClearance));
        }

        ArgumentNullException.ThrowIfNull(Keyboard);
        Keyboard.Validate();
    }
}
