using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class Camunda7DecisionBindingTests
{
    private const string NamespaceUri = BpmnExtensionSchemas.Camunda7Namespace;
    private static readonly XNamespace Model = "http://www.omg.org/spec/BPMN/20100524/MODEL";
    private static readonly XNamespace Camunda = NamespaceUri;
    private static readonly XNamespace Vendor = DecisionTestDocuments.VendorNamespace;

    [Fact]
    public void ReadAbsentFieldsUsesEngineDefaultsWithoutWritingThem()
    {
        var binding = Assert.IsType<Camunda7DecisionBinding>(
            new Camunda7DecisionBindingAdapter().Read(DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!));

        Assert.Null(binding.DecisionRefBinding);
        Assert.Null(binding.MapDecisionResult);
        Assert.Equal("latest", binding.EffectiveBinding);
        Assert.Equal("resultList", binding.EffectiveMapDecisionResult);
        Assert.Null(binding.ResultVariable);
    }

    [Fact]
    public void PrepareCompleteBindingRoundTripsAndUndoesAsOneStep()
    {
        var extras = DecisionTestDocuments.WithAttributes((DecisionTestDocuments.VendorNamespace, "flag", "keep"));
        extras = extras with
        {
            Extensions = [DecisionTestDocuments.Extension(DecisionTestDocuments.VendorNamespace, "opaque",
                new Dictionary<string, string> { ["state"] = "untouched" },
                [DecisionTestDocuments.Extension(DecisionTestDocuments.VendorNamespace, "child", text: "payload")])],
        };
        var original = DecisionTestDocuments.Create(extras);
        var adapter = new Camunda7DecisionBindingAdapter();
        var service = DecisionTestDocuments.Service(adapter);
        var draft = new Camunda7DecisionBinding(
            "Decision", "versionTag", DecisionRefVersionTag: "${releaseTag}",
            MapDecisionResult: "singleEntry", ResultVariable: "result", DecisionRefTenantId: "${execution.tenantId}");

        var plan = service.Prepare(original, DecisionTestDocuments.TaskId, draft);
        var history = new BpmnEditHistory(original);
        var applied = history.Apply(Assert.IsType<CompoundCommand>(plan.Command));

        Assert.Equal(BpmnDecisionBindingPlanStatus.Ready, plan.Status);
        Assert.True(applied.IsApplied);
        Assert.Equal(draft, adapter.Read(history.Document.FindFlowNode(DecisionTestDocuments.TaskId)!));
        Assert.Equal("keep", history.Document.FindFlowNode(DecisionTestDocuments.TaskId)!
            .Extras.ForeignAttributes["{urn:vendor}flag"]);
        Assert.Equal(extras.Extensions, history.Document.FindFlowNode(DecisionTestDocuments.TaskId)!.Extras.Extensions);
        Assert.Equal(original.Diagrams, history.Document.Diagrams);
        Assert.Equal("Bind decision", history.UndoLabel);
        Assert.Same(original, history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(draft, adapter.Read(history.Redo().FindFlowNode(DecisionTestDocuments.TaskId)!));
    }

    [Fact]
    public void PrepareSelectionPreservesVersionMappingTenantAndOpaqueXml()
    {
        const string xml = """
            <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL"
                         xmlns:camunda="http://camunda.org/schema/1.0/bpmn" xmlns:v="urn:vendor"
                         id="Definitions" targetNamespace="urn:test">
              <process id="Process">
                <businessRuleTask id="Task" camunda:decisionRef="OldDecision"
                    camunda:decisionRefBinding="versionTag" camunda:decisionRefVersionTag="${release}"
                    camunda:mapDecisionResult="singleResult" camunda:resultVariable="result"
                    camunda:decisionRefTenantId="${tenant}" v:flag="keep">
                  <extensionElements>
                    <v:unrelated v:flag="yes"><v:payload>keep me</v:payload></v:unrelated>
                    <camunda:executionListener event="end" class="Listener" />
                  </extensionElements>
                </businessRuleTask>
              </process>
            </definitions>
            """;
        var document = BpmnXmlReader.Read(xml).Document;
        var service = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter());
        var plan = service.PrepareSelection(document, "Task", Camunda7DecisionBinding.Id, DecisionTestDocuments.Decision);

        var edited = BpmnDocumentEditor.Apply(document, Assert.IsType<CompoundCommand>(plan.Command)).Document;
        var exported = XDocument.Parse(BpmnXmlWriter.Write(edited, BpmnWriteOptions.Fidelity).Xml);
        var task = Assert.Single(exported.Descendants(Model + "businessRuleTask"));

        Assert.Equal("NewDecision", task.Attribute(Camunda + "decisionRef")?.Value);
        Assert.Equal("versionTag", task.Attribute(Camunda + "decisionRefBinding")?.Value);
        Assert.Equal("${release}", task.Attribute(Camunda + "decisionRefVersionTag")?.Value);
        Assert.Equal("singleResult", task.Attribute(Camunda + "mapDecisionResult")?.Value);
        Assert.Equal("result", task.Attribute(Camunda + "resultVariable")?.Value);
        Assert.Equal("${tenant}", task.Attribute(Camunda + "decisionRefTenantId")?.Value);
        Assert.Equal("keep", task.Attribute(Vendor + "flag")?.Value);
        Assert.Equal("keep me", Assert.Single(task.Descendants(Vendor + "payload")).Value);
        Assert.Equal("Listener", Assert.Single(task.Descendants(Camunda + "executionListener")).Attribute("class")?.Value);
    }

    [Fact]
    public void SchemaForBusinessRuleTaskContainsDecisionVersionTag()
    {
        var registry = new BpmnExtensionRegistry().Register(BpmnExtensionSchemas.Camunda7);

        var fields = registry.ForeignAttributesFor("businessRuleTask");

        Assert.Contains(fields, field => field.Name == "decisionRefVersionTag" && field.NamespaceUri == NamespaceUri);
    }

    [Theory]
    [InlineData("class")]
    [InlineData("delegateExpression")]
    [InlineData("expression")]
    [InlineData("type")]
    [InlineData("topic")]
    public void PrepareSelectionRejectsAlternateImplementationWithoutOverwriting(string attribute)
    {
        var original = DecisionTestDocuments.Create(DecisionTestDocuments.WithAttributes((NamespaceUri, attribute, "")));
        var service = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter());

        var plan = service.PrepareSelection(original, DecisionTestDocuments.TaskId,
            Camunda7DecisionBinding.Id, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-C7-IMPLEMENTATION");
        Assert.Null(plan.Command);
        Assert.Equal("", original.FindFlowNode(DecisionTestDocuments.TaskId)!.Extras.ForeignAttributes[$"{{{NamespaceUri}}}{attribute}"]);
    }

    [Theory]
    [InlineData("version", null, null, "DMN-C7-VERSION")]
    [InlineData("version", "0", null, "DMN-C7-VERSION")]
    [InlineData("version", "abc", null, "DMN-C7-VERSION")]
    [InlineData("versionTag", null, null, "DMN-C7-TAG")]
    [InlineData("other", null, null, "DMN-C7-BINDING")]
    public void ValidateInvalidVersionPolicyReportsError(string policy, string? version, string? tag, string code)
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;
        var adapter = new Camunda7DecisionBindingAdapter();

        var issues = adapter.Validate(task, new Camunda7DecisionBinding("Decision", policy, version, tag));

        Assert.Contains(issues, issue => issue.Code == code && issue.Severity == BpmnDecisionDiagnosticSeverity.Error);
    }

    [Theory]
    [InlineData("12")]
    [InlineData("${decisionVersion}")]
    public void ValidateAcceptsNumericOrExpressionVersion(string version)
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;

        var issues = new Camunda7DecisionBindingAdapter().Validate(task,
            new Camunda7DecisionBinding("${decisionKey}", "version", version, DecisionRefTenantId: "${execution.tenantId}"));

        Assert.DoesNotContain(issues, issue => issue.Severity == BpmnDecisionDiagnosticSeverity.Error);
    }

    [Fact]
    public void ValidatePreservesInactiveTagAndReportsWarning()
    {
        var document = DecisionTestDocuments.Create();
        var draft = new Camunda7DecisionBinding("Decision", "latest", DecisionRefVersionTag: "release");

        var plan = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter())
            .Prepare(document, DecisionTestDocuments.TaskId, draft);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Ready, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-C7-INACTIVE-TAG"
            && diagnostic.Severity == BpmnDecisionDiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("decisionResult")]
    [InlineData("${name}")]
    public void ValidateRejectsReservedOrDynamicResultVariable(string resultVariable)
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;

        var issues = new Camunda7DecisionBindingAdapter().Validate(task,
            new Camunda7DecisionBinding("Decision", ResultVariable: resultVariable));

        Assert.Contains(issues, issue => issue.Code == "DMN-C7-RESULT");
    }

    [Fact]
    public void PrepareSelectionDoesNotTreatExpressionLikeCatalogIdAsStatic()
    {
        var document = DecisionTestDocuments.Create();
        var decision = new BpmnDecisionReference("doc", "urn:test", "${key}");

        var plan = DecisionTestDocuments.Service(new Camunda7DecisionBindingAdapter())
            .PrepareSelection(document, DecisionTestDocuments.TaskId, Camunda7DecisionBinding.Id, decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-SELECTION");
    }
}
