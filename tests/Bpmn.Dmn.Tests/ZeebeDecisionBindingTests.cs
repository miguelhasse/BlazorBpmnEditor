using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class ZeebeDecisionBindingTests
{
    private const string NamespaceUri = BpmnExtensionSchemas.ZeebeNamespace;
    private static readonly XNamespace Model = "http://www.omg.org/spec/BPMN/20100524/MODEL";
    private static readonly XNamespace Zeebe = NamespaceUri;
    private static readonly XNamespace Vendor = DecisionTestDocuments.VendorNamespace;

    [Fact]
    public void ReadAbsentBindingUsesLatestWithoutInventingAResultVariable()
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;

        var binding = Assert.IsType<ZeebeDecisionBinding>(new ZeebeDecisionBindingAdapter().Read(task));

        Assert.Null(binding.BindingType);
        Assert.Equal("latest", binding.EffectiveBinding);
        Assert.Null(binding.ResultVariable);
    }

    [Fact]
    public void PrepareNewDecisionAndSettingsUsesOneAtomicHistoryEntry()
    {
        var document = DecisionTestDocuments.Create();
        var adapter = new ZeebeDecisionBindingAdapter();
        var draft = new ZeebeDecisionBinding("Decision", "answer", "versionTag", "= releaseTag");
        var plan = DecisionTestDocuments.Service(adapter).Prepare(document, DecisionTestDocuments.TaskId, draft);
        var history = new BpmnEditHistory(document);

        var result = history.Apply(Assert.IsType<CompoundCommand>(plan.Command));

        Assert.True(result.IsApplied);
        Assert.Equal(draft, adapter.Read(result.Document.FindFlowNode(DecisionTestDocuments.TaskId)!));
        Assert.Same(document, history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(draft, adapter.Read(history.Redo().FindFlowNode(DecisionTestDocuments.TaskId)!));
    }

    [Fact]
    public void PrepareSelectionPreservesNestedAndSiblingVendorContent()
    {
        const string xml = """
            <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL"
                         xmlns:zeebe="http://camunda.org/schema/zeebe/1.0" xmlns:v="urn:vendor"
                         id="Definitions" targetNamespace="urn:test">
              <process id="Process">
                <businessRuleTask id="Task" v:flag="keep">
                  <extensionElements>
                    <zeebe:calledDecision decisionId="OldDecision" resultVariable="answer"
                                          bindingType="versionTag" versionTag="= release" v:flag="keep">
                      <v:payload>opaque</v:payload>
                    </zeebe:calledDecision>
                    <zeebe:ioMapping><zeebe:input source="= order" target="order" /></zeebe:ioMapping>
                    <v:other>unchanged</v:other>
                  </extensionElements>
                </businessRuleTask>
              </process>
            </definitions>
            """;
        var document = BpmnXmlReader.Read(xml).Document;
        var service = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter());
        var plan = service.PrepareSelection(document, "Task", ZeebeDecisionBinding.Id, DecisionTestDocuments.Decision);

        var edited = BpmnDocumentEditor.Apply(document, Assert.IsType<CompoundCommand>(plan.Command)).Document;
        var output = XDocument.Parse(BpmnXmlWriter.Write(edited, BpmnWriteOptions.Fidelity).Xml);
        var task = Assert.Single(output.Descendants(Model + "businessRuleTask"));
        var called = Assert.Single(task.Descendants(Zeebe + "calledDecision"));

        Assert.Equal("NewDecision", called.Attribute("decisionId")?.Value);
        Assert.Equal("answer", called.Attribute("resultVariable")?.Value);
        Assert.Equal("versionTag", called.Attribute("bindingType")?.Value);
        Assert.Equal("= release", called.Attribute("versionTag")?.Value);
        Assert.Equal("keep", called.Attribute(Vendor + "flag")?.Value);
        Assert.Equal("opaque", Assert.Single(called.Descendants(Vendor + "payload")).Value);
        Assert.Equal("= order", Assert.Single(task.Descendants(Zeebe + "input")).Attribute("source")?.Value);
        Assert.Equal("unchanged", Assert.Single(task.Descendants(Vendor + "other")).Value);
        Assert.Equal("keep", task.Attribute(Vendor + "flag")?.Value);
    }

    [Fact]
    public void PrepareSelectionOnBlankTaskRequiresStaticResultVariable()
    {
        var document = DecisionTestDocuments.Create();
        var service = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter());

        var plan = service.PrepareSelection(document, DecisionTestDocuments.TaskId,
            ZeebeDecisionBinding.Id, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, issue => issue.Code == "DMN-ZEEBE-RESULT");
    }

    [Theory]
    [InlineData(null, "latest", null, "DMN-ZEEBE-RESULT")]
    [InlineData("= variable", "latest", null, "DMN-ZEEBE-RESULT")]
    [InlineData("result", "version", null, "DMN-ZEEBE-BINDING")]
    [InlineData("result", "versionTag", null, "DMN-ZEEBE-TAG")]
    [InlineData("result", "versionTag", "=", "DMN-ZEEBE-EXPRESSION")]
    public void ValidateRejectsInvalidSettings(string? result, string binding, string? tag, string code)
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;

        var issues = new ZeebeDecisionBindingAdapter().Validate(task, new ZeebeDecisionBinding("Decision", result, binding, tag));

        Assert.Contains(issues, issue => issue.Code == code && issue.Severity == BpmnDecisionDiagnosticSeverity.Error);
    }

    [Fact]
    public void ValidatePreservesExpressionReferenceAndTagSemantics()
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;
        var binding = new ZeebeDecisionBinding("= \"decision_\" + region", "result", "versionTag", "= release");

        var issues = new ZeebeDecisionBindingAdapter().Validate(task, binding);

        Assert.True(binding.IsDynamicReference);
        Assert.Empty(issues);
    }

    [Fact]
    public void PrepareSelectionRejectsWorkerModeWithoutRemovingWorker()
    {
        var worker = DecisionTestDocuments.Extension(NamespaceUri, "taskDefinition",
            new Dictionary<string, string> { ["type"] = "worker" });
        var document = DecisionTestDocuments.Create(new() { Extensions = [worker] });

        var plan = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter())
            .PrepareSelection(document, DecisionTestDocuments.TaskId, ZeebeDecisionBinding.Id,
                DecisionTestDocuments.Decision, new ZeebeDecisionBinding(ResultVariable: "result"));

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-ZEEBE-WORKER");
        Assert.Same(worker, Assert.Single(document.FindFlowNode(DecisionTestDocuments.TaskId)!.Extras.Extensions));
    }

    [Fact]
    public void PrepareSelectionRejectsDuplicateCalledDecisions()
    {
        var first = DecisionTestDocuments.ZeebeCalledDecision(("decisionId", "a"), ("resultVariable", "r"));
        var second = DecisionTestDocuments.ZeebeCalledDecision(("decisionId", "b"), ("resultVariable", "r"));
        var document = DecisionTestDocuments.Create(new() { Extensions = [first, second] });

        var plan = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter())
            .PrepareSelection(document, DecisionTestDocuments.TaskId, ZeebeDecisionBinding.Id, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-ZEEBE-AMBIGUOUS");
        Assert.Null(plan.Command);
    }

    [Fact]
    public void PrepareSelectionRejectsOtherEngineBindingInsteadOfOverwriting()
    {
        var document = DecisionTestDocuments.Create(DecisionTestDocuments.WithAttributes(
            (BpmnExtensionSchemas.Camunda7Namespace, "decisionRef", "Existing")));

        var plan = DecisionTestDocuments.Service(new ZeebeDecisionBindingAdapter())
            .PrepareSelection(document, DecisionTestDocuments.TaskId, ZeebeDecisionBinding.Id,
                DecisionTestDocuments.Decision, new ZeebeDecisionBinding(ResultVariable: "result"));

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-ZEEBE-OTHER-PROFILE");
    }
}
