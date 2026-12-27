using System.Globalization;
using System.Xml;

namespace Hasseware.Bpmn.Simulation.Hosting;

/// <summary>
/// The built-in timer resolver for literal ISO 8601 timer expressions.
/// </summary>
/// <remarks>
/// <c>timeDuration</c> accepts an ISO 8601 duration such as <c>PT15M</c>, due that long after the
/// virtual clock. <c>timeDate</c> accepts an ISO 8601 date and time, due then or immediately if it
/// has already passed. Cycles and expressions that reference variables return
/// <see langword="null"/>, which the engine reports as unsupported rather than approximating.
/// </remarks>
public sealed class Iso8601SimulationTimerResolver : ISimulationTimerResolver
{
    /// <summary>The shared instance.</summary>
    public static Iso8601SimulationTimerResolver Instance { get; } = new();

    /// <inheritdoc />
    public DateTimeOffset? Resolve(SimulationTimerContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var expression = context.Definition.Expression?.Trim();
        if (string.IsNullOrEmpty(expression))
        {
            return null;
        }

        switch (context.Definition.ExpressionKind)
        {
            case "timeDuration":
                try
                {
                    var duration = XmlConvert.ToTimeSpan(expression);
                    return duration < TimeSpan.Zero ? null : context.Now + duration;
                }
                catch (FormatException)
                {
                    return null;
                }

            case "timeDate":
                if (DateTimeOffset.TryParse(expression, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                {
                    return date < context.Now ? context.Now : date;
                }

                return null;

            default:
                return null;
        }
    }
}
