using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

internal static class DecisionTestDocuments
{
    internal const string TaskId = "Task";
    internal const string OtherTaskId = "Other";
    internal const string VendorNamespace = "urn:vendor";

    internal static readonly BpmnDecisionReference Decision =
        new("opaque-document", "urn:decisions", "NewDecision", "New decision", "authoring-v2");

    internal static BpmnDocument Create(BpmnElementExtras? extras = null)
    {
        var document = new BpmnDocumentBuilder()
            .Node(TaskId, BpmnFlowNodeType.BusinessRuleTask, new Bounds(20, 20, 100, 80))
            .Node(OtherTaskId, BpmnFlowNodeType.BusinessRuleTask, new Bounds(200, 20, 100, 80))
            .Build();
        return document with
        {
            FlowNodes = document.FlowNodes.Select(node => node.Id == TaskId
                ? node with { Extras = extras ?? BpmnElementExtras.None }
                : node).ToArray(),
        };
    }

    internal static BpmnElementExtras WithAttributes(params (string Namespace, string Name, string Value)[] attributes) =>
        new()
        {
            ForeignAttributes = attributes.ToDictionary(
                attribute => $"{{{attribute.Namespace}}}{attribute.Name}",
                attribute => attribute.Value,
                StringComparer.Ordinal),
        };

    internal static BpmnExtensionElement Extension(string namespaceUri, string localName,
        IReadOnlyDictionary<string, string>? attributes = null,
        IReadOnlyList<BpmnExtensionElement>? children = null,
        string? text = null) =>
        new(namespaceUri, localName, attributes ?? new Dictionary<string, string>(), children ?? [], text);

    internal static BpmnExtensionElement ZeebeCalledDecision(params (string Name, string Value)[] attributes) =>
        Extension(BpmnExtensionSchemas.ZeebeNamespace, "calledDecision",
            attributes.ToDictionary(attribute => attribute.Name, attribute => attribute.Value, StringComparer.Ordinal));

    internal static BpmnDecisionBindingService Service(IBpmnDecisionBindingAdapter adapter) =>
        new(new BpmnDecisionBindingRegistry().Register(adapter));
}
