namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// Evaluates condition, cardinality and loop expressions.
/// </summary>
/// <remarks>
/// Must be free of side effects: the engine may evaluate an expression and discard the result. An
/// evaluator that cannot decide returns <see cref="SimulationExpressionResult.Unknown"/>, which
/// leaves a gateway waiting for a host decision rather than guessing. Results are recorded so
/// replay never evaluates again.
/// </remarks>
public interface ISimulationExpressionEvaluator
{
    /// <summary>Evaluates one expression.</summary>
    /// <param name="context">The expression and its variables.</param>
    /// <returns>Its value, or why there is none.</returns>
    public SimulationExpressionResult Evaluate(SimulationExpressionContext context);
}
