using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnStructuralValidation = Hasseware.AspNetCore.Components.Dmn.Validation.DmnStructuralValidation;
using ValidationSeverity = Hasseware.AspNetCore.Components.Dmn.Validation.DmnDiagnosticSeverity;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Serialization;

public sealed class DmnDemoSampleTests
{
    public static TheoryData<string> Samples => new(
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "Samples"), "*.dmn")
            .Select(Path.GetFileName)
            .OfType<string>()
            .Order(StringComparer.Ordinal));

    [Fact]
    public void DemoSamplePreservesDecisionTableAndDiagramOnRoundTrip()
    {
        var source = ReadSample("eligibility.dmn");
        var imported = DmnXmlReader.Read(source.AsMemory());
        var decision = Assert.Single(imported.Document.DrgElements.OfType<DmnDecision>());
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var diagram = Assert.Single(imported.Document.DiagramInterchange!.Diagrams);

        Assert.Equal("eligibility_decision", decision.Id);
        Assert.Equal("FIRST", table.HitPolicy);
        Assert.Single(table.Inputs);
        Assert.Single(table.Outputs);
        Assert.Equal(2, table.Rules.Length);
        Assert.Equal(2, diagram.Elements.OfType<DmnShape>().Count());
        Assert.Single(diagram.Elements.OfType<DmnEdge>());
        Assert.DoesNotContain(imported.Diagnostics, diagnostic => diagnostic.Severity == DmnDiagnosticSeverity.Error);

        var exported = DmnXmlWriter.Write(imported.Document);

        Assert.True(exported.Success);
        Assert.Equal(source, exported.Bytes);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public async Task DemoSampleImportsValidatesAndDepictsEveryElement(string fileName)
    {
        var source = ReadSample(fileName);

        var imported = DmnXmlReader.Read(source.AsMemory());
        var report = await DmnStructuralValidation.ValidateAsync(imported.Document, cancellationToken: TestContext.Current.CancellationToken);

        Assert.DoesNotContain(imported.Diagnostics, diagnostic => diagnostic.Severity == DmnDiagnosticSeverity.Error);
        Assert.DoesNotContain(report.Diagnostics, diagnostic => diagnostic.Severity == ValidationSeverity.Error);
        var diagram = Assert.Single(imported.Document.DiagramInterchange!.Diagrams);
        var depicted = diagram.Elements.OfType<DmnShape>().Select(shape => shape.DmnElementRef?.LocalName).ToHashSet(StringComparer.Ordinal);
        Assert.All(imported.Document.DrgElements, element => Assert.Contains(element.Id, depicted));
        Assert.NotEmpty(diagram.Elements.OfType<DmnEdge>());
        Assert.True(DmnXmlWriter.Write(imported.Document).Success);
    }

    private static byte[] ReadSample(string fileName) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Samples", fileName));
}
