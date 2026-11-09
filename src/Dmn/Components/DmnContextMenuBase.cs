using System.Globalization;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Shared guarded command and property behavior for kit-rendered canvas menus.</summary>
public abstract class DmnContextMenuBase : DmnEditorComponentBase, IDisposable
{
    private DmnCanvasSurface? _subscribedSurface;
    private DmnContextMenuState? _editingMenu;
    private DmnEditorSelection? _editingSelection;
    private bool _disposed;

    /// <summary>The DOM menu positioned and focused by the attached canvas.</summary>
    protected ElementReference MenuElement { get; set; }

    /// <summary>The current menu request.</summary>
    protected DmnContextMenuState? Menu => Surface.ContextMenu;

    /// <summary>Whether the menu still belongs to the current session.</summary>
    protected bool IsOpen => !Context.IsSessionDisposed && Surface.IsAttached
        && Menu is { Guard: { } guard } && (Session.IsCurrent(guard) || ReferenceEquals(Menu, _editingMenu));

    /// <summary>Whether the selected semantic element has an editable/inspectable property form.</summary>
    protected bool HasProperties => Menu?.Key is not null && Context.SelectedElement is not null;

    /// <summary>The menu's localized title.</summary>
    protected string Title => HasProperties
        ? Context.SelectedElement is DmnNamedElement { Name: { Length: > 0 } name } ? name : Text("Properties.Label")
        : Text("Canvas.Canvas");

    /// <summary>The disabled empty-state text shown when no command applies, as in BPMN.</summary>
    protected string EmptyMessage => Text("ContextMenu.Empty");

    /// <summary>The requested position, clamped to the surface after render.</summary>
    protected string PositionStyle => Menu is { } menu
        ? string.Create(CultureInfo.InvariantCulture, $"left:{menu.X}px;top:{menu.Y}px;")
        : string.Empty;

    /// <summary>Dispatches a command only from the current offered command set.</summary>
    protected async Task InvokeCommandAsync(DmnMenuEntry entry)
    {
        if (Menu is not { Guard: { } guard } menu || entry.Disabled || !menu.Commands.Contains(entry)) return;
        Surface.CloseContextMenu();
        await Surface.MenuActionAsync(menu.Key, entry.Command, guard);
        if (entry.Command is not ("rename" or "delete" or "drillDown" or "inspect"))
        {
            await Surface.FocusAsync();
        }
    }

    /// <summary>Marks property edits so their own state update refreshes rather than closes the menu.</summary>
    protected void BeginPropertyEdit()
    {
        _editingMenu = Menu;
        _editingSelection = Session.Selection;
    }

    /// <summary>Refreshes the menu guard after a property edit, never after a selection change.</summary>
    protected Task CompletePropertyEditAsync(DmnEditResult result)
    {
        if (result.IsSuccess && _editingMenu is { } menu
            && Equals(_editingSelection, Session.Selection) && !Context.IsSessionDisposed)
        {
            Surface.RefreshContextMenu(menu);
        }
        else
        {
            Surface.CloseContextMenu();
        }

        _editingMenu = null;
        _editingSelection = null;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();
        if (!ReferenceEquals(_subscribedSurface, Surface))
        {
            if (_subscribedSurface is not null) _subscribedSurface.ContextMenuChanged -= OnMenuChanged;
            _subscribedSurface = Surface;
            _subscribedSurface.ContextMenuChanged += OnMenuChanged;
        }

        if (Menu is not null && !IsOpen) Surface.CloseContextMenu();
    }

    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender) =>
        IsOpen && Menu is { } menu ? Surface.PositionMenuAsync(MenuElement, menu) : Task.CompletedTask;

    /// <inheritdoc />
    public void Dispose()
    {
        GC.SuppressFinalize(this);
        _disposed = true;
        if (_subscribedSurface is not null)
        {
            _subscribedSurface.ContextMenuChanged -= OnMenuChanged;
            _subscribedSurface.CloseContextMenu();
        }
    }

    private void OnMenuChanged(object? sender, EventArgs args) => _ = InvokeAsync(() =>
    {
        if (_disposed) return;
        StateHasChanged();
    });
}
