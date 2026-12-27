using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.Bpmn.Simulation.Hosting;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>
/// The compiled Processes a session may execute: the simulated Process plus every Call Activity
/// target resolved so far.
/// </summary>
/// <remarks>
/// Resolutions are cached for the session's lifetime, so a reset, replay or seek reuses exactly the
/// Processes the original run used.
/// </remarks>
internal sealed class GraphRegistry
{
    private readonly ISimulationProcessResolver _resolver;
    private readonly List<BpmnDocument> _documents = [];
    private readonly Dictionary<string, ExecutionGraph> _graphs = new(StringComparer.Ordinal);
    private readonly Dictionary<(string GraphKey, string NodeId), ExecutionGraph?> _calls = [];
    private readonly Lock _gate = new();

    public GraphRegistry(ExecutionGraph root, ISimulationProcessResolver resolver)
    {
        Root = root;
        _resolver = resolver;
        _documents.Add(root.Document);
        _graphs.Add(root.Key, root);
    }

    public ExecutionGraph Root { get; }

    public ExecutionGraph Get(string key)
    {
        lock (_gate)
        {
            return _graphs[key];
        }
    }

    public ExecutionGraph? ResolveCall(ExecutionGraph caller, ExecutionNode callActivity)
    {
        lock (_gate)
        {
            var cacheKey = (caller.Key, callActivity.Id);
            if (_calls.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            ExecutionGraph? graph = null;
            var resolution = _resolver.Resolve(new SimulationProcessRequest(caller.Document, callActivity.Element, callActivity.Element.CalledElementRef!));
            if (resolution is not null)
            {
                var index = _documents.FindIndex(document => ReferenceEquals(document, resolution.Document));
                if (index < 0)
                {
                    _documents.Add(resolution.Document);
                    index = _documents.Count - 1;
                }

                var key = $"{index.ToString(System.Globalization.CultureInfo.InvariantCulture)}:{resolution.ProcessId}";
                if (!_graphs.TryGetValue(key, out graph))
                {
                    var (built, _) = ExecutionGraphBuilder.Build(resolution.Document, resolution.ProcessId, index.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (built is not null)
                    {
                        _graphs.Add(built.Key, built);
                        graph = built;
                    }
                }
            }

            _calls.Add(cacheKey, graph);
            return graph;
        }
    }
}
