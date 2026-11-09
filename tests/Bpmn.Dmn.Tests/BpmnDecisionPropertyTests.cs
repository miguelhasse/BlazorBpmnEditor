using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Templates;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class BpmnDecisionPropertyTests
{
    private const string ZeebeNamespace = BpmnExtensionSchemas.ZeebeNamespace;
    private const string CamundaNamespace = BpmnExtensionSchemas.Camunda7Namespace;
    private const string VendorNamespace = DecisionTestDocuments.VendorNamespace;

    [Fact]
    public void RegistrationIsOptInAndBlankTaskHasKeyedReadOnlyFallback()
    {
        var document = DecisionTestDocuments.Create();
        var options = new BpmnOptions();
        Assert.Empty(BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!.ExtensionGroups);

        options.UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var decision = Assert.Single(snapshot.ExtensionGroups, group => group.Id == BpmnDecisionPropertyGroupBuilder.GroupId);
        var picker = Assert.Single(decision.Entries, entry => entry.EditorKey == BpmnDecisionPropertyGroupBuilder.PickerEditorKey);

        Assert.Equal(ZeebeDecisionBinding.Id, picker.Binding!.Parameters["profileId"]);
        Assert.Equal(typeof(BpmnReadOnlyEntry), options.Properties.Editors.Resolve(picker));
        Assert.Throws<InvalidOperationException>(() => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
    }

    [Fact]
    public void ClaimedZeebeRootRemovesSchemaDuplicatesAndRetainsUnrelatedValues()
    {
        var called = DecisionTestDocuments.Extension(ZeebeNamespace, "calledDecision",
            new Dictionary<string, string>
            {
                ["decisionId"] = "old",
                ["resultVariable"] = "result",
                ["bindingType"] = "versionTag",
                ["versionTag"] = "release",
                [$"{{{VendorNamespace}}}flag"] = "keep",
            },
            [DecisionTestDocuments.Extension(VendorNamespace, "payload",
                new Dictionary<string, string> { ["format"] = "opaque" }, text: "preserved")]);
        var sibling = DecisionTestDocuments.Extension(VendorNamespace, "unrelated",
            new Dictionary<string, string> { ["value"] = "sibling" });
        var worker = DecisionTestDocuments.Extension(ZeebeNamespace, "taskDefinition",
            new Dictionary<string, string> { ["type"] = "worker" });
        var document = DecisionTestDocuments.Create(new() { Extensions = [called, sibling, worker] });
        var options = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var groups = PanelGroups(snapshot, options);

        Assert.Single(snapshot.ExtensionGroups, group => group.Id == BpmnDecisionPropertyGroupBuilder.GroupId);
        Assert.DoesNotContain(snapshot.ExtensionGroups, group => group.Id == "schema:zeebe:CalledDecision");
        var unclaimed = Assert.Single(groups, group => group.Id == "dmn:unclaimed");
        Assert.Equal(
            [$"extension:0@{{{VendorNamespace}}}flag", "extension:0/0@format", "extension:0/0#text"],
            unclaimed.Entries.Select(entry => entry.Id));
        Assert.DoesNotContain(snapshot.ExtensionProperties, property => property.Name.StartsWith("extension:0", StringComparison.Ordinal));
        Assert.Contains(groups, group => group.Id == "task-definition"
            && group.Entries.Any(entry => entry.Id == "type" && entry.Value == "worker"));
        Assert.Contains(groups, group => group.Id == "extensions"
            && group.Entries.Any(entry => entry.Id == "extension:1@value" && entry.Value == "sibling"));

        var history = new BpmnEditHistory(document);
        var changed = history.Apply(new UpdatePropertiesCommand(DecisionTestDocuments.TaskId,
            $"extension:0@{{{VendorNamespace}}}flag", "updated"));
        Assert.True(changed.IsApplied);
        Assert.Equal("updated", changed.Document.FindFlowNode(DecisionTestDocuments.TaskId)!
            .Extras.Extensions[0].Attributes[$"{{{VendorNamespace}}}flag"]);
        Assert.Same(document, history.Undo());
    }

    [Fact]
    public void DuplicateDecisionRootsKeepSecondRootVisibleForRepair()
    {
        var first = DecisionTestDocuments.ZeebeCalledDecision(("decisionId", "a"), ("resultVariable", "r"));
        var second = DecisionTestDocuments.ZeebeCalledDecision(("decisionId", "b"), ("resultVariable", "s"));
        var document = DecisionTestDocuments.Create(new() { Extensions = [first, second] });
        var options = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var groups = PanelGroups(snapshot, options);

        var retained = Assert.Single(groups, group => group.Id == "dmn:unclaimed");
        Assert.Contains(retained.Entries, entry => entry.Id == "extension:1@decisionId" && entry.Value == "b");
        Assert.Contains(retained.Entries, entry => entry.Id == "extension:1@resultVariable" && entry.Value == "s");
        Assert.Contains(groups.Single(group => group.Id == BpmnDecisionPropertyGroupBuilder.GroupId).Entries,
            entry => entry.Id == "dmn:diagnostics" && entry.Value!.Contains("Multiple Zeebe", StringComparison.Ordinal));
        Assert.DoesNotContain(groups, group => group.Id == "schema:zeebe:CalledDecision");
    }

    [Fact]
    public void CamundaReconciliationKeepsOtherImplementationFields()
    {
        var document = DecisionTestDocuments.Create(DecisionTestDocuments.WithAttributes(
            (CamundaNamespace, "decisionRef", "decision"),
            (CamundaNamespace, "resultVariable", "answer")));
        var options = new BpmnOptions().UseDecisionProfile(new Camunda7DecisionBindingAdapter());

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var implementation = Assert.Single(PanelGroups(snapshot, options), group => group.Id == "camunda:implementation");

        Assert.DoesNotContain(implementation.Entries, entry => entry.Id == "camunda:resultVariable");
        Assert.Contains(implementation.Entries, entry => entry.Id == "camunda:class");
        Assert.Contains(implementation.Entries, entry => entry.Id == "camunda:topic");
        Assert.Contains(snapshot.ExtensionGroups.Single(group => group.Id == BpmnDecisionPropertyGroupBuilder.GroupId).Entries,
            entry => entry.Id == "dmn:result-variable" && entry.Value == "answer");
    }

    [Fact]
    public void ConflictingCamundaImplementationKeepsItsResultVariableEditable()
    {
        var document = DecisionTestDocuments.Create(DecisionTestDocuments.WithAttributes(
            (CamundaNamespace, "class", "com.example.Worker"),
            (CamundaNamespace, "resultVariable", "workerResult")));
        var options = new BpmnOptions().UseDecisionProfile(new Camunda7DecisionBindingAdapter());

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var implementation = Assert.Single(PanelGroups(snapshot, options), group => group.Id == "camunda:implementation");

        Assert.Contains(implementation.Entries, entry => entry.Id == "camunda:class" && entry.Value == "com.example.Worker");
        Assert.Contains(implementation.Entries, entry => entry.Id == "camunda:resultVariable" && entry.Value == "workerResult");
    }

    [Fact]
    public void ReadOnlyInspectionMarksDecisionAndUnclaimedEntriesReadOnly()
    {
        var called = DecisionTestDocuments.ZeebeCalledDecision(
            ("decisionId", "decision"), ("resultVariable", "result"), ("unknown", "keep"));
        var document = DecisionTestDocuments.Create(new() { Extensions = [called] });
        var options = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId, isReadOnly: true,
            extensionOptions: options.Extensions)!;
        var groups = PanelGroups(snapshot, options);

        Assert.All(groups.Where(group => group.Id is "dmn:decision" or "dmn:unclaimed")
            .SelectMany(group => group.Entries), entry => Assert.True(entry.IsReadOnly));
    }

    [Fact]
    public void ReconciliationFiltersOnlyTheClaimedFieldsInAdditionalGenericGroups()
    {
        var document = DecisionTestDocuments.Create(new()
        {
            Extensions = [DecisionTestDocuments.ZeebeCalledDecision(("decisionId", "old"), ("resultVariable", "result"))],
        });
        var options = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions)!;
        var generic = new BpmnPropertyGroup("schema:zeebe:extra", "Extra",
            [SchemaEntry("decisionId", "decisionId"), SchemaEntry("unrelated", "unrelated")])
        { Namespace = ZeebeNamespace };
        snapshot = snapshot with { ExtensionGroups = [.. snapshot.ExtensionGroups, generic] };

        var group = Assert.Single(PanelGroups(snapshot, options), item => item.Id == generic.Id);

        Assert.Equal("unrelated", Assert.Single(group.Entries).Id);
    }

    [Fact]
    public void TemplateClaimsDoNotHideOtherDecisionExtensionValues()
    {
        var called = DecisionTestDocuments.ZeebeCalledDecision(
            ("decisionId", "decision"), ("resultVariable", "result"),
            ("templateOwned", "template"), ("unrelated", "keep"));
        var document = DecisionTestDocuments.Create(new()
        {
            ForeignAttributes = new Dictionary<string, string> { [$"{{{ZeebeNamespace}}}modelerTemplate"] = "host.template" },
            Extensions = [called],
        });
        var options = new BpmnOptions().UseDecisionProfile(new ZeebeDecisionBindingAdapter());
        options.Templates.Registry.Add(new BpmnElementTemplate
        {
            Id = "host.template",
            AppliesTo = ["bpmn:BusinessRuleTask"],
            Properties =
            [
                new()
                {
                    Id = "template-owned",
                    Binding = new("zeebe:calledDecision", new Dictionary<string, string> { ["property"] = "templateOwned" }),
                },
            ],
        });

        var snapshot = BpmnElementInspector.Describe(document, DecisionTestDocuments.TaskId,
            extensionOptions: options.Extensions, templateOptions: options.Templates)!;
        var groups = PanelGroups(snapshot, options);

        Assert.Contains(groups, group => group.Id == "template:custom"
            && group.Entries.Any(entry => entry.Value == "template"));
        var unclaimed = Assert.Single(groups, group => group.Id == "dmn:unclaimed");
        Assert.Equal("extension:0@unrelated", Assert.Single(unclaimed.Entries).Id);
        Assert.DoesNotContain(snapshot.ExtensionProperties,
            property => property.Name is "extension:0@decisionId" or "extension:0@resultVariable");
        Assert.DoesNotContain(groups.Where(group => group.Id == "extensions").SelectMany(group => group.Entries),
            entry => entry.Id is "extension:0@decisionId" or "extension:0@resultVariable" or "extension:0@unrelated");
    }

    private static BpmnPropertyEntry SchemaEntry(string id, string name) =>
        new(id, id, BpmnPropertyEntryKind.Text, "value")
        {
            Binding = new("extension", new Dictionary<string, string>
            {
                ["path"] = $"{{{ZeebeNamespace}}}calledDecision@{name}",
            }),
        };

    private static IReadOnlyList<BpmnPropertyGroup> PanelGroups(BpmnElementSnapshot snapshot, BpmnOptions options)
    {
        IBpmnPropertiesProvider[] providers =
        [
            new BpmnGeneralPropertiesProvider(),
            new BpmnElementTemplatePropertiesProvider(),
            new BpmnSchemaPropertiesProvider(),
            new BpmnRawExtensionPropertiesProvider(),
            .. options.Properties.Providers,
        ];
        IReadOnlyList<BpmnPropertyGroup> groups = [];
        foreach (var provider in providers.OrderByDescending(provider => provider.Priority))
        {
            groups = provider.GetGroups(snapshot, groups);
        }
        return groups;
    }
}
