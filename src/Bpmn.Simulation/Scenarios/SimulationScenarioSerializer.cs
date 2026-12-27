using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Scenarios;

/// <summary>Reads and writes <see cref="SimulationScenario"/> JSON with trimming-safe, source-generated metadata.</summary>
public static class SimulationScenarioSerializer
{
    /// <summary>Serializes a scenario to indented camel-case JSON.</summary>
    /// <param name="scenario">The scenario.</param>
    /// <returns>The JSON text.</returns>
    public static string Serialize(SimulationScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        return JsonSerializer.Serialize(scenario, SimulationJsonContext.Default.SimulationScenario);
    }

    /// <summary>Deserializes a scenario and checks its version.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The scenario.</returns>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    /// <exception cref="NotSupportedException">The scenario version is not <see cref="SimulationScenario.CurrentVersion"/>.</exception>
    public static SimulationScenario Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var scenario = JsonSerializer.Deserialize(json, SimulationJsonContext.Default.SimulationScenario)
            ?? throw new JsonException("The JSON holds no scenario.");
        if (scenario.Version != SimulationScenario.CurrentVersion)
        {
            throw new NotSupportedException($"Scenario version {scenario.Version} is not supported; expected {SimulationScenario.CurrentVersion}.");
        }

        return scenario;
    }
}
