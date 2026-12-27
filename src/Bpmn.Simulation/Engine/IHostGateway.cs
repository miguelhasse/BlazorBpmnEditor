using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>How a transition consults the host: live and recorded, or from a recording.</summary>
internal interface IHostGateway
{
    public ImmutableArray<SimulationHostResponse> Responses { get; }

    public ValueTask<SimulationActivityOutcome> HandleActivityAsync(SimulationActivityContext context, CancellationToken cancellationToken);

    public ValueTask<ImmutableArray<string>?> DecideAsync(SimulationDecisionContext context, CancellationToken cancellationToken);

    public SimulationExpressionResult Evaluate(SimulationExpressionContext context);

    public DateTimeOffset? ResolveTimer(SimulationTimerContext context);
}
