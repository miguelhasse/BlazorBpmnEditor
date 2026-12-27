using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Resolves Call Activity targets to Processes declared in the calling document or in a fixed set
/// of additional documents.
/// </summary>
/// <remarks>
/// Matches a Process id first, then the local name of a namespace-qualified reference, searching
/// the calling document before the additional documents in the order given. Global Tasks are not
/// Processes and never resolve.
/// </remarks>
/// <param name="additionalDocuments">Documents searched after the calling document.</param>
public sealed class DocumentSimulationProcessResolver(params IEnumerable<BpmnDocument> additionalDocuments) : ISimulationProcessResolver
{
    private readonly BpmnDocument[] _documents = [.. additionalDocuments];

    /// <summary>A resolver that searches only the calling document.</summary>
    public static DocumentSimulationProcessResolver CallingDocumentOnly { get; } = new();

    /// <inheritdoc />
    public SimulationProcessResolution? Resolve(SimulationProcessRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var localName = request.CallActivity.CalledElementQName?.LocalName;
        foreach (var document in (IEnumerable<BpmnDocument>)[request.CallingDocument, .. _documents])
        {
            var process = document.Processes.FirstOrDefault(p => string.Equals(p.Id, request.CalledElement, StringComparison.Ordinal))
                ?? (localName is null ? null : document.Processes.FirstOrDefault(p => string.Equals(p.Id, localName, StringComparison.Ordinal)));
            if (process is not null)
            {
                return new SimulationProcessResolution(document, process.Id);
            }
        }

        return null;
    }
}
