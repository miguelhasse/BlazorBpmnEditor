using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Immutable shortcuts scoped to the owning canvas, never to text-entry controls.</summary>
public sealed record DmnKeyboardOptions
{
    private static readonly HashSet<string> Commands =
    [
        "cancel", "contextMenu", "copy", "cut", "paste", "duplicate", "undo", "redo", "selectAll",
        "drillDown", "rename", "delete", "inspect", "select", "extendSelection", "connect",
        "moveLeft", "moveRight", "moveUp", "moveDown", "previous", "next", "upstream", "downstream",
        "first", "last", "panLeft", "panRight", "panUp", "panDown", "zoomIn", "zoomOut", "fit", "reset",
        "appendDecision", "appendInputData", "appendKnowledgeSource",
    ];

    /// <summary>The default canvas keyboard settings.</summary>
    public static DmnKeyboardOptions Default { get; } = new();

    /// <summary>Whether canvas shortcuts are enabled. Handle-local controls remain available.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>The complete binding set; an empty array disables every canvas shortcut.</summary>
    public ImmutableArray<DmnShortcutBinding> Bindings { get; init; } =
    [
        new("cancel", "Escape"), new("contextMenu", "F10", Shift: true), new("contextMenu", "ContextMenu"),
        new("copy", "c", Primary: true), new("cut", "x", Primary: true), new("paste", "v", Primary: true),
        new("duplicate", "d", Primary: true), new("undo", "z", Primary: true),
        new("redo", "z", Primary: true, Shift: true), new("redo", "y", Primary: true),
        new("selectAll", "a", Primary: true), new("drillDown", "Enter", Primary: true),
        new("rename", "F2"), new("delete", "Delete"), new("delete", "Backspace"),
        new("inspect", "Enter"), new("select", " "), new("extendSelection", " ", Shift: true),
        new("connect", "c"), new("moveLeft", "ArrowLeft", Shift: true),
        new("moveRight", "ArrowRight", Shift: true), new("moveUp", "ArrowUp", Shift: true),
        new("moveDown", "ArrowDown", Shift: true), new("previous", "ArrowLeft"), new("next", "ArrowRight"),
        new("upstream", "ArrowUp"), new("downstream", "ArrowDown"), new("first", "Home"), new("last", "End"),
    ];

    /// <summary>Keyboard movement increment in diagram units.</summary>
    public double MoveStep { get; init; } = 10d;

    /// <summary>Keyboard panning increment in screen pixels.</summary>
    public double PanStep { get; init; } = 40d;

    internal void Validate()
    {
        if (!double.IsFinite(MoveStep) || MoveStep <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(MoveStep));
        }

        if (!double.IsFinite(PanStep) || PanStep <= 0d)
        {
            throw new ArgumentOutOfRangeException(nameof(PanStep));
        }

        if (Bindings.IsDefault)
        {
            throw new ArgumentException("Bindings must be an initialized immutable array.", nameof(Bindings));
        }

        var combinations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var binding in Bindings)
        {
            if (binding is null || !Commands.Contains(binding.Command) || string.IsNullOrEmpty(binding.Key)
                || !IsSupportedKey(binding.Key) || IsReserved(binding)
                || !combinations.Add($"{binding.Primary}:{binding.Shift}:{binding.Key}"))
            {
                throw new ArgumentException("Unsupported, reserved, or duplicate canvas shortcut.", nameof(Bindings));
            }
        }
    }

    private static bool IsSupportedKey(string key) =>
        key.Length == 1 && !char.IsControl(key[0])
        || key is "Escape" or "ContextMenu" or "F2" or "F10" or "Delete" or "Backspace"
            or "Enter" or "ArrowLeft" or "ArrowRight" or "ArrowUp" or "ArrowDown" or "Home" or "End";

    private static bool IsReserved(DmnShortcutBinding binding)
    {
        var key = binding.Key.ToLowerInvariant();
        return binding.Primary && key is "l" or "t" or "n" or "w" or "r" or "q" or "p" or "s" or "f" or "h" or "j"
            || binding.Primary && binding.Key is "ArrowLeft" or "ArrowRight" or "Home" or "End";
    }
}
