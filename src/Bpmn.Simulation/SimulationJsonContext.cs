using System.Text.Json;
using System.Text.Json.Serialization;

using Hasseware.Bpmn.Simulation.Journal;
using Hasseware.Bpmn.Simulation.Scenarios;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Source-generated JSON metadata for snapshots, journals and scenarios.</summary>
/// <remarks>Reflection-free so the package stays trimming- and AOT-compatible.</remarks>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true)]
[JsonSerializable(typeof(bool))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(double))]
[JsonSerializable(typeof(decimal))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(SimulationSnapshot))]
[JsonSerializable(typeof(SimulationTransition))]
[JsonSerializable(typeof(List<SimulationTransition>))]
[JsonSerializable(typeof(List<SimulationJournalEntry>))]
[JsonSerializable(typeof(SimulationScenario))]
internal sealed partial class SimulationJsonContext : JsonSerializerContext;
