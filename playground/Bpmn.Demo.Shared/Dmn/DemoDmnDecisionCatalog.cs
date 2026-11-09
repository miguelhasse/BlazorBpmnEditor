using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Bpmn.Demo.Shared.Dmn;

/// <summary>Catalogs the saved source of the page-lifetime DMN sample, not deployed decisions.</summary>
public sealed class DemoDmnDecisionCatalog : IBpmnDecisionCatalog, IBpmnDecisionResolver
{
    private readonly IDmnDocumentHost _host;
    private readonly string _documentId;

    public DemoDmnDecisionCatalog(IDmnDocumentHost host, string documentId)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentId);
        _host = host;
        _documentId = documentId;
    }

    public async Task<BpmnDecisionCatalogResult> SearchAsync(
        BpmnDecisionCatalogQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        var snapshot = await ReadCatalogAsync(cancellationToken).ConfigureAwait(false);
        return snapshot.Index is { } index
            ? await index.SearchAsync(query, cancellationToken).ConfigureAwait(false)
            : snapshot.Status == BpmnDecisionLookupStatus.Missing
                ? BpmnDecisionCatalogResult.FromDecisions([])
                : BpmnDecisionCatalogResult.Failure(snapshot.Status, snapshot.Detail);
    }

    public async Task<BpmnDecisionResolution> ResolveAsync(
        BpmnDecisionLookup lookup,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        cancellationToken.ThrowIfCancellationRequested();
        if (!SupportsSourceLookup(lookup))
        {
            return BpmnDecisionResolution.Failure(BpmnDecisionLookupStatus.Unavailable,
                "The demo does not resolve dynamic, tenant-specific, or deployment-version bindings.");
        }

        var snapshot = await ReadCatalogAsync(cancellationToken).ConfigureAwait(false);
        return snapshot.Index is { } index
            ? await index.ResolveAsync(lookup, cancellationToken).ConfigureAwait(false)
            : BpmnDecisionResolution.Failure(snapshot.Status, snapshot.Detail);
    }

    private async Task<CatalogSnapshot> ReadCatalogAsync(CancellationToken cancellationToken)
    {
        var result = await DmnDocumentHosting.OpenAsync(_host, _documentId, cancellationToken).ConfigureAwait(false);
        if (result.Status != DmnDocumentReadStatus.Found)
        {
            var status = result.Status switch
            {
                DmnDocumentReadStatus.NotFound => BpmnDecisionLookupStatus.Missing,
                DmnDocumentReadStatus.Forbidden => BpmnDecisionLookupStatus.Forbidden,
                _ => BpmnDecisionLookupStatus.Unavailable,
            };
            return new CatalogSnapshot(null, status, result.Detail);
        }

        try
        {
            var document = DmnXmlReader.Read(result.Content!.Value).Document;
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(document.Definitions.Namespace))
            {
                return new CatalogSnapshot(null, BpmnDecisionLookupStatus.Unavailable, "The saved DMN model has no namespace.");
            }

            var decisions = document.DrgElements.OfType<DmnDecision>().ToArray();
            if (decisions.Any(decision => string.IsNullOrWhiteSpace(decision.Id)))
            {
                return new CatalogSnapshot(null, BpmnDecisionLookupStatus.Unavailable, "A saved decision has no ID.");
            }

            var entries = decisions.Select(decision => new BpmnDecisionReference(
                _documentId, document.Definitions.Namespace, decision.Id!, decision.Name, result.Revision));
            return new CatalogSnapshot(new BpmnDecisionCatalogIndex(entries), BpmnDecisionLookupStatus.Found, null);
        }
        catch (DmnXmlException exception)
        {
            return new CatalogSnapshot(null, BpmnDecisionLookupStatus.Unavailable, exception.Message);
        }
    }

    private static bool SupportsSourceLookup(BpmnDecisionLookup lookup)
    {
        if (lookup.Binding is null) return lookup.ProfileId is Camunda7DecisionBinding.Id or ZeebeDecisionBinding.Id;
        if (!string.Equals(lookup.ProfileId, lookup.Binding.ProfileId, StringComparison.Ordinal)
            || !string.Equals(lookup.DecisionId, lookup.Binding.DecisionReference, StringComparison.Ordinal)
            || lookup.Binding.IsDynamicReference) return false;
        return lookup.Binding switch
        {
            Camunda7DecisionBinding binding => binding.EffectiveBinding == "latest"
                && binding.DecisionRefTenantId is null,
            ZeebeDecisionBinding binding => binding.EffectiveBinding == "latest",
            _ => false,
        };
    }

    private sealed record CatalogSnapshot(
        BpmnDecisionCatalogIndex? Index,
        BpmnDecisionLookupStatus Status,
        string? Detail);
}
