namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>An evaluator that never knows a value, so every condition becomes a host decision.</summary>
public sealed class NullSimulationExpressionEvaluator : ISimulationExpressionEvaluator
{
    /// <summary>The shared instance.</summary>
    public static NullSimulationExpressionEvaluator Instance { get; } = new();

    /// <inheritdoc />
    public SimulationExpressionResult Evaluate(SimulationExpressionContext context) =>
        SimulationExpressionResult.Unknown("Expression evaluation is disabled.");
}
