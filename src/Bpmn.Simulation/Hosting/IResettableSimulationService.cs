namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// A host service with consumable state that the session rewinds on <see cref="SimulationSession.ResetAsync"/>.
/// </summary>
/// <remarks>
/// Scripted decisions and mocked outcomes are consumed in order. Rewinding them on reset is what
/// makes a reset followed by the same commands produce the same journal.
/// </remarks>
public interface IResettableSimulationService
{
    /// <summary>Rewinds every consumed item to the beginning.</summary>
    public void Reset();
}
