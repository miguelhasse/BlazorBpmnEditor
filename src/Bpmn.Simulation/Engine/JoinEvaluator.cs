namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Synchronization rules for joining gateways, shared by execution and status computation.</summary>
internal static class JoinEvaluator
{
    public static List<SimulationToken> WaitingAt(IReadOnlyDictionary<long, SimulationToken> tokens, long scopeId, string nodeId) =>
        [.. tokens.Values
            .Where(token => token.ScopeId == scopeId && token.State == SimulationTokenState.WaitingAtJoin
                && string.Equals(token.NodeId, nodeId, StringComparison.Ordinal))
            .OrderBy(token => token.Id)];

    /// <summary>
    /// Finds the earliest token waiting at an inclusive join that may fire now.
    /// </summary>
    /// <remarks>
    /// An inclusive join fires once no other token of the same scope instance sits on a node from
    /// which the join can still be reached. Tokens held by activities count as sitting on the
    /// activity, which is how work inside Sub-Processes and loops holds a join in the enclosing
    /// scope. Tokens at the join itself never hold it, so a loop that revisits the join is judged
    /// per arrival rather than deadlocking against itself.
    /// </remarks>
    public static long? FindFireableInclusiveJoin(
        GraphRegistry registry,
        IReadOnlyDictionary<long, SimulationToken> tokens,
        IReadOnlyDictionary<long, SimulationScope> scopes)
    {
        var checkedJoins = new HashSet<(long ScopeId, string NodeId)>();
        foreach (var waiting in tokens.Values.Where(token => token.State == SimulationTokenState.WaitingAtJoin).OrderBy(token => token.Id))
        {
            if (!checkedJoins.Add((waiting.ScopeId, waiting.NodeId)) || !scopes.TryGetValue(waiting.ScopeId, out var scope))
            {
                continue;
            }

            var node = registry.Get(scope.GraphKey).Node(waiting.NodeId);
            if (node.Kind != ExecutionNodeKind.InclusiveGateway || node.Upstream is not { } upstream)
            {
                continue;
            }

            var held = tokens.Values.Any(token => token.ScopeId == waiting.ScopeId
                && !(token.State == SimulationTokenState.WaitingAtJoin && string.Equals(token.NodeId, node.Id, StringComparison.Ordinal))
                && upstream.Contains(token.NodeId));
            if (!held)
            {
                return waiting.Id;
            }
        }

        return null;
    }
}
