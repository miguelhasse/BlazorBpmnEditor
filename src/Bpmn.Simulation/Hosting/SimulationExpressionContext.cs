using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>An expression the engine needs a value for.</summary>
/// <param name="Expression">The expression body as written in the document.</param>
/// <param name="Language">The declared expression language, when any.</param>
/// <param name="Purpose">What the value is used for.</param>
/// <param name="ElementId">The element that declares the expression.</param>
/// <param name="Variables">The variables visible where it is evaluated.</param>
public sealed record SimulationExpressionContext(
    string Expression,
    string? Language,
    SimulationExpressionPurpose Purpose,
    string ElementId,
    ImmutableSortedDictionary<string, JsonElement> Variables);
