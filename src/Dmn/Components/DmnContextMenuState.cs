namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A transient, guarded menu request anchored in canvas-surface pixels.</summary>
public sealed record DmnContextMenuState
{
    /// <summary>The target depiction, or null for the canvas.</summary>
    public string? Key { get; init; }

    /// <summary>The horizontal surface coordinate.</summary>
    public double X { get; init; }

    /// <summary>The vertical surface coordinate.</summary>
    public double Y { get; init; }

    /// <summary>Commands offered by the canvas command policy.</summary>
    public DmnMenuEntry[] Commands { get; init; } = [];

    /// <summary>The session snapshot owning this request.</summary>
    public DmnSessionGuard? Guard { get; init; }

    /// <summary>Identifies one menu request; it survives guard refreshes so dismissals target only their own menu.</summary>
    internal long Sequence { get; init; }
}

