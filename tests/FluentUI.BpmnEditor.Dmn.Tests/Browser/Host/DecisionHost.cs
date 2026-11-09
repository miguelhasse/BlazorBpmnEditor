using Hasseware.AspNetCore.Components.Bpmn.Dmn;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Browser.Host;

internal sealed class DecisionHost : IBpmnDecisionCatalog, IBpmnDecisionResolver, IBpmnDecisionNavigator
{
    private static readonly BpmnDecisionReference Decision =
        new("doc-1", "urn:decisions", "Shipping", "Shipping cost", "dmn-r2");

    public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default) =>
        Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision]));

    public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default) =>
        Task.FromResult(BpmnDecisionResolution.FromCandidates([Decision]));

    public Task OpenAsync(BpmnDecisionNavigationRequest request, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
