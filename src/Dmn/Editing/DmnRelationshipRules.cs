using System.Text.Json;
using Hasseware.AspNetCore.Components.Dmn.Configuration;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Evaluates the shared DMN rule catalog for relationship endpoints.</summary>
public static class DmnRelationshipRules
{
    private const string ResourceName = "Hasseware.AspNetCore.Components.Dmn.dmn-rules.json";
    private static readonly IReadOnlyList<Rule> LiveRules = Load();

    /// <summary>Checks a connection drawn from the required element to the requiring element.</summary>
    /// <param name="kind">The requested relationship kind.</param>
    /// <param name="source">The semantic kind of the connection source.</param>
    /// <param name="target">The semantic kind of the connection target.</param>
    /// <returns>Its owner and reference element, or an explicit catalog reason for refusal.</returns>
    /// <remarks>
    /// The caller must separately check element existence, identities, graph cycles, imported
    /// references, and any geometry; endpoint types alone do not prove a valid edit.
    /// </remarks>
    public static DmnRelationshipCheck Check(
        DmnRelationshipKind kind,
        DmnRelationshipEndpointKind source,
        DmnRelationshipEndpointKind target)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind));
        }

        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(nameof(source));
        }

        if (!Enum.IsDefined(target))
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }

        var facts = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["relationship.kind"] = KindValue(kind),
            ["source.kind"] = EndpointValue(source),
            ["target.kind"] = EndpointValue(target),
        };

        foreach (var rule in LiveRules)
        {
            if (Evaluate(rule.Predicate, facts))
            {
                return new DmnRelationshipCheck(false, null, null, rule.Code, rule.Message)
                {
                    RuleId = rule.Id,
                };
            }
        }

        if (kind == DmnRelationshipKind.Association)
        {
            return new DmnRelationshipCheck(true, DmnRelationshipOwner.Definitions, null);
        }

        var reference = source switch
        {
            DmnRelationshipEndpointKind.Decision => "requiredDecision",
            DmnRelationshipEndpointKind.InputData => "requiredInput",
            DmnRelationshipEndpointKind.BusinessKnowledgeModel or DmnRelationshipEndpointKind.DecisionService => "requiredKnowledge",
            DmnRelationshipEndpointKind.KnowledgeSource => "requiredAuthority",
            _ => throw new InvalidOperationException("The shared rules allowed a requirement with an unsupported source."),
        };

        return new DmnRelationshipCheck(true, DmnRelationshipOwner.Target, reference);
    }

    private static System.Collections.ObjectModel.ReadOnlyCollection<Rule> Load()
    {
        using var stream = typeof(DmnRelationshipRules).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded rule table '{ResourceName}' is missing.");
        using var table = JsonDocument.Parse(stream);
        var generated = DmnRules.All.ToDictionary(rule => rule.Id, StringComparer.Ordinal);
        var rules = new List<Rule>();

        foreach (var entry in table.RootElement.GetProperty("rules").EnumerateArray())
        {
            if (entry.GetProperty("scope").GetString() != "live"
                || !entry.TryGetProperty("predicate", out var predicate))
            {
                continue;
            }

            var id = entry.GetProperty("id").GetString()
                ?? throw new InvalidOperationException("A DMN rule has no id.");
            if (!generated.TryGetValue(id, out var metadata))
            {
                throw new InvalidOperationException($"The generated DMN catalog is missing rule '{id}'.");
            }

            rules.Add(new Rule(metadata.Id, metadata.Code, metadata.Message, predicate.Clone()));
        }

        var coveredKinds = rules
            .Select(rule => generated[rule.Id].RelationshipKind)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var relationshipKind in Enum.GetValues<DmnRelationshipKind>())
        {
            if (!coveredKinds.Contains(KindValue(relationshipKind)))
            {
                throw new InvalidOperationException($"The shared DMN rule table does not cover '{KindValue(relationshipKind)}'.");
            }
        }

        return rules.AsReadOnly();
    }

    internal static bool Evaluate(JsonElement predicate, IReadOnlyDictionary<string, object?> facts)
    {
        var operation = predicate.GetProperty("op").GetString();
        return operation switch
        {
            "and" => Arguments(predicate).All(argument => Evaluate(argument, facts)),
            "or" => Arguments(predicate).Any(argument => Evaluate(argument, facts)),
            "not" => !Evaluate(predicate.GetProperty("arg"), facts),
            "eq" => Same(Fact(facts, predicate, "field"), Value(predicate.GetProperty("value"))),
            "in" => predicate.GetProperty("values").EnumerateArray()
                .Any(value => Same(Fact(facts, predicate, "field"), Value(value))),
            "notIn" => !predicate.GetProperty("values").EnumerateArray()
                .Any(value => Same(Fact(facts, predicate, "field"), Value(value))),
            "exists" => Fact(facts, predicate, "field") is not null,
            "fieldsEqual" => ComparePair(Fact(facts, predicate, "left"), Fact(facts, predicate, "right"), true),
            "fieldsNotEqual" => ComparePair(Fact(facts, predicate, "left"), Fact(facts, predicate, "right"), false),
            _ => throw new InvalidOperationException($"Unknown DMN rule predicate operator '{operation}'."),
        };
    }

    private static List<JsonElement> Arguments(JsonElement predicate)
    {
        var arguments = predicate.GetProperty("args").EnumerateArray().ToList();
        return arguments.Count == 0
            ? throw new InvalidOperationException("A DMN rule predicate requires at least one argument.")
            : arguments;
    }

    private static object? Fact(IReadOnlyDictionary<string, object?> facts, JsonElement predicate, string property) =>
        facts.TryGetValue(predicate.GetProperty(property).GetString() ?? string.Empty, out var value) ? value : null;

    private static object? Value(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        JsonValueKind.Number => value.GetDouble(),
        _ => throw new InvalidOperationException($"Unsupported DMN rule value '{value}'."),
    };

    private static bool ComparePair(object? left, object? right, bool wantEqual) =>
        left is not null && right is not null && (wantEqual ? Same(left, right) : !Same(left, right));

    private static bool Same(object? left, object? right) =>
        left is null && right is null || (left is not null && left.Equals(right));

    private static string KindValue(DmnRelationshipKind kind) => kind switch
    {
        DmnRelationshipKind.Unknown => "unknown",
        DmnRelationshipKind.InformationRequirement => "informationRequirement",
        DmnRelationshipKind.KnowledgeRequirement => "knowledgeRequirement",
        DmnRelationshipKind.AuthorityRequirement => "authorityRequirement",
        DmnRelationshipKind.Association => "association",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static string EndpointValue(DmnRelationshipEndpointKind kind) => kind switch
    {
        DmnRelationshipEndpointKind.Unknown => "unknown",
        DmnRelationshipEndpointKind.Decision => "decision",
        DmnRelationshipEndpointKind.InputData => "inputData",
        DmnRelationshipEndpointKind.BusinessKnowledgeModel => "businessKnowledgeModel",
        DmnRelationshipEndpointKind.KnowledgeSource => "knowledgeSource",
        DmnRelationshipEndpointKind.DecisionService => "decisionService",
        DmnRelationshipEndpointKind.TextAnnotation => "textAnnotation",
        DmnRelationshipEndpointKind.OtherDmnElement => "otherDmnElement",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private sealed record Rule(string Id, string Code, string Message, JsonElement Predicate);
}
