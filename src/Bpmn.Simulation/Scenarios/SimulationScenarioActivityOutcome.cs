using System.Collections.Immutable;
using System.Text.Json;

using Hasseware.Bpmn.Simulation.Hosting;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>
/// A scripted outcome for the next execution of an activity: a User Task result, a mocked Service Task
/// response, a failure, or a simulated duration.
/// </summary>
/// <param name="ElementId">The activity element.</param>
/// <param name="Kind">The outcome.</param>
public sealed record SimulationScenarioActivityOutcome(string ElementId, SimulationActivityOutcomeKind Kind)
{
    /// <summary>Gets the output variables of a completing outcome.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>Gets the error code of a <see cref="SimulationActivityOutcomeKind.Fail"/> outcome.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>Gets the simulated duration of a <see cref="SimulationActivityOutcomeKind.Delay"/> outcome.</summary>
    public TimeSpan? Delay { get; init; }

    /// <summary>Converts the scripted outcome into a handler outcome.</summary>
    /// <returns>The equivalent <see cref="SimulationActivityOutcome"/>.</returns>
    public SimulationActivityOutcome ToOutcome() => Kind switch
    {
        SimulationActivityOutcomeKind.Wait => SimulationActivityOutcome.Wait,
        SimulationActivityOutcomeKind.Fail => SimulationActivityOutcome.Fail(ErrorCode ?? "error"),
        SimulationActivityOutcomeKind.Delay => SimulationActivityOutcome.CompleteAfter(Delay ?? TimeSpan.Zero, Variables),
        _ => SimulationActivityOutcome.Complete(Variables),
    };
}
