using Hasseware.AspNetCore.Components.Dmn;
using Microsoft.FluentUI.AspNetCore.Components;
using Icons = Microsoft.FluentUI.AspNetCore.Components.Icons;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>The Fluent canvas command menu and semantic property inspector.</summary>
public sealed partial class FluentDmnContextMenu : DmnContextMenuBase
{
    private static Icon CommandIcon(string command) => command switch
    {
        "rename" => new Icons.Regular.Size20.Edit(),
        "cut" => new Icons.Regular.Size20.Cut(),
        "copy" => new Icons.Regular.Size20.Copy(),
        "paste" => new Icons.Regular.Size20.ClipboardPaste(),
        "duplicate" => new Icons.Regular.Size20.CopyAdd(),
        "delete" or "removeDepiction" => new Icons.Regular.Size20.Delete(),
        "undo" => new Icons.Regular.Size20.ArrowUndo(),
        "redo" => new Icons.Regular.Size20.ArrowRedo(),
        "inspect" => new Icons.Regular.Size20.Info(),
        "drillDown" => new Icons.Regular.Size20.Open(),
        _ => new Icons.Regular.Size20.Add(),
    };
}
