using Hasseware.Bpmn.Simulation;
using Hasseware.Bpmn.Simulation.Journal;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>One recorded transition on the simulation timeline.</summary>
/// <param name="Number">The transition number; seeking to it shows the state after it.</param>
/// <param name="Input">What caused the transition.</param>
/// <param name="ElementId">The element the transition mainly concerned, when there is one.</param>
/// <param name="Status">The instance status after the transition.</param>
/// <param name="EntryCount">How many journal entries it recorded.</param>
public sealed record BpmnSimulationTimelineEntry(
    long Number,
    SimulationInputKind Input,
    string? ElementId,
    SimulationStatus Status,
    int EntryCount);
