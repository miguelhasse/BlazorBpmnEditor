using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// Owns optional history shortcuts within a DMN editor without capturing editable controls or other editors.
/// </summary>
public partial class DmnHistoryShortcutScope : ComponentBase, IAsyncDisposable
{
    private const string ModulePath = "./_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js";
    private readonly SemaphoreSlim _synchronization = new(1, 1);
    private readonly string _scopeId = $"{Guid.NewGuid():N}";
    private ElementReference _element;
    private IJSObjectReference? _module;
    private bool _bound;
    private bool _disposed;

    [Inject]
    private IJSRuntime JavaScript { get; set; } = default!;

    [Inject]
    private ILogger<DmnHistoryShortcutScope> Logger { get; set; } = default!;

    /// <summary>Whether this scope owns matching history shortcuts. Defaults to true.</summary>
    [Parameter]
    public bool Enabled { get; set; } = true;

    /// <summary>Receives requests; the owner remains responsible for authorization and history state.</summary>
    [Parameter]
    public EventCallback<DmnHistoryAction> HistoryRequested { get; set; }

    /// <summary>Content within the locally scoped shortcut listener.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await _synchronization.WaitAsync();
        try
        {
            if (_disposed)
            {
                return;
            }

            var enabled = Enabled && HistoryRequested.HasDelegate;
            if (enabled && _module is null)
            {
                _module = await JavaScript.InvokeAsync<IJSObjectReference>("import", ModulePath);
            }

            if (_disposed)
            {
                return;
            }

            enabled = Enabled && HistoryRequested.HasDelegate;
            if (_module is not null && _bound != enabled)
            {
                await _module.InvokeVoidAsync("setDmnHistoryShortcutScope", _element, enabled);
                _bound = enabled;
            }
        }
        catch (JSDisconnectedException exception)
        {
            LogDisconnected(Logger, "scope binding", exception);
        }
        finally
        {
            _synchronization.Release();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _synchronization.WaitAsync();
        try
        {
            if (_module is null)
            {
                return;
            }

            var module = _module;
            _module = null;
            var bound = _bound;
            _bound = false;
            try
            {
                if (bound)
                {
                    await module.InvokeVoidAsync("setDmnHistoryShortcutScope", _element, false);
                }
            }
            catch (JSDisconnectedException exception)
            {
                LogDisconnected(Logger, "scope cleanup", exception);
            }

            finally
            {
                try
                {
                    await module.DisposeAsync();
                }
                catch (JSDisconnectedException exception)
                {
                    LogDisconnected(Logger, "module cleanup", exception);
                }
            }
        }
        finally
        {
            _synchronization.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "DMN history shortcut bridge disconnected during {Operation}.")]
    private static partial void LogDisconnected(ILogger logger, string operation, Exception exception);

    // Blazor deserializes custom event arguments through reflection.
    [DynamicDependency(
        DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties,
        typeof(DmnHistoryShortcutEventArgs))]
    private Task HandleHistoryAsync(DmnHistoryShortcutEventArgs args)
    {
        if (!Enabled || !HistoryRequested.HasDelegate || args.ScopeId != _scopeId
            || args.AltKey || args.CtrlKey == args.MetaKey)
        {
            return Task.CompletedTask;
        }

        if (string.Equals(args.Key, "z", StringComparison.OrdinalIgnoreCase))
        {
            return HistoryRequested.InvokeAsync(args.ShiftKey ? DmnHistoryAction.Redo : DmnHistoryAction.Undo);
        }

        return args.CtrlKey && !args.ShiftKey && string.Equals(args.Key, "y", StringComparison.OrdinalIgnoreCase)
            ? HistoryRequested.InvokeAsync(DmnHistoryAction.Redo)
            : Task.CompletedTask;
    }
}
