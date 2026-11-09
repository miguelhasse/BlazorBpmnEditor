using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn;

internal sealed partial class DmnDiagramProjectionBuilder
{
    private void IndexIdentities()
    {
        var nodes = AllNodes().ToArray();
        foreach (var node in nodes)
        {
            _handleCounts.TryGetValue(node.Handle, out var count);
            _handleCounts[node.Handle] = count + 1;
            AddIdentifier(Identifier(node), node);

            if (node is DmnOpaqueElement opaque)
            {
                IndexOpaqueXml(opaque, opaque.SourceXml, rootAlreadyIndexed: false);
            }
            else if (node is DmnOpaqueExpression expression)
            {
                IndexOpaqueXml(expression, expression.SourceXml, rootAlreadyIndexed: true);
            }
        }

        IndexUnmodeledSourceIdentifiers(nodes);

        foreach (var (identifier, owners) in _identifiers)
        {
            if (owners.Count > 1)
            {
                Report(DmnDiagramProjectionDiagnosticCode.DuplicateIdentifier,
                    "The identifier has multiple owners and cannot be resolved unambiguously.",
                    owners.FirstOrDefault(static owner => owner is not null)?.Handle,
                    reference: identifier);
            }
        }

        foreach (var (handle, count) in _handleCounts)
        {
            if (count > 1)
            {
                Report(DmnDiagramProjectionDiagnosticCode.DuplicateHandle,
                    "The transient handle occurs more than once and cannot identify one source node.", handle);
            }
        }
    }

    private IEnumerable<DmnNode> AllNodes()
    {
        var pending = new Stack<DmnNode>();
        if (_document.DiagramInterchange is { } interchange) pending.Push(interchange);
        foreach (var node in Items(_document.PreservedElements).Cast<DmnNode>()
            .Concat(Items(_document.Artifacts))
            .Concat(Items(_document.DrgElements))
            .Concat(Items(_document.Imports)))
        {
            pending.Push(node);
        }

        pending.Push(_document.Definitions);
        while (pending.TryPop(out var node))
        {
            if (node is null)
            {
                continue;
            }

            yield return node;
            foreach (var child in Children(node))
            {
                pending.Push(child);
            }
        }
    }

    private static IEnumerable<DmnNode> Children(DmnNode node)
    {
        if (node is DmnDrgElement drg)
        {
            foreach (var requirement in Items(drg.Requirements)) yield return requirement;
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
                foreach (var reference in Items(service.OutputDecisions).Concat(Items(service.EncapsulatedDecisions))
                    .Concat(Items(service.InputDecisions)).Concat(Items(service.InputData))) yield return reference;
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
                foreach (var child in Items(table.Inputs).Cast<DmnNode>().Concat(Items(table.Outputs))
                    .Concat(Items(table.Annotations)).Concat(Items(table.Rules))) yield return child;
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
                foreach (var entry in Items(rule.InputEntries).Cast<DmnNode>().Concat(Items(rule.OutputEntries))
                    .Concat(Items(rule.AnnotationEntries))) yield return entry;
                break;
            case DmnLiteralExpression literal:
                if (literal.ImportedValues is { } importedValues) yield return importedValues;
                break;
            case DmnDiagramInterchange interchange:
                foreach (var child in Items(interchange.Diagrams).Cast<DmnNode>().Concat(Items(interchange.Styles))) yield return child;
                break;
            case DmnDiagramModel diagram:
                if (diagram.Size is { } size) yield return size;
                foreach (var element in Items(diagram.Elements)) yield return element;
                break;
            case DmnShape shape:
                if (shape.Label is { } shapeLabel) yield return shapeLabel;
                if (shape.Bounds is { } bounds) yield return bounds;
                if (shape.DividerLine is { } divider) yield return divider;
                break;
            case DmnEdge edge:
                if (edge.Label is { } edgeLabel) yield return edgeLabel;
                foreach (var waypoint in Items(edge.Waypoints)) yield return waypoint;
                break;
            case DmnDiagramElement diagramElement:
                if (diagramElement.Label is { } otherLabel) yield return otherLabel;
                break;
            case DmnDiagramLabel label:
                if (label.Bounds is { } labelBounds) yield return labelBounds;
                break;
            case DmnDividerLine line:
                foreach (var point in Items(line.Waypoints)) yield return point;
                break;
        }
    }

    private static string? Identifier(DmnNode node) => node switch
    {
        DmnElement element => element.Id,
        DmnDiagramModel diagram => diagram.Id,
        DmnDiagramElement diagramElement => diagramElement.Id,
        DmnDiagramLabel label => label.Id,
        DmnDividerLine divider => divider.Id,
        _ => null,
    };

    private void AddIdentifier(string? identifier, DmnNode? owner)
    {
        if (string.IsNullOrEmpty(identifier))
        {
            return;
        }

        if (!_identifiers.TryGetValue(identifier, out var owners))
        {
            owners = [];
            _identifiers.Add(identifier, owners);
        }

        owners.Add(owner);
    }

    private void IndexOpaqueXml(DmnNode owner, string xml, bool rootAlreadyIndexed)
    {
        try
        {
            using var text = new StringReader(xml);
            using var reader = new XmlTextReader(text)
            {
                Namespaces = false,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
            };
            var firstElement = true;
            while (reader.Read())
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    continue;
                }

                if (!firstElement || !rootAlreadyIndexed)
                {
                    AddIdentifier(reader.GetAttribute("id"), null);
                }

                firstElement = false;
            }
        }
        catch (XmlException)
        {
            _identityIndexIncomplete = true;
            Report(DmnDiagramProjectionDiagnosticCode.UninspectablePreservedContent,
                "Preserved XML could not be inspected for conflicting identifiers; references are not guessed.",
                owner.Handle);
        }
    }

    private void IndexUnmodeledSourceIdentifiers(IReadOnlyCollection<DmnNode> nodes)
    {
        if (_document.Source is not { } source || source.Parsed.Root is not { } root)
        {
            return;
        }

        var tracked = source.Elements.ToDictionary(static entry => entry.Value.Element, static entry => entry.Key);
        var current = nodes
            .Where(node => ReferenceEquals(node.SourceIdentity, source.Identity) && node.SourceHandle.HasValue)
            .GroupBy(static node => node.SourceHandle!.Value.ToString(), StringComparer.Ordinal)
            .ToDictionary(static group => group.Key, static group => group.First(), StringComparer.Ordinal);

        foreach (var element in root.DescendantsAndSelf())
        {
            var identifier = element.Attribute("id")?.Value;
            if (string.IsNullOrEmpty(identifier))
            {
                continue;
            }

            if (tracked.TryGetValue(element, out var ownHandle))
            {
                if (current.TryGetValue(ownHandle, out var ownNode)
                    && Identifier(ownNode) is null
                    && ownNode is not DmnOpaqueElement and not DmnOpaqueExpression)
                {
                    AddIdentifier(identifier, null);
                }

                continue;
            }

            var ancestor = element.Ancestors().FirstOrDefault(tracked.ContainsKey);
            if (ancestor is not null
                && current.TryGetValue(tracked[ancestor], out var parent)
                && parent is not DmnOpaqueElement and not DmnOpaqueExpression)
            {
                AddIdentifier(identifier, null);
            }
        }
    }

    private DmnElement? ResolveSemanticQName(
        DmnQualifiedName? reference,
        DmnNode subject,
        string presentationKey)
    {
        var node = ResolveQName(reference, subject, presentationKey, "semantic reference");
        if (node is null)
        {
            return null;
        }

        if (node is DmnElement element)
        {
            return element;
        }

        Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
            "The semantic reference does not identify a DMN semantic element.",
            subject.Handle, presentationKey, reference?.LexicalValue);
        return null;
    }

    private DmnNode? ResolveQName(DmnQualifiedName? reference, DmnNode subject, string? key, string purpose)
    {
        if (reference is null || string.IsNullOrWhiteSpace(reference.LexicalValue))
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingReference,
                $"The {purpose} is missing.", subject.Handle, key, reference?.LexicalValue);
            return null;
        }

        var lexical = reference.LexicalValue.Trim();
        var separator = lexical.IndexOf(':');
        var prefix = separator < 0 ? null : lexical[..separator];
        var localName = separator < 0 ? lexical : lexical[(separator + 1)..];
        if ((separator >= 0 && lexical.LastIndexOf(':') != separator)
            || !IsNcName(localName)
            || (prefix is not null && !IsNcName(prefix)))
        {
            Report(DmnDiagramProjectionDiagnosticCode.InvalidReference,
                $"The {purpose} is not a valid QName.", subject.Handle, key, reference.LexicalValue);
            return null;
        }

        if (reference.NamespaceUri is null || string.IsNullOrWhiteSpace(_document.Definitions.Namespace))
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnresolvedReference,
                $"The namespace of the {purpose} cannot be established.", subject.Handle, key, reference.LexicalValue);
            return null;
        }

        if (!string.Equals(reference.NamespaceUri, _document.Definitions.Namespace, StringComparison.Ordinal))
        {
            Report(DmnDiagramProjectionDiagnosticCode.ForeignReference,
                $"The {purpose} refers to a different namespace.", subject.Handle, key, reference.LexicalValue);
            return null;
        }

        return ResolveIdentifier(localName, subject, key, reference.LexicalValue, purpose);
    }

    private DmnElement? ResolveHref(DmnElementReference? reference, DmnNode subject, string? key, string purpose)
    {
        var href = reference?.Href;
        if (string.IsNullOrEmpty(href))
        {
            Report(DmnDiagramProjectionDiagnosticCode.MissingReference,
                $"The {purpose} is missing.", reference?.Handle ?? subject.Handle, key, href);
            return null;
        }

        if (href[0] != '#' || !IsNcName(href[1..]))
        {
            Report(DmnDiagramProjectionDiagnosticCode.InvalidReference,
                $"The {purpose} must be an unambiguous local fragment.", reference!.Handle, key, href);
            return null;
        }

        var node = ResolveIdentifier(href[1..], reference!, key, href, purpose);
        if (node is null)
        {
            return null;
        }

        if (node is DmnElement element)
        {
            return element;
        }

        Report(DmnDiagramProjectionDiagnosticCode.UnexpectedReferenceKind,
            $"The {purpose} does not identify a DMN semantic element.", reference!.Handle, key, href);
        return null;
    }

    private DmnNode? ResolveIdentifier(string identifier, DmnNode subject, string? key, string reference, string purpose)
    {
        if (_identityIndexIncomplete)
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnresolvedReference,
                $"The {purpose} cannot be proven unique while preserved XML is uninspectable.",
                subject.Handle, key, reference);
            return null;
        }

        if (!_identifiers.TryGetValue(identifier, out var owners) || owners.Count == 0 || owners[0] is null && owners.Count == 1)
        {
            Report(DmnDiagramProjectionDiagnosticCode.UnresolvedReference,
                $"The {purpose} does not identify a supported local element.", subject.Handle, key, reference);
            return null;
        }

        if (owners.Count != 1 || owners[0] is not { } owner || !IsUniqueHandle(owner.Handle))
        {
            Report(DmnDiagramProjectionDiagnosticCode.AmbiguousReference,
                $"The {purpose} has more than one possible owner.", subject.Handle, key, reference);
            return null;
        }

        return owner;
    }

    private static bool IsNcName(string value)
    {
        try
        {
            return value.Length > 0 && XmlConvert.VerifyNCName(value) == value;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
