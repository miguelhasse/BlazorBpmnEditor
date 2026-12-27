using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>The Process a Call Activity starts.</summary>
/// <param name="Document">The document that declares it. Never modified.</param>
/// <param name="ProcessId">The Process id within <paramref name="Document"/>.</param>
public sealed record SimulationProcessResolution(BpmnDocument Document, string ProcessId);
