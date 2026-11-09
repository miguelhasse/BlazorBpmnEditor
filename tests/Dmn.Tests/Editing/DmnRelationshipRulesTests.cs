using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnRelationshipRulesTests
{
    [Theory]
    [InlineData(DmnRelationshipKind.InformationRequirement, DmnRelationshipEndpointKind.InputData, DmnRelationshipEndpointKind.Decision, "requiredInput")]
    [InlineData(DmnRelationshipKind.InformationRequirement, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.Decision, "requiredDecision")]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.BusinessKnowledgeModel, DmnRelationshipEndpointKind.Decision, "requiredKnowledge")]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.BusinessKnowledgeModel, DmnRelationshipEndpointKind.BusinessKnowledgeModel, "requiredKnowledge")]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.DecisionService, DmnRelationshipEndpointKind.Decision, "requiredKnowledge")]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.DecisionService, DmnRelationshipEndpointKind.BusinessKnowledgeModel, "requiredKnowledge")]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.KnowledgeSource, DmnRelationshipEndpointKind.Decision, "requiredAuthority")]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.KnowledgeSource, DmnRelationshipEndpointKind.BusinessKnowledgeModel, "requiredAuthority")]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.KnowledgeSource, DmnRelationshipEndpointKind.KnowledgeSource, "requiredAuthority")]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.KnowledgeSource, "requiredDecision")]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.InputData, DmnRelationshipEndpointKind.KnowledgeSource, "requiredInput")]
    public void AllowedRequirementBelongsToTargetAndReferencesSource(
        DmnRelationshipKind kind,
        DmnRelationshipEndpointKind source,
        DmnRelationshipEndpointKind target,
        string reference)
    {
        var result = DmnRelationshipRules.Check(kind, source, target);

        Assert.True(result.IsAllowed);
        Assert.Equal(DmnRelationshipOwner.Target, result.Owner);
        Assert.Equal(reference, result.RequiredReferenceElement);
        Assert.Null(result.Code);
    }

    [Theory]
    [InlineData(DmnRelationshipKind.InformationRequirement, DmnRelationshipEndpointKind.KnowledgeSource, DmnRelationshipEndpointKind.Decision)]
    [InlineData(DmnRelationshipKind.InformationRequirement, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.InputData)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.InputData, DmnRelationshipEndpointKind.Decision)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.BusinessKnowledgeModel)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.InputData, DmnRelationshipEndpointKind.Decision)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.BusinessKnowledgeModel, DmnRelationshipEndpointKind.KnowledgeSource)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, DmnRelationshipEndpointKind.KnowledgeSource, DmnRelationshipEndpointKind.InputData)]
    [InlineData(DmnRelationshipKind.Unknown, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.Decision)]
    [InlineData(DmnRelationshipKind.Association, DmnRelationshipEndpointKind.Unknown, DmnRelationshipEndpointKind.Decision)]
    [InlineData(DmnRelationshipKind.Association, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.InputData)]
    public void InvalidEndpointsReturnAnExplicitReason(
        DmnRelationshipKind kind,
        DmnRelationshipEndpointKind source,
        DmnRelationshipEndpointKind target)
    {
        var result = DmnRelationshipRules.Check(kind, source, target);

        Assert.False(result.IsAllowed);
        Assert.Equal("DMN-DRD-ENDPOINT", result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
        Assert.Null(result.Owner);
    }

    [Theory]
    [InlineData(DmnRelationshipKind.InformationRequirement, 2)]
    [InlineData(DmnRelationshipKind.KnowledgeRequirement, 4)]
    [InlineData(DmnRelationshipKind.AuthorityRequirement, 5)]
    public void RequirementMatrixHasNoAdditionalEndpointPairs(DmnRelationshipKind kind, int expectedCount)
    {
        var endpoints = Enum.GetValues<DmnRelationshipEndpointKind>();
        var allowedCount = (from source in endpoints
                            from target in endpoints
                            where DmnRelationshipRules.Check(kind, source, target).IsAllowed
                            select (source, target)).Count();

        Assert.Equal(expectedCount, allowedCount);
    }

    [Fact]
    public void AssociationsRequireATextAnnotationEndpoint()
    {
        var endpoints = Enum.GetValues<DmnRelationshipEndpointKind>()
            .Where(kind => kind != DmnRelationshipEndpointKind.Unknown);
        foreach (var source in endpoints)
        {
            foreach (var target in endpoints)
            {
                var result = DmnRelationshipRules.Check(DmnRelationshipKind.Association, source, target);
                var annotated = source == DmnRelationshipEndpointKind.TextAnnotation
                    || target == DmnRelationshipEndpointKind.TextAnnotation;
                Assert.Equal(annotated, result.IsAllowed);
                if (!annotated) continue;
                Assert.Equal(DmnRelationshipOwner.Definitions, result.Owner);
                Assert.Null(result.RequiredReferenceElement);
            }
        }
    }

    [Fact]
    public void UnknownNumericKindsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DmnRelationshipRules.Check(
            (DmnRelationshipKind)999, DmnRelationshipEndpointKind.Decision, DmnRelationshipEndpointKind.Decision));
        Assert.Throws<ArgumentOutOfRangeException>(() => DmnRelationshipRules.Check(
            DmnRelationshipKind.Association, (DmnRelationshipEndpointKind)999, DmnRelationshipEndpointKind.Decision));
    }
}
