using System.Collections.Immutable;
using System.Text.Json;

namespace Hasseware.Bpmn.Simulation;

/// <summary>Creates the immutable JSON values the simulation uses for variables.</summary>
/// <remarks>
/// Variables are <see cref="JsonElement"/> values: immutable, serializable without reflection, and
/// independent of any CLR type a host might use, which keeps scenarios and journals portable.
/// </remarks>
public static class SimulationValue
{
    /// <summary>The JSON <c>null</c> value.</summary>
    public static JsonElement Null { get; } = Parse("null");

    /// <summary>A boolean value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement From(bool value) => JsonSerializer.SerializeToElement(value, SimulationJsonContext.Default.Boolean);

    /// <summary>An integer value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement From(long value) => JsonSerializer.SerializeToElement(value, SimulationJsonContext.Default.Int64);

    /// <summary>A floating-point value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement From(double value) => JsonSerializer.SerializeToElement(value, SimulationJsonContext.Default.Double);

    /// <summary>A decimal value.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement From(decimal value) => JsonSerializer.SerializeToElement(value, SimulationJsonContext.Default.Decimal);

    /// <summary>A string value, or <c>null</c>.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement From(string? value) => value is null
        ? Null
        : JsonSerializer.SerializeToElement(value, SimulationJsonContext.Default.String);

    /// <summary>Parses a JSON text into a detached value.</summary>
    /// <param name="json">The JSON text.</param>
    /// <returns>The JSON value.</returns>
    public static JsonElement Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }

    /// <summary>Copies variables into an ordinal, immutable, detached dictionary.</summary>
    /// <param name="variables">The variables, when any.</param>
    /// <returns>The frozen variables, or <see langword="null"/> when <paramref name="variables"/> is.</returns>
    public static ImmutableSortedDictionary<string, JsonElement>? Freeze(IReadOnlyDictionary<string, JsonElement>? variables)
    {
        if (variables is null)
        {
            return null;
        }

        var builder = ImmutableSortedDictionary.CreateBuilder<string, JsonElement>(StringComparer.Ordinal);
        foreach (var (name, value) in variables)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            builder[name] = value.Clone();
        }

        return builder.ToImmutable();
    }
}
