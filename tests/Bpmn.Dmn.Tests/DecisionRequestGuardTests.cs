using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Microsoft.Extensions.DependencyInjection;
using TestContext = Xunit.TestContext;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionRequestGuardTests : BunitContext
{
    public DecisionRequestGuardTests() => Services.AddBpmnComponents();

    [Fact]
    public async Task SearchResponseExpiresAfterSelectionChangesAwayAndBack()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session, "bpmn:1");
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var catalog = new DelayedCatalog();
        var access = new BpmnDecisionCatalogAccess(catalog, new BpmnDecisionCatalogIndex([]));

        var pending = access.SearchAsync(request, new(), TestContext.Current.CancellationToken);
        await Select(scope, DecisionTestDocuments.OtherTaskId);
        await Select(scope, DecisionTestDocuments.TaskId);
        catalog.Response.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestDocuments.Decision]));
        var result = await pending;

        Assert.False(request.IsCurrent);
        Assert.False(result.IsCurrent);
        Assert.Null(result.Result);
        Assert.True(guard.Capture()!.IsCurrent);
    }

    [Fact]
    public async Task AlreadyDeliveredCatalogResultExpiresOnHostRevisionChange()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session, "bpmn:1");
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var index = new BpmnDecisionCatalogIndex([DecisionTestDocuments.Decision]);
        var access = new BpmnDecisionCatalogAccess(index, index);

        var result = await access.ResolveAsync(request, new("zeebe", "NewDecision"), TestContext.Current.CancellationToken);
        Assert.Same(DecisionTestDocuments.Decision, result.Result!.Decision);
        guard.SetSourceRevision("bpmn:2");
        guard.SetSourceRevision("bpmn:1");

        Assert.False(result.IsCurrent);
        Assert.Null(result.Result);
        Assert.Equal("bpmn:1", guard.Capture()!.SourceRevision);
    }

    [Fact]
    public async Task DocumentEditAndUndoCannotReviveAnOldRequest()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var original = session.EditedDocument;

        await scope.InvokeAsync(() => session.ApplyAsync(
            new SetForeignAttributeCommand(DecisionTestDocuments.TaskId, "urn:test", "flag", "changed")));
        await scope.InvokeAsync(session.UndoAsync);

        Assert.Same(original, session.EditedDocument);
        Assert.False(request.IsCurrent);
        Assert.True(guard.Capture()!.IsCurrent);
    }

    [Fact]
    public async Task ReadOnlyTransitionsAndHostDocumentReplacementInvalidateRequests()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session);
        var first = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var original = Assert.IsType<BpmnDocument>(session.EditedDocument);

        await scope.InvokeAsync(() => scope.Render(parameters => parameters.Add(item => item.IsReadOnly, true)));
        await scope.InvokeAsync(() => scope.Render(parameters => parameters.Add(item => item.IsReadOnly, false)));
        Assert.False(first.IsCurrent);
        var second = Assert.IsType<BpmnDecisionRequest>(guard.Capture());

        await scope.InvokeAsync(() => scope.Render(parameters => parameters.Add(item => item.Document, DecisionTestDocuments.Create())));
        await scope.InvokeAsync(() => scope.Render(parameters => parameters.Add(item => item.Document, original)));
        Assert.False(second.IsCurrent);
    }

    [Fact]
    public async Task AmbiguousSelectionAndDisposalInvalidateRequests()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());

        await scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(
            [DecisionTestDocuments.TaskId, DecisionTestDocuments.OtherTaskId]));
        Assert.Null(guard.Capture());
        Assert.False(request.IsCurrent);
        await Select(scope, DecisionTestDocuments.TaskId);
        var next = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        guard.Dispose();

        Assert.False(next.IsCurrent);
        Assert.Throws<ObjectDisposedException>(() => guard.Capture());
    }

    [Fact]
    public async Task ExplicitHostInvalidationDiscardsResultWithoutChangingSelection()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var index = new BpmnDecisionCatalogIndex([DecisionTestDocuments.Decision]);
        var result = await new BpmnDecisionCatalogAccess(index, index).SearchAsync(request, new(), TestContext.Current.CancellationToken);

        guard.Invalidate();

        Assert.False(result.IsCurrent);
        Assert.Null(result.Result);
        Assert.True(guard.Capture()!.IsCurrent);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Forbidden)]
    [InlineData(BpmnDecisionLookupStatus.Unavailable)]
    public async Task GuardedResolverPreservesHostFailureStatus(BpmnDecisionLookupStatus status)
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var index = new BpmnDecisionCatalogIndex([]);
        var access = new BpmnDecisionCatalogAccess(index, new FailureResolver(status));

        var result = await access.ResolveAsync(request, new("zeebe", "NewDecision"), TestContext.Current.CancellationToken);

        Assert.True(result.IsCurrent);
        Assert.Equal(status, result.Result!.Status);
        Assert.Null(result.Result.Decision);
    }

    [Fact]
    public async Task ReadOnlyNavigationOpensWithoutMutationAndBindingIsRejected()
    {
        var scope = Open(readOnly: true);
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var index = new BpmnDecisionCatalogIndex([DecisionTestDocuments.Decision]);
        var navigator = new RecordingNavigator();
        var original = session.EditedDocument;

        var opened = await new BpmnDecisionNavigationService(index, navigator)
            .OpenAsync(request, new("camunda7", "NewDecision"), TestContext.Current.CancellationToken);
        var edit = await DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter())
            .ApplySelectionAsync(request, Camunda7DecisionBinding.Id, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionNavigationStatus.Opened, opened.Status);
        Assert.Same(DecisionTestDocuments.Decision, navigator.LastRequest!.Decision);
        Assert.True(navigator.LastRequest.IsBpmnReadOnly);
        Assert.True(navigator.LastRequest.IsCurrent);
        Assert.Equal(BpmnDecisionEditStatus.ReadOnly, edit.Status);
        Assert.False(session.CanUndo);
        Assert.Same(original, session.EditedDocument);
    }

    [Fact]
    public async Task ResolverFinishingAfterSelectionChangeDoesNotNavigate()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var resolver = new DelayedResolver();
        var navigator = new RecordingNavigator();

        var pending = new BpmnDecisionNavigationService(resolver, navigator)
            .OpenAsync(request, new("zeebe", "NewDecision"), TestContext.Current.CancellationToken);
        await Select(scope, DecisionTestDocuments.OtherTaskId);
        resolver.Response.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestDocuments.Decision]));
        var result = await pending;

        Assert.Equal(BpmnDecisionNavigationStatus.Stale, result.Status);
        Assert.Null(result.Resolution);
        Assert.Null(navigator.LastRequest);
    }

    [Fact]
    public async Task CancellationPreventsNavigationEvenIfResolverIgnoresIt()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var resolver = new DelayedResolver();
        var navigator = new RecordingNavigator();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var pending = new BpmnDecisionNavigationService(resolver, navigator)
            .OpenAsync(request, new("zeebe", "NewDecision"), cancellation.Token);
        cancellation.Cancel();
        resolver.Response.SetResult(BpmnDecisionResolution.FromCandidates([DecisionTestDocuments.Decision]));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Null(navigator.LastRequest);
    }

    [Fact]
    public async Task CancelledSearchDoesNotExposeAResultFromAnIgnoringCatalog()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var catalog = new DelayedCatalog();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var pending = new BpmnDecisionCatalogAccess(catalog, new BpmnDecisionCatalogIndex([]))
            .SearchAsync(request, new(), cancellation.Token);
        cancellation.Cancel();
        catalog.Response.SetResult(BpmnDecisionCatalogResult.FromDecisions([DecisionTestDocuments.Decision]));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task NavigationDoesNotOpenAmbiguousOrForbiddenDecisions()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(scope.Instance.Session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var navigator = new RecordingNavigator();
        var resolver = new FailureResolver(BpmnDecisionLookupStatus.Ambiguous);

        var result = await new BpmnDecisionNavigationService(resolver, navigator)
            .OpenAsync(request, new("zeebe", "NewDecision"), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionNavigationStatus.NotOpened, result.Status);
        Assert.Equal(BpmnDecisionLookupStatus.Ambiguous, result.Resolution!.Status);
        Assert.Null(navigator.LastRequest);
    }

    [Fact]
    public async Task GuardedSelectionAppliesOneUndoStepAndCannotReuseStaleCapture()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var original = session.EditedDocument;
        var service = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter());

        var result = await scope.InvokeAsync(() => service.ApplySelectionAsync(request, ZeebeDecisionBinding.Id,
            DecisionTestDocuments.Decision, new ZeebeDecisionBinding(ResultVariable: "answer", BindingType: "deployment")));
        var stale = await scope.InvokeAsync(() => service.ApplySelectionAsync(request, ZeebeDecisionBinding.Id,
            DecisionTestDocuments.Decision, new ZeebeDecisionBinding(ResultVariable: "other")));

        Assert.Equal(BpmnDecisionEditStatus.Applied, result.Status);
        Assert.Equal(BpmnDecisionEditStatus.Stale, stale.Status);
        Assert.True(session.CanUndo);
        await scope.InvokeAsync(session.UndoAsync);
        Assert.Same(original, session.EditedDocument);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task PreparedPlanAppliesExactCommandsWithoutReexecutingAdapter()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session, "revision-1");
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var adapter = new CountingAdapter();
        var service = DecisionTestDocuments.Service(adapter);
        var original = session.EditedDocument;

        var plan = service.PrepareSelection(request.Document, request.ElementId,
            Camunda7DecisionBinding.Id, DecisionTestDocuments.Decision);
        Assert.Equal(BpmnDecisionBindingPlanStatus.Ready, plan.Status);
        Assert.Equal(1, adapter.ValidationCount);
        Assert.Equal(1, adapter.CommandCount);
        var result = await scope.InvokeAsync(() => service.ApplyPreparedAsync(request, plan));

        Assert.Equal(BpmnDecisionEditStatus.Applied, result.Status);
        Assert.Equal(1, adapter.ValidationCount);
        Assert.Equal(1, adapter.CommandCount);
        Assert.Equal("NewDecision", Assert.IsType<Camunda7DecisionBinding>(
            adapter.Read(session.EditedDocument!.FindFlowNode(DecisionTestDocuments.TaskId)!)).DecisionRef);
        await scope.InvokeAsync(session.UndoAsync);
        Assert.Same(original, session.EditedDocument);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public async Task PreparedPlanCannotApplyToDifferentSelectionOrDocument()
    {
        var scope = Open();
        await Select(scope, DecisionTestDocuments.TaskId);
        var session = scope.Instance.Session;
        using var guard = new BpmnDecisionRequestGuard(session);
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var service = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter());
        var wrongTask = service.Prepare(request.Document, DecisionTestDocuments.OtherTaskId,
            new Camunda7DecisionBinding("decision"));
        var wrongDocument = service.Prepare(DecisionTestDocuments.Create(), DecisionTestDocuments.TaskId,
            new Camunda7DecisionBinding("decision"));

        var taskResult = await scope.InvokeAsync(() => service.ApplyPreparedAsync(request, wrongTask));
        var documentResult = await scope.InvokeAsync(() => service.ApplyPreparedAsync(request, wrongDocument));

        Assert.Equal(BpmnDecisionEditStatus.Stale, taskResult.Status);
        Assert.Equal(BpmnDecisionEditStatus.Stale, documentResult.Status);
        Assert.False(session.CanUndo);
        Assert.Same(request.Document, session.EditedDocument);
    }

    [Fact]
    public async Task PreparedPlanRejectsStaleAndReadOnlyContexts()
    {
        var editable = Open();
        await Select(editable, DecisionTestDocuments.TaskId);
        using var guard = new BpmnDecisionRequestGuard(editable.Instance.Session, "one");
        var request = Assert.IsType<BpmnDecisionRequest>(guard.Capture());
        var service = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter());
        var plan = service.Prepare(request.Document, request.ElementId, new Camunda7DecisionBinding("decision"));
        guard.SetSourceRevision("two");

        var stale = await editable.InvokeAsync(() => service.ApplyPreparedAsync(request, plan));
        Assert.Equal(BpmnDecisionEditStatus.Stale, stale.Status);
        Assert.False(editable.Instance.Session.CanUndo);

        var readOnly = Open(readOnly: true);
        await Select(readOnly, DecisionTestDocuments.TaskId);
        using var readOnlyGuard = new BpmnDecisionRequestGuard(readOnly.Instance.Session);
        var readOnlyRequest = Assert.IsType<BpmnDecisionRequest>(readOnlyGuard.Capture());
        var readOnlyPlan = service.Prepare(readOnlyRequest.Document, readOnlyRequest.ElementId, new Camunda7DecisionBinding("decision"));
        var rejected = await readOnly.InvokeAsync(() => service.ApplyPreparedAsync(readOnlyRequest, readOnlyPlan));

        Assert.Equal(BpmnDecisionEditStatus.ReadOnly, rejected.Status);
        Assert.False(readOnly.Instance.Session.CanUndo);
    }

    private IRenderedComponent<BpmnEditorScope> Open(bool readOnly = false)
    {
        var document = DecisionTestDocuments.Create();
        return Render<BpmnEditorScope>(parameters => parameters
            .Add(scope => scope.Document, document)
            .Add(scope => scope.IsReadOnly, readOnly));
    }

    private static Task Select(IRenderedComponent<BpmnEditorScope> scope, params string[] ids) =>
        scope.InvokeAsync(() => scope.Instance.Session.SetSelectionAsync(ids));

    private sealed class DelayedCatalog : IBpmnDecisionCatalog
    {
        public TaskCompletionSource<BpmnDecisionCatalogResult> Response { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default) =>
            Response.Task;
    }

    private sealed class DelayedResolver : IBpmnDecisionResolver
    {
        public TaskCompletionSource<BpmnDecisionResolution> Response { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default) =>
            Response.Task;
    }

    private sealed class FailureResolver(BpmnDecisionLookupStatus status) : IBpmnDecisionResolver
    {
        public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default) =>
            Task.FromResult(BpmnDecisionResolution.Failure(status));
    }

    private sealed class RecordingNavigator : IBpmnDecisionNavigator
    {
        public BpmnDecisionNavigationRequest? LastRequest { get; private set; }

        public Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.CompletedTask;
        }
    }

    private sealed class CountingAdapter : IBpmnDecisionBindingAdapter
    {
        private readonly Camunda7DecisionBindingAdapter _inner = new();

        public int ValidationCount { get; private set; }
        public int CommandCount { get; private set; }
        public string ProfileId => _inner.ProfileId;
        public BpmnExtensionSchema ExtensionSchema => _inner.ExtensionSchema;

        public BpmnDecisionBinding Read(BpmnFlowNode task) => _inner.Read(task);
        public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision) =>
            _inner.WithDecision(binding, decision);

        public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            ValidationCount++;
            return _inner.Validate(task, binding);
        }

        public IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            CommandCount++;
            return _inner.CreateCommands(task, binding);
        }
    }
}
