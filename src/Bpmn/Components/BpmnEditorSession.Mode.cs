using Hasseware.AspNetCore.Components.Bpmn.Configuration;

namespace Hasseware.AspNetCore.Components.Bpmn;

/// <summary>
/// Modeling and Simulation modes.
/// </summary>
/// <remarks>
/// <para>
/// Simulation mode is read-only by another name. It reuses the read-only path end to end rather
/// than adding a second set of guards: the session refuses mutations through the same checks,
/// the canvas is rebuilt from a read-only configuration with the reader's view and selection
/// handed back, and the kits hide their mutation surfaces from the same state flag.
/// </para>
/// <para>
/// The document is never touched. Entering and leaving the mode does not create a history entry,
/// does not change <see cref="EditedDocument"/> and does not reach <see cref="OnDocumentChanged"/>,
/// so returning to Modeling leaves the document and its undo stack exactly as they were.
/// </para>
/// </remarks>
public sealed partial class BpmnEditorSession
{
    private bool _readOnlyParameter;

    /// <summary>What this editor is being used for.</summary>
    public BpmnEditorMode Mode { get; private set; }

    /// <summary>
    /// Switches between Modeling and Simulation.
    /// </summary>
    /// <remarks>
    /// Entering Simulation drops any armed stencil tool and closes transient editing surfaces;
    /// leaving it restores whatever the host's own <c>IsReadOnly</c> asks for. Execution overlays
    /// are left alone: the caller that drew them decides when they go.
    /// </remarks>
    /// <param name="mode">The mode to switch to.</param>
    public Task SetModeAsync(BpmnEditorMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown editor mode.");
        if (Mode == mode) return Task.CompletedTask;

        Mode = mode;
        if (mode == BpmnEditorMode.Simulation)
        {
            _armedTool = null;
            _labelEdit = null;
            _menu = null;
        }

        ConfigurationSnapshot = WithEffectiveReadOnly(ConfigurationSnapshot);
        NotifyStateChanged();
        return Task.CompletedTask;
    }

    /// <summary>The configuration the canvas is built from, read-only whenever the session is.</summary>
    private EditorConfig WithEffectiveReadOnly(EditorConfig snapshot) =>
        snapshot.IsReadOnly == IsReadOnly ? snapshot : snapshot with { IsReadOnly = IsReadOnly };
}
