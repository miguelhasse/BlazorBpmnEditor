using System.Collections.Immutable;

using Hasseware.Bpmn.Simulation.Hosting;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.Bpmn.Simulation.Engine;

/// <summary>Consults the configured host services and records every answer.</summary>
/// <remarks>
/// A service that throws is recorded as a failure and faults the transition: an exception in host
/// code must never leave the instance half-updated, and replay must reproduce the same fault.
/// </remarks>
internal sealed class LiveHostGateway(SimulationOptions options) : IHostGateway
{
    private readonly List<SimulationHostResponse> _responses = [];

    public ImmutableArray<SimulationHostResponse> Responses => [.. _responses];

    public async ValueTask<SimulationActivityOutcome> HandleActivityAsync(SimulationActivityContext context, CancellationToken cancellationToken)
    {
        SimulationActivityOutcome outcome;
        try
        {
            outcome = await options.ActivityHandler.HandleAsync(context, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException("The activity handler returned no outcome.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw Fail(SimulationHostResponseKind.ActivityOutcome, context.Element.Id, exception);
        }

        _responses.Add(new SimulationHostResponse(SimulationHostResponseKind.ActivityOutcome, context.Element.Id) { Outcome = outcome });
        return outcome;
    }

    public async ValueTask<ImmutableArray<string>?> DecideAsync(SimulationDecisionContext context, CancellationToken cancellationToken)
    {
        ImmutableArray<string>? flows;
        try
        {
            var choice = await options.DecisionProvider.DecideAsync(context, cancellationToken).ConfigureAwait(false);
            flows = choice is null ? null : [.. choice];
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw Fail(SimulationHostResponseKind.Decision, context.Element.Id, exception);
        }

        _responses.Add(new SimulationHostResponse(SimulationHostResponseKind.Decision, context.Element.Id) { FlowIds = flows });
        return flows;
    }

    public SimulationExpressionResult Evaluate(SimulationExpressionContext context)
    {
        SimulationExpressionResult result;
        try
        {
            result = options.ExpressionEvaluator.Evaluate(context)
                ?? throw new InvalidOperationException("The expression evaluator returned no result.");
        }
        catch (Exception exception)
        {
            throw Fail(SimulationHostResponseKind.Expression, context.ElementId, exception);
        }

        _responses.Add(new SimulationHostResponse(SimulationHostResponseKind.Expression, context.ElementId)
        {
            IsKnown = result.IsKnown,
            Value = result.IsKnown ? result.Value.Clone() : null,
            Detail = result.IsKnown ? context.Expression : result.Reason,
        });
        return result;
    }

    public DateTimeOffset? ResolveTimer(SimulationTimerContext context)
    {
        DateTimeOffset? due;
        try
        {
            due = options.TimerResolver.Resolve(context);
        }
        catch (Exception exception)
        {
            throw Fail(SimulationHostResponseKind.Timer, context.ElementId, exception);
        }

        _responses.Add(new SimulationHostResponse(SimulationHostResponseKind.Timer, context.ElementId) { DueAt = due });
        return due;
    }

    private SimulationFaultException Fail(SimulationHostResponseKind kind, string elementId, Exception exception)
    {
        _responses.Add(new SimulationHostResponse(kind, elementId) { Failure = exception.Message });
        return HostFailure(kind, elementId, exception.Message);
    }

    internal static SimulationFaultException HostFailure(SimulationHostResponseKind kind, string elementId, string message) =>
        new(new SimulationDiagnostic(
            SimulationDiagnosticCodes.HostFailure,
            SimulationDiagnosticSeverity.Error,
            $"The {kind} host service failed for '{elementId}': {message}",
            elementId));
}
