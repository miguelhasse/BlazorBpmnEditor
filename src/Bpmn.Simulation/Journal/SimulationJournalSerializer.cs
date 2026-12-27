using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Journal;

/// <summary>
/// Reads and writes recorded timelines as JSON, so a simulation can be stored and later replayed with
/// <see cref="SimulationSession.RestoreAsync"/> without any host service.
/// </summary>
public static class SimulationJournalSerializer
{
    /// <summary>Serializes recorded transitions.</summary>
    /// <param name="transitions">The transitions, in order.</param>
    /// <returns>The JSON text.</returns>
    public static string Serialize(IEnumerable<SimulationTransition> transitions)
    {
        ArgumentNullException.ThrowIfNull(transitions);
        return JsonSerializer.Serialize([.. transitions], SimulationJsonContext.Default.ListSimulationTransition);
    }

    /// <summary>Deserializes recorded transitions.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The transitions, in order.</returns>
    /// <exception cref="JsonException">The JSON is malformed.</exception>
    public static IReadOnlyList<SimulationTransition> Deserialize(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        return JsonSerializer.Deserialize(json, SimulationJsonContext.Default.ListSimulationTransition)
            ?? throw new JsonException("The JSON holds no transitions.");
    }

    /// <summary>Serializes a snapshot.</summary>
    /// <param name="snapshot">The snapshot.</param>
    /// <returns>The JSON text.</returns>
    public static string Serialize(SimulationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot, SimulationJsonContext.Default.SimulationSnapshot);
    }
}
