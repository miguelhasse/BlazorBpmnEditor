using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Answers host questions from a recording, in order, without calling any host service.</summary>
internal sealed class ReplayHostGateway(ImmutableArray<SimulationHostResponse> recorded) : IHostGateway
{
    private int _position;

    public ImmutableArray<SimulationHostResponse> Responses => recorded[.._position];

    public ValueTask<SimulationActivityOutcome> HandleActivityAsync(SimulationActivityContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Next(SimulationHostResponseKind.ActivityOutcome, context.Element.Id).Outcome
            ?? throw new SimulationReplayException($"The recording holds no activity outcome for '{context.Element.Id}'."));

    public ValueTask<ImmutableArray<string>?> DecideAsync(SimulationDecisionContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Next(SimulationHostResponseKind.Decision, context.Element.Id).FlowIds);

    public SimulationExpressionResult Evaluate(SimulationExpressionContext context)
    {
        var response = Next(SimulationHostResponseKind.Expression, context.ElementId);
        return response.IsKnown == true && response.Value is { } value
            ? SimulationExpressionResult.Known(value)
            : SimulationExpressionResult.Unknown(response.Detail ?? "Unknown.");
    }

    public DateTimeOffset? ResolveTimer(SimulationTimerContext context) =>
        Next(SimulationHostResponseKind.Timer, context.ElementId).DueAt;

    public void VerifyConsumed()
    {
        if (_position != recorded.Length)
        {
            throw new SimulationReplayException(
                $"The replayed transition consumed {_position} of {recorded.Length} recorded host responses.");
        }
    }

    private SimulationHostResponse Next(SimulationHostResponseKind kind, string elementId)
    {
        if (_position >= recorded.Length)
        {
            throw new SimulationReplayException($"The recording holds no further host response; '{elementId}' asked for {kind}.");
        }

        var response = recorded[_position++];
        if (response.Kind != kind || !string.Equals(response.ElementId, elementId, StringComparison.Ordinal))
        {
            throw new SimulationReplayException(
                $"The recording answered {response.Kind} for '{response.ElementId}' where {kind} for '{elementId}' was asked.");
        }

        if (response.Failure is { } failure)
        {
            throw LiveHostGateway.HostFailure(kind, elementId, failure);
        }

        return response;
    }
}
