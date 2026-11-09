using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Validation;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class CustomDecisionBindingTests
{
    private const string HostNamespace = "urn:host:decision";
    private const string HostProfile = "host:test";

    [Fact]
    public void HostAdapterSelectsDecisionWithoutLosingUnrelatedDataAndUndoesOnce()
    {
        var host = DecisionTestDocuments.Extension(HostNamespace, "settings",
            new Dictionary<string, string> { ["result"] = "output", ["vendor"] = "preserved" },
            [DecisionTestDocuments.Extension(DecisionTestDocuments.VendorNamespace, "payload", text: "keep")]);
        var sibling = DecisionTestDocuments.Extension(DecisionTestDocuments.VendorNamespace, "other", text: "sibling");
        var document = DecisionTestDocuments.Create(new()
        {
            ForeignAttributes = new Dictionary<string, string> { [$"{{{HostNamespace}}}decision"] = "old" },
            Extensions = [host, sibling],
        });
        var adapter = new HostAdapter();
        var service = DecisionTestDocuments.Service(adapter);

        var plan = service.PrepareSelection(document, DecisionTestDocuments.TaskId, HostProfile,
            DecisionTestDocuments.Decision, new HostBinding("old", "new-output"));
        var history = new BpmnEditHistory(document);
        var result = history.Apply(Assert.IsType<CompoundCommand>(plan.Command));

        Assert.True(result.IsApplied);
        var task = result.Document.FindFlowNode(DecisionTestDocuments.TaskId)!;
        Assert.Equal(new HostBinding("NewDecision", "new-output"), adapter.Read(task));
        Assert.Equal("preserved", task.Extras.Extensions[0].Attributes["vendor"]);
        Assert.Equal("keep", Assert.Single(task.Extras.Extensions[0].Children).Text);
        Assert.Same(sibling, task.Extras.Extensions[1]);
        Assert.Same(document, history.Undo());
        Assert.False(history.CanUndo);
        Assert.Equal(new HostBinding("NewDecision", "new-output"),
            adapter.Read(history.Redo().FindFlowNode(DecisionTestDocuments.TaskId)!));
    }

    [Fact]
    public void HostAdapterValidationRejectsConflictsWithoutCreatingCommands()
    {
        var document = DecisionTestDocuments.Create(DecisionTestDocuments.WithAttributes(
            (HostNamespace, "mode", "worker")));
        var plan = DecisionTestDocuments.Service(new HostAdapter()).PrepareSelection(document,
            DecisionTestDocuments.TaskId, HostProfile, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "HOST-CONFLICT");
        Assert.Null(plan.Command);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ServiceRejectsUnsafeHostCommands(bool differentTask)
    {
        var document = DecisionTestDocuments.Create();
        var adapter = new UnsafeHostAdapter(differentTask);

        var plan = DecisionTestDocuments.Service(adapter)
            .Prepare(document, DecisionTestDocuments.TaskId, new HostBinding("decision", "result"));

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, plan.Status);
        Assert.Contains(plan.Diagnostics, diagnostic => diagnostic.Code == "DMN-UNSAFE-COMMAND");
        Assert.Null(plan.Command);
    }

    [Fact]
    public void UnknownProfileAndMismatchedDraftAreRejected()
    {
        var document = DecisionTestDocuments.Create();
        var service = DecisionTestDocuments.Service(new HostAdapter());

        var missing = service.PrepareSelection(document, DecisionTestDocuments.TaskId, "missing",
            DecisionTestDocuments.Decision);
        var mismatched = service.PrepareSelection(document, DecisionTestDocuments.TaskId, HostProfile,
            DecisionTestDocuments.Decision, new ZeebeDecisionBinding("decision", "result"));

        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, missing.Status);
        Assert.Equal(BpmnDecisionBindingPlanStatus.Invalid, mismatched.Status);
        Assert.Contains(missing.Diagnostics, diagnostic => diagnostic.Code == "DMN-PROFILE");
        Assert.Contains(mismatched.Diagnostics, diagnostic => diagnostic.Code == "DMN-PROFILE");
    }

    [Fact]
    public void IdenticalHostBindingProducesNoHistoryEntry()
    {
        var document = DecisionTestDocuments.Create(new()
        {
            ForeignAttributes = new Dictionary<string, string> { [$"{{{HostNamespace}}}decision"] = "NewDecision" },
            Extensions = [DecisionTestDocuments.Extension(HostNamespace, "settings",
                new Dictionary<string, string> { ["result"] = "result" })],
        });
        var history = new BpmnEditHistory(document);
        var service = DecisionTestDocuments.Service(new HostAdapter());

        var plan = service.PrepareSelection(document, DecisionTestDocuments.TaskId, HostProfile, DecisionTestDocuments.Decision);

        Assert.Equal(BpmnDecisionBindingPlanStatus.NoChange, plan.Status);
        Assert.Null(plan.Command);
        Assert.False(history.CanUndo);
        Assert.Same(document, history.Document);
    }

    [Fact]
    public void SchemaFreeHostAdapterCanUsePropertySeamWithAnExistingDescriptor()
    {
        var adapter = new HostAdapter();
        var options = new BpmnOptions();
        Assert.Throws<InvalidOperationException>(() => options.UseDecisionProfile(adapter));
        options.Extensions.AddCamunda7();
        options.UseDecisionProfile(adapter);

        var snapshot = BpmnElementInspector.Describe(DecisionTestDocuments.Create(), DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var group = Assert.Single(snapshot.ExtensionGroups, item => item.Id == BpmnDecisionPropertyGroupBuilder.GroupId);

        Assert.Equal(HostProfile, group.Entries[0].Binding!.Parameters["profileId"]);
        Assert.Contains(snapshot.ExtensionGroups, item => item.Id == "camunda:implementation"
            && item.Entries.Any(entry => entry.Id == "camunda:resultVariable"));
    }

    [Fact]
    public void RegistryRejectsDifferentAdaptersWithTheSameProfileId()
    {
        var adapter = new HostAdapter();
        var registry = new BpmnDecisionBindingRegistry().Register(adapter).Register(adapter);

        Assert.Same(adapter, registry.Find(HostProfile));
        Assert.Single(registry.Adapters);
        Assert.Throws<InvalidOperationException>(() => registry.Register(new HostAdapter()));
    }

    [Fact]
    public void OptionalExpressionValidatorReceivesOnlyExpressionsInTheirOwnLanguage()
    {
        var task = DecisionTestDocuments.Create().FindFlowNode(DecisionTestDocuments.TaskId)!;
        var validator = new RecordingExpressionValidator();
        var camunda = new Camunda7DecisionBindingAdapter(validator);
        var zeebe = new ZeebeDecisionBindingAdapter(validator);

        var camundaIssues = camunda.Validate(task, new Camunda7DecisionBinding("${bad}", ResultVariable: "static"));
        var zeebeIssues = zeebe.Validate(task, new ZeebeDecisionBinding("= bad", "static"));

        Assert.Equal([(BpmnExpressionLanguage.Juel, "${bad}"), (BpmnExpressionLanguage.Feel, "= bad")],
            validator.Expressions);
        Assert.Contains(camundaIssues, issue => issue.Code == "DMN-C7-EXPRESSION");
        Assert.Contains(zeebeIssues, issue => issue.Code == "DMN-ZEEBE-EXPRESSION");
    }

    private sealed record HostBinding(string? Decision, string? Result) : BpmnDecisionBinding
    {
        public override string ProfileId => HostProfile;
        public override string? DecisionReference => Decision;
        public override bool IsDynamicReference => Decision?.StartsWith('=') == true;
    }

    private class HostAdapter : IBpmnDecisionBindingAdapter
    {
        public string ProfileId => HostProfile;
        public BpmnExtensionSchema? ExtensionSchema => null;

        public BpmnDecisionBinding Read(BpmnFlowNode task) =>
            new HostBinding(task.Extras.ForeignAttributes.GetValueOrDefault($"{{{HostNamespace}}}decision"),
                task.Extras.Extensions.FirstOrDefault(root => root.Namespace == HostNamespace && root.LocalName == "settings")
                    ?.Attributes.GetValueOrDefault("result"));

        public BpmnDecisionBinding WithDecision(BpmnDecisionBinding binding, BpmnDecisionReference decision) =>
            (HostBinding)binding with { Decision = decision.DecisionId };

        public IReadOnlyList<BpmnDecisionDiagnostic> Validate(BpmnFlowNode task, BpmnDecisionBinding binding) =>
            task.Extras.ForeignAttributes.ContainsKey($"{{{HostNamespace}}}mode")
                ? [new("HOST-CONFLICT", "Host worker mode conflicts with a decision.")]
                : [];

        public virtual IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding)
        {
            var before = (HostBinding)Read(task);
            var after = (HostBinding)binding;
            var commands = new List<BpmnEditCommand>();
            if (before.Decision != after.Decision)
            {
                commands.Add(new SetForeignAttributeCommand(task.Id, HostNamespace, "decision", after.Decision));
            }
            if (before.Result != after.Result)
            {
                commands.Add(new SetExtensionValueCommand(task.Id, $"{{{HostNamespace}}}settings@result", after.Result));
            }
            return commands;
        }
    }

    private sealed class UnsafeHostAdapter(bool differentTask) : HostAdapter
    {
        public override IReadOnlyList<BpmnEditCommand> CreateCommands(BpmnFlowNode task, BpmnDecisionBinding binding) =>
            differentTask
                ? [new SetForeignAttributeCommand(DecisionTestDocuments.OtherTaskId, HostNamespace, "decision", "wrong")]
                : [new RenameElementCommand(task.Id, "wrong")];
    }

    private sealed class RecordingExpressionValidator : IBpmnExpressionValidator
    {
        public List<(BpmnExpressionLanguage Language, string Expression)> Expressions { get; } = [];

        public IReadOnlyList<BpmnExpressionDiagnostic> Validate(BpmnExpressionLanguage language, string expression)
        {
            Expressions.Add((language, expression));
            return [new("invalid expression", 0, expression.Length)];
        }
    }
}
