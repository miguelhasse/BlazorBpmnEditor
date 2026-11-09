namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionCatalogTests
{
    private static readonly BpmnDecisionReference First = new("doc:one", "urn:first", "ship", "Shipping", "revision-a");
    private static readonly BpmnDecisionReference Second = new("doc:two", "urn:second", "ship", "Alternate", "revision-b");
    private static readonly BpmnDecisionReference Third = new("doc:one", "urn:first", "price", "Pricing", "revision-a");

    [Fact]
    public async Task IndexResolvesCollisionsOnlyWithSufficientOpaqueLocation()
    {
        var index = new BpmnDecisionCatalogIndex([First, Second, Third]);

        var ambiguous = await index.ResolveAsync(new("zeebe", "ship"), TestContext.Current.CancellationToken);
        var byDocument = await index.ResolveAsync(new("zeebe", "ship", DocumentId: "doc:two"), TestContext.Current.CancellationToken);
        var byNamespace = await index.ResolveAsync(new("zeebe", "ship", ModelNamespace: "urn:first"), TestContext.Current.CancellationToken);
        var missing = await index.ResolveAsync(new("zeebe", "ship", DocumentId: "absent"), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Ambiguous, ambiguous.Status);
        Assert.Null(ambiguous.Decision);
        Assert.Equal([First, Second], ambiguous.Candidates);
        Assert.Same(Second, byDocument.Decision);
        Assert.Same(First, byNamespace.Decision);
        Assert.Equal(BpmnDecisionLookupStatus.Missing, missing.Status);
        Assert.Empty(missing.Candidates);
    }

    [Fact]
    public async Task IndexSearchesAuthorizedSnapshotWithoutInterpretingHostIds()
    {
        var index = new BpmnDecisionCatalogIndex([First, Second, Third]);

        var all = await index.SearchAsync(new(), TestContext.Current.CancellationToken);
        var named = await index.SearchAsync(new(SearchText: "SHIP", DocumentId: "doc:one"), TestContext.Current.CancellationToken);
        var byNamespace = await index.SearchAsync(new(ModelNamespace: "urn:second"), TestContext.Current.CancellationToken);
        var missing = await index.SearchAsync(new(SearchText: "missing"), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Found, all.Status);
        Assert.Equal(3, all.Decisions.Count);
        Assert.Same(First, Assert.Single(named.Decisions));
        Assert.Same(Second, Assert.Single(byNamespace.Decisions));
        Assert.Equal(BpmnDecisionLookupStatus.Missing, missing.Status);
    }

    [Fact]
    public async Task IndexDoesNotResolveDynamicReferencesAsLiteralIds()
    {
        var index = new BpmnDecisionCatalogIndex([First]);

        var zeebe = await index.ResolveAsync(new("zeebe", "ship", Binding: new ZeebeDecisionBinding("= ship", "result")), TestContext.Current.CancellationToken);
        var camunda = await index.ResolveAsync(new("camunda7", "ship", Binding: new Camunda7DecisionBinding("${ship}")), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, zeebe.Status);
        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, camunda.Status);
        Assert.Null(zeebe.Decision);
        Assert.Null(camunda.Decision);
    }

    [Theory]
    [InlineData(BpmnDecisionLookupStatus.Missing)]
    [InlineData(BpmnDecisionLookupStatus.Ambiguous)]
    [InlineData(BpmnDecisionLookupStatus.Forbidden)]
    [InlineData(BpmnDecisionLookupStatus.Unavailable)]
    public void ResolutionFailureNeverExposesASelection(BpmnDecisionLookupStatus status)
    {
        var resolution = BpmnDecisionResolution.Failure(status, "host detail");

        Assert.Equal(status, resolution.Status);
        Assert.Equal("host detail", resolution.Detail);
        Assert.Null(resolution.Decision);
        Assert.Empty(resolution.Candidates);
    }

    [Fact]
    public async Task CancelledCatalogOperationsHonorCancellation()
    {
        var index = new BpmnDecisionCatalogIndex([First]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => index.SearchAsync(new(), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => index.ResolveAsync(new("zeebe", "ship"), cancellation.Token));
    }
}
