using System.Text.Json;
using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class SharedDmnRulesTests
{
    [Fact]
    public void GeneratedCatalogMatchesTheSharedJson()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryFile("rules", "dmn-rules.json")));
        var entries = document.RootElement.GetProperty("rules").EnumerateArray().ToArray();

        Assert.Equal(entries.Length, DmnRules.All.Count);
        foreach (var entry in entries)
        {
            var generated = Assert.Single(DmnRules.All, rule => rule.Id == entry.GetProperty("id").GetString());
            Assert.Equal(entry.GetProperty("scope").GetString(), generated.Scope);
            Assert.Equal(entry.GetProperty("relationshipKind").GetString(), generated.RelationshipKind);
            Assert.Equal(entry.GetProperty("severity").GetString(), generated.Severity);
            Assert.Equal(entry.GetProperty("code").GetString(), generated.Code);
            Assert.Equal(entry.GetProperty("message").GetString(), generated.Message);
        }
    }

    [Fact]
    public void RelationshipEvaluatorMatchesEverySharedEndpointCase()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(RepositoryFile("rules", "dmn-connection-cases.json")));
        var endpointKinds = document.RootElement.GetProperty("endpointKinds")
            .EnumerateArray()
            .Select(value => ParseEnum<DmnRelationshipEndpointKind>(value.GetString()))
            .ToArray();

        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var relationshipKind = ParseEnum<DmnRelationshipKind>(item.GetProperty("relationshipKind").GetString());
            var rejectedRuleId = item.GetProperty("rejectedRuleId").GetString();
            var allowedPairs = item.GetProperty("allowedPairs").EnumerateArray()
                .Select(pair => new
                {
                    Sources = pair.GetProperty("sources").EnumerateArray().Select(value => value.GetString()).ToHashSet(StringComparer.Ordinal),
                    Targets = pair.GetProperty("targets").EnumerateArray().Select(value => value.GetString()).ToHashSet(StringComparer.Ordinal),
                })
                .ToArray();

            foreach (var source in endpointKinds)
            {
                foreach (var target in endpointKinds)
                {
                    var sourceName = RuleName(source);
                    var targetName = RuleName(target);
                    var expectedAllowed = allowedPairs.Any(pair => pair.Sources.Contains(sourceName) && pair.Targets.Contains(targetName));
                    var result = DmnRelationshipRules.Check(relationshipKind, source, target);

                    Assert.Equal(expectedAllowed, result.IsAllowed);
                    Assert.Equal(expectedAllowed ? null : rejectedRuleId, result.RuleId);
                    Assert.Equal(expectedAllowed ? null : "DMN-DRD-ENDPOINT", result.Code);
                }
            }
        }
    }

    private static TEnum ParseEnum<TEnum>(string? value)
        where TEnum : struct, Enum =>
        Enum.TryParse(value, ignoreCase: true, out TEnum result)
            ? result
            : throw new InvalidOperationException($"Unknown {typeof(TEnum).Name} value '{value}'.");

    private static string RuleName<TEnum>(TEnum value)
        where TEnum : struct, Enum =>
        value switch
        {
            DmnRelationshipKind kind => kind switch
            {
                DmnRelationshipKind.Unknown => "unknown",
                DmnRelationshipKind.InformationRequirement => "informationRequirement",
                DmnRelationshipKind.KnowledgeRequirement => "knowledgeRequirement",
                DmnRelationshipKind.AuthorityRequirement => "authorityRequirement",
                DmnRelationshipKind.Association => "association",
                _ => throw new ArgumentOutOfRangeException(nameof(value)),
            },
            DmnRelationshipEndpointKind kind => kind switch
            {
                DmnRelationshipEndpointKind.Unknown => "unknown",
                DmnRelationshipEndpointKind.Decision => "decision",
                DmnRelationshipEndpointKind.InputData => "inputData",
                DmnRelationshipEndpointKind.BusinessKnowledgeModel => "businessKnowledgeModel",
                DmnRelationshipEndpointKind.KnowledgeSource => "knowledgeSource",
                DmnRelationshipEndpointKind.DecisionService => "decisionService",
                DmnRelationshipEndpointKind.TextAnnotation => "textAnnotation",
                DmnRelationshipEndpointKind.OtherDmnElement => "otherDmnElement",
                _ => throw new ArgumentOutOfRangeException(nameof(value)),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };

    private static string RepositoryFile(params string[] parts)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var path = Path.Combine([directory.FullName, .. parts]);
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository rules directory.");
    }
}
