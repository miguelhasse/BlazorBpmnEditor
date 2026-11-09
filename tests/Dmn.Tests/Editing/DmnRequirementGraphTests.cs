using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnRequirementGraphTests
{
    [Fact]
    public void SelfRequirementCreatesCycle()
    {
        Assert.True(DmnRequirementGraph.WouldCreateCycle([], "decision", "decision"));
    }

    [Fact]
    public void TransitiveRequirementCycleIsDetected()
    {
        DmnRequirementDependency[] dependencies = [new("a", "b"), new("b", "c")];

        Assert.True(DmnRequirementGraph.WouldCreateCycle(dependencies, "c", "a"));
        Assert.False(DmnRequirementGraph.WouldCreateCycle(dependencies, "a", "c"));
        Assert.False(DmnRequirementGraph.WouldCreateCycle(dependencies, "c", "d"));
    }

    [Fact]
    public void DecisionServiceMembershipParticipatesInCycleDetection()
    {
        DmnRequirementDependency[] dependencies = [new("decision", "service"), new("service", "bkm")];

        Assert.True(DmnRequirementGraph.WouldCreateCycle(dependencies, "bkm", "decision"));
    }

    [Fact]
    public void ExistingUnrelatedCycleDoesNotCauseTraversalToLoopOrRejectUnrelatedEdge()
    {
        DmnRequirementDependency[] dependencies = [new("a", "b"), new("b", "a"), new("b", "c")];

        Assert.False(DmnRequirementGraph.WouldCreateCycle(dependencies, "unrelated", "a"));
    }

    [Fact]
    public void HandlesUseOrdinalIdentity()
    {
        Assert.False(DmnRequirementGraph.WouldCreateCycle([], "decision", "Decision"));
    }

    [Fact]
    public void InvalidDependencyIsRejected()
    {
        Assert.Throws<ArgumentException>(() =>
            DmnRequirementGraph.WouldCreateCycle([new("a", "")], "b", "c"));
    }
}
