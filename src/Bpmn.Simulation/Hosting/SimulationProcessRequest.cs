using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>A Call Activity target the engine needs a Process for.</summary>
/// <param name="CallingDocument">The document that declares the Call Activity.</param>
/// <param name="CallActivity">The Call Activity.</param>
/// <param name="CalledElement">The <c>calledElement</c> reference as declared.</param>
public sealed record SimulationProcessRequest(
    BpmnDocument CallingDocument,
    BpmnFlowNode CallActivity,
    string CalledElement);
