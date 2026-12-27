using System.Text.Json.Serialization;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>Which host service produced a recorded response.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SimulationHostResponseKind>))]
public enum SimulationHostResponseKind
{
    /// <summary>An <see cref="Hosting.ISimulationActivityHandler"/> outcome.</summary>
    ActivityOutcome,

    /// <summary>An <see cref="Hosting.ISimulationDecisionProvider"/> choice, or its deferral.</summary>
    Decision,

    /// <summary>An <see cref="Hosting.ISimulationExpressionEvaluator"/> result.</summary>
    Expression,

    /// <summary>An <see cref="Hosting.ISimulationTimerResolver"/> due time.</summary>
    Timer,
}
