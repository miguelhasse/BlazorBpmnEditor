using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>What an activity handler decided for one activity instance.</summary>
/// <param name="Kind">How the activity proceeds.</param>
public sealed record SimulationActivityOutcome(SimulationActivityOutcomeKind Kind)
{
    /// <summary>Variables written on completion, for <see cref="SimulationActivityOutcomeKind.Complete"/> and <see cref="SimulationActivityOutcomeKind.Delay"/>.</summary>
    public ImmutableSortedDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>The error code, for <see cref="SimulationActivityOutcomeKind.Fail"/>.</summary>
    public string? ErrorCode { get; init; }

    /// <summary>The virtual delay, for <see cref="SimulationActivityOutcomeKind.Delay"/>.</summary>
    public TimeSpan? Delay { get; init; }

    /// <summary>Wait for the host.</summary>
    public static SimulationActivityOutcome Wait { get; } = new(SimulationActivityOutcomeKind.Wait);

    /// <summary>Complete now.</summary>
    /// <param name="variables">Variables to write, when any.</param>
    /// <returns>The outcome.</returns>
    public static SimulationActivityOutcome Complete(IReadOnlyDictionary<string, JsonElement>? variables = null) =>
        new(SimulationActivityOutcomeKind.Complete) { Variables = SimulationValue.Freeze(variables) };

    /// <summary>Fail with an error code.</summary>
    /// <param name="errorCode">The error code Boundary Error Events match against.</param>
    /// <returns>The outcome.</returns>
    public static SimulationActivityOutcome Fail(string errorCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorCode);
        return new(SimulationActivityOutcomeKind.Fail) { ErrorCode = errorCode };
    }

    /// <summary>Complete after a virtual delay.</summary>
    /// <param name="delay">How far the virtual clock must advance first.</param>
    /// <param name="variables">Variables to write on completion, when any.</param>
    /// <returns>The outcome.</returns>
    public static SimulationActivityOutcome CompleteAfter(TimeSpan delay, IReadOnlyDictionary<string, JsonElement>? variables = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero);
        return new(SimulationActivityOutcomeKind.Delay) { Delay = delay, Variables = SimulationValue.Freeze(variables) };
    }
}
