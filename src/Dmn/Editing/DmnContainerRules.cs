using System.Text.Json;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Evaluates shared live-container constraints after geometric facts have been resolved.</summary>
public static class DmnContainerRules
{
    private static readonly JsonElement[] Rules = Load();

    /// <summary>Returns the first violated constraint, or null when placement is valid.</summary>
    public static DmnEditResult? Check(bool ambiguous, bool inputInside, bool collapsed, bool invalidBounds)
    {
        var facts = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["container.ambiguous"] = ambiguous,
            ["container.inputInside"] = inputInside,
            ["container.collapsed"] = collapsed,
            ["container.invalidBounds"] = invalidBounds,
        };
        foreach (var rule in Rules)
        {
            if (DmnRelationshipRules.Evaluate(rule.GetProperty("predicate"), facts))
                return DmnEditResult.Reject(rule.GetProperty("code").GetString()!, rule.GetProperty("message").GetString()!);
        }
        return null;
    }

    private static JsonElement[] Load()
    {
        using var stream = typeof(DmnContainerRules).Assembly.GetManifestResourceStream(
            "Hasseware.AspNetCore.Components.Dmn.dmn-rules.json")!;
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("rules").EnumerateArray()
            .Where(rule => rule.GetProperty("scope").GetString() == "liveContainer")
            .Select(rule => rule.Clone()).ToArray();
    }
}
