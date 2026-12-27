namespace Hasseware.Bpmn.Simulation;

/// <summary>Thrown when a replayed transition asks the host something its recording did not answer.</summary>
/// <remarks>
/// A replay is only possible against the same document, Process and options the transitions were
/// recorded with. A mismatch means one of them changed.
/// </remarks>
public sealed class SimulationReplayException : Exception
{
    /// <summary>Creates the exception.</summary>
    public SimulationReplayException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What diverged.</param>
    public SimulationReplayException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">What diverged.</param>
    /// <param name="innerException">The underlying failure.</param>
    public SimulationReplayException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
