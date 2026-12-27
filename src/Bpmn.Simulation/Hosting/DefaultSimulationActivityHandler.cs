using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// The built-in activity handler: performs no side effects and never executes scripts.
/// </summary>
/// <remarks>
/// User, Manual and Receive Tasks wait for the host. Every other Task type completes immediately
/// without writing variables: a Service Task calls no service, a Script Task runs no script and a
/// Business Rule Task evaluates no decision.
/// </remarks>
public sealed class DefaultSimulationActivityHandler : ISimulationActivityHandler
{
    /// <summary>The shared instance.</summary>
    public static DefaultSimulationActivityHandler Instance { get; } = new();

    /// <inheritdoc />
    public ValueTask<SimulationActivityOutcome> HandleAsync(SimulationActivityContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var outcome = context.Element.Type is BpmnFlowNodeType.UserTask or BpmnFlowNodeType.ManualTask or BpmnFlowNodeType.ReceiveTask
            ? SimulationActivityOutcome.Wait
            : SimulationActivityOutcome.Complete();
        return ValueTask.FromResult(outcome);
    }
}
