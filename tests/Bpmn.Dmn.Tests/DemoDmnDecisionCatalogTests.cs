using System.Text;

using Bpmn.Demo.Shared.Dmn;

using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Hosting;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DemoDmnDecisionCatalogTests
{
    private const string Source = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                     name="Example" namespace="urn:demo">
          <decision id="eligibility" name="Eligibility" />
        </definitions>
        """;

    [Fact]
    public async Task CatalogUsesSavedDocumentIdentityAndRevision()
    {
        var host = new DemoDmnDocumentHost("document", Encoding.UTF8.GetBytes(Source));
        var catalog = new DemoDmnDecisionCatalog(host, "document");

        var search = await catalog.SearchAsync(new("Elig"), TestContext.Current.CancellationToken);
        var found = Assert.Single(search.Decisions);
        var resolved = await catalog.ResolveAsync(new("zeebe", "eligibility", Binding: new ZeebeDecisionBinding(
            DecisionId: "eligibility", ResultVariable: "result")), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Found, search.Status);
        Assert.Equal("document", found.DocumentId);
        Assert.Equal("urn:demo", found.ModelNamespace);
        Assert.False(string.IsNullOrEmpty(found.AuthoringRevision));
        Assert.Equal(found, resolved.Decision);
    }

    [Fact]
    public async Task CatalogSeesOnlySavedRevisionAndRejectsDuplicateIds()
    {
        var host = new DemoDmnDocumentHost("document", Encoding.UTF8.GetBytes(Source));
        var catalog = new DemoDmnDecisionCatalog(host, "document");
        var before = await host.OpenAsync("document", TestContext.Current.CancellationToken);
        var duplicate = Source.Replace("</definitions>", """<decision id="eligibility" name="Other" /></definitions>""",
            StringComparison.Ordinal);
        var saved = await host.SaveAsync("document", Encoding.UTF8.GetBytes(duplicate), before.Revision, TestContext.Current.CancellationToken);

        var result = await catalog.ResolveAsync(new("zeebe", "eligibility"), TestContext.Current.CancellationToken);

        Assert.Equal(DmnDocumentSaveStatus.Saved, saved.Status);
        Assert.Equal(BpmnDecisionLookupStatus.Ambiguous, result.Status);
        Assert.Null(result.Decision);
    }

    [Theory]
    [InlineData("deployment")]
    [InlineData("versionTag")]
    public async Task CatalogDoesNotGuessDeploymentVersionMappings(string binding)
    {
        var host = new DemoDmnDocumentHost("document", Encoding.UTF8.GetBytes(Source));
        var catalog = new DemoDmnDecisionCatalog(host, "document");

        var result = await catalog.ResolveAsync(new("zeebe", "eligibility", Binding: new ZeebeDecisionBinding(
            DecisionId: "eligibility", ResultVariable: "result", BindingType: binding)), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, result.Status);
        Assert.Null(result.Decision);
    }

    [Fact]
    public async Task CatalogSurfacesInvalidSavedXmlInsteadOfAnEmptySuccess()
    {
        var host = new DemoDmnDocumentHost("document", Encoding.UTF8.GetBytes("<invalid"));
        var catalog = new DemoDmnDecisionCatalog(host, "document");

        var result = await catalog.SearchAsync(new(), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, result.Status);
        Assert.NotEmpty(result.Detail!);
    }

    [Fact]
    public async Task CatalogDoesNotResolveAnUnknownProfileOrInconsistentBinding()
    {
        var host = new DemoDmnDocumentHost("document", Encoding.UTF8.GetBytes(Source));
        var catalog = new DemoDmnDecisionCatalog(host, "document");

        var unknown = await catalog.ResolveAsync(new("unknown", "eligibility"), TestContext.Current.CancellationToken);
        var inconsistent = await catalog.ResolveAsync(new("zeebe", "eligibility", Binding: new ZeebeDecisionBinding(
            DecisionId: "different", ResultVariable: "result")), TestContext.Current.CancellationToken);

        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, unknown.Status);
        Assert.Equal(BpmnDecisionLookupStatus.Unavailable, inconsistent.Status);
    }

    [Fact]
    public async Task SampleBusinessRuleTaskResolvesTheSavedDmnDecision()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var samples = Path.Combine(AppContext.BaseDirectory, "Samples");
        var bpmn = await File.ReadAllTextAsync(Path.Combine(samples, "eligibility-process.bpmn"), cancellationToken);
        var dmn = await File.ReadAllBytesAsync(Path.Combine(samples, "eligibility.dmn"), cancellationToken);
        var task = Assert.Single(BpmnXmlReader.Read(bpmn).Document.FlowNodes,
            node => node.Id == "check_eligibility");
        var binding = Assert.IsType<ZeebeDecisionBinding>(new ZeebeDecisionBindingAdapter().Read(task));
        var host = new DemoDmnDocumentHost("eligibility", dmn);
        var catalog = new DemoDmnDecisionCatalog(host, "eligibility");

        var result = await catalog.ResolveAsync(
            new(ZeebeDecisionBinding.Id, binding.DecisionId!, Binding: binding), cancellationToken);

        Assert.Equal("eligibility", binding.ResultVariable);
        Assert.Equal(BpmnDecisionLookupStatus.Found, result.Status);
        Assert.Equal("eligibility_decision", result.Decision?.DecisionId);
        Assert.Equal("urn:blazor-bpmn-editor:eligibility", result.Decision?.ModelNamespace);
    }
}
