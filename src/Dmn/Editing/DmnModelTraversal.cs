using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnModelTraversal
{
    public static IEnumerable<DmnNode> SemanticNodes(DmnDocument document)
    {
        yield return document.Definitions;
        foreach (var import in document.Imports)
        {
            foreach (var node in Walk(import)) yield return node;
        }

        foreach (var element in document.DrgElements.Cast<DmnNode>()
            .Concat(document.Artifacts)
            .Concat(document.PreservedElements))
        {
            foreach (var node in Walk(element)) yield return node;
        }
    }

    public static IEnumerable<DmnNode> DiagramNodes(DmnDocument document) =>
        document.DiagramInterchange is { } interchange ? Walk(interchange) : [];

    public static IEnumerable<(DmnNode Node, DmnElementHandle? Parent)> NodesWithParents(DmnDocument document)
    {
        yield return (document.Definitions, null);
        foreach (var root in document.Imports.Cast<DmnNode>().Concat(document.DrgElements)
            .Concat(document.Artifacts).Concat(document.PreservedElements))
        {
            foreach (var item in WalkWithParents(root, document.Definitions.Handle)) yield return item;
        }

        if (document.DiagramInterchange is { } interchange)
        {
            foreach (var item in WalkWithParents(interchange, document.Definitions.Handle)) yield return item;
        }
    }

    private static IEnumerable<DmnNode> Walk(DmnNode root)
    {
        var pending = new Stack<DmnNode>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            yield return node;
            foreach (var child in Children(node).Reverse()) pending.Push(child);
        }
    }

    private static IEnumerable<(DmnNode Node, DmnElementHandle? Parent)> WalkWithParents(
        DmnNode root,
        DmnElementHandle parent)
    {
        var pending = new Stack<(DmnNode Node, DmnElementHandle? Parent)>();
        pending.Push((root, parent));
        while (pending.TryPop(out var item))
        {
            yield return item;
            foreach (var child in Children(item.Node).Reverse()) pending.Push((child, item.Node.Handle));
        }
    }

    private static IEnumerable<DmnNode> Children(DmnNode node)
    {
        if (node is DmnDrgElement drg)
        {
            foreach (var requirement in drg.Requirements) yield return requirement;
        }

        switch (node)
        {
            case DmnDecision decision:
                if (decision.Variable is { } decisionVariable) yield return decisionVariable;
                if (decision.Logic is { } logic) yield return logic;
                break;
            case DmnInputData input:
                if (input.Variable is { } inputVariable) yield return inputVariable;
                break;
            case DmnBusinessKnowledgeModel knowledge:
                if (knowledge.Variable is { } knowledgeVariable) yield return knowledgeVariable;
                if (knowledge.EncapsulatedLogic is { } encapsulated) yield return encapsulated;
                break;
            case DmnDecisionService service:
                if (service.Variable is { } serviceVariable) yield return serviceVariable;
                foreach (var reference in service.OutputDecisions.Concat(service.EncapsulatedDecisions)
                    .Concat(service.InputDecisions).Concat(service.InputData)) yield return reference;
                break;
            case DmnKnowledgeSource source:
                if (source.Owner is { } owner) yield return owner;
                break;
            case DmnRequirement requirement:
                if (requirement.Source is { } required) yield return required;
                break;
            case DmnAssociation association:
                if (association.Source is { } from) yield return from;
                if (association.Target is { } to) yield return to;
                break;
            case DmnDecisionTable table:
                foreach (var child in table.Inputs.Cast<DmnNode>().Concat(table.Outputs)
                    .Concat(table.Annotations).Concat(table.Rules)) yield return child;
                break;
            case DmnInputClause inputClause:
                if (inputClause.InputExpression is { } inputExpression) yield return inputExpression;
                if (inputClause.InputValues is { } inputValues) yield return inputValues;
                break;
            case DmnOutputClause outputClause:
                if (outputClause.OutputValues is { } outputValues) yield return outputValues;
                if (outputClause.DefaultOutputEntry is { } defaultOutput) yield return defaultOutput;
                break;
            case DmnDecisionRule rule:
                foreach (var entry in rule.InputEntries.Cast<DmnNode>().Concat(rule.OutputEntries)
                    .Concat(rule.AnnotationEntries)) yield return entry;
                break;
            case DmnLiteralExpression literal:
                if (literal.ImportedValues is { } importedValues) yield return importedValues;
                break;
            case DmnDiagramInterchange interchange:
                foreach (var child in interchange.Diagrams.Cast<DmnNode>().Concat(interchange.Styles)) yield return child;
                break;
            case DmnDiagramModel diagram:
                if (diagram.Size is { } size) yield return size;
                foreach (var element in diagram.Elements) yield return element;
                break;
            case DmnShape shape:
                if (shape.Label is { } shapeLabel) yield return shapeLabel;
                if (shape.Bounds is { } bounds) yield return bounds;
                if (shape.DividerLine is { } divider) yield return divider;
                break;
            case DmnEdge edge:
                if (edge.Label is { } edgeLabel) yield return edgeLabel;
                foreach (var waypoint in edge.Waypoints) yield return waypoint;
                break;
            case DmnDiagramLabel label:
                if (label.Bounds is { } labelBounds) yield return labelBounds;
                break;
            case DmnDividerLine line:
                foreach (var point in line.Waypoints) yield return point;
                break;
        }
    }
}
