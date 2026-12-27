using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>The value of an expression, or why there is none.</summary>
/// <param name="IsKnown">Whether <see cref="Value"/> holds the expression's value.</param>
/// <param name="Value">The value, when known.</param>
/// <param name="Reason">Why the value is unknown, when it is.</param>
public sealed record SimulationExpressionResult(bool IsKnown, JsonElement Value, string? Reason = null)
{
    /// <summary>A known value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    public static SimulationExpressionResult Known(JsonElement value) => new(true, value.Clone());

    /// <summary>An unknown value.</summary>
    /// <param name="reason">Why the evaluator could not decide.</param>
    /// <returns>The result.</returns>
    public static SimulationExpressionResult Unknown(string reason) => new(false, default, reason);
}
