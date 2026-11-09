namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Lists decisions the current host user may inspect.</summary>
public interface IBpmnDecisionCatalog
{
    /// <summary>Searches the catalog without loading or executing a DMN document.</summary>
    public Task<BpmnDecisionCatalogResult> SearchAsync(BpmnDecisionCatalogQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Resolves an engine reference to an authorized source decision.</summary>
public interface IBpmnDecisionResolver
{
    /// <summary>Returns an explicit resolution outcome; ambiguity must not select the first candidate.</summary>
    public Task<BpmnDecisionResolution> ResolveAsync(BpmnDecisionLookup lookup, CancellationToken cancellationToken = default);
}
