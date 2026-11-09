namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Host callback for opening or viewing an authorized source decision.</summary>
public interface IBpmnDecisionNavigator
{
    /// <summary>Opens the host-selected view. Check <see cref="BpmnDecisionNavigationRequest.IsCurrent"/> after asynchronous work.</summary>
    public Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default);
}

/// <summary>A non-mutating navigation request, valid only while its captured editor context is current.</summary>
public sealed record BpmnDecisionNavigationRequest(BpmnDecisionReference Decision, BpmnDecisionRequest Context)
{
    /// <summary>Whether the originating editor context still matches.</summary>
    public bool IsCurrent => Context.IsCurrent;

    /// <summary>Whether the BPMN editor was opened for read-only inspection.</summary>
    public bool IsBpmnReadOnly => Context.Session.State.IsReadOnly;
}

/// <summary>Outcome of resolving and opening a decision.</summary>
public enum BpmnDecisionNavigationStatus
{
    /// <summary>The host navigation callback completed.</summary>
    Opened,

    /// <summary>The resolver did not return a unique accessible decision.</summary>
    NotOpened,

    /// <summary>The editor context changed before navigation finished.</summary>
    Stale,
}

/// <summary>A navigation outcome and the resolver's explicit status, if still current.</summary>
/// <param name="Status">The navigation outcome.</param>
/// <param name="Resolution">The host resolution; null for a stale request.</param>
public sealed record BpmnDecisionNavigationResult(
    BpmnDecisionNavigationStatus Status,
    BpmnDecisionResolution? Resolution);

/// <summary>Resolves and opens a linked decision without mutating BPMN, including in read-only mode.</summary>
public sealed class BpmnDecisionNavigationService
{
    private readonly IBpmnDecisionResolver _resolver;
    private readonly IBpmnDecisionNavigator _navigator;

    /// <summary>Uses the host's resolver and navigation callback.</summary>
    public BpmnDecisionNavigationService(IBpmnDecisionResolver resolver, IBpmnDecisionNavigator navigator)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(navigator);
        _resolver = resolver;
        _navigator = navigator;
    }

    /// <summary>Calls the host navigator only for a unique, current, authorized decision.</summary>
    public async Task<BpmnDecisionNavigationResult> OpenAsync(
        BpmnDecisionRequest request,
        BpmnDecisionLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(lookup);
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsCurrent) return new(BpmnDecisionNavigationStatus.Stale, null);
        var resolution = await _resolver.ResolveAsync(lookup, cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        if (!request.IsCurrent) return new(BpmnDecisionNavigationStatus.Stale, null);
        if (resolution.Decision is not { } decision) return new(BpmnDecisionNavigationStatus.NotOpened, resolution);
        await _navigator.OpenAsync(new BpmnDecisionNavigationRequest(decision, request), cancellationToken).ConfigureAwait(true);
        cancellationToken.ThrowIfCancellationRequested();
        return request.IsCurrent
            ? new(BpmnDecisionNavigationStatus.Opened, resolution)
            : new(BpmnDecisionNavigationStatus.Stale, null);
    }
}
