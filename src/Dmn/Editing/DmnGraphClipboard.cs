using System.Collections.Immutable;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>A detached immutable graph snapshot suitable for storage in a managed canvas owner.</summary>
/// <remarks>
/// Capture requires a closed selection: all owned requirement sources, association endpoints,
/// explicit DI endpoints and explicitly declared service members must be included.
/// Internal associations are included automatically. Other diagrams are not copied.
/// Opaque XML, custom types, imports and shared styles are refused rather than silently omitted.
/// </remarks>
public sealed class DmnGraphClipboard
{
    /// <summary>Captures semantic handles and their depictions in one diagram without modifying the source.</summary>
    public static DmnGraphCaptureResult Capture(
        DmnDocument document,
        DmnElementHandle diagram,
        IEnumerable<DmnElementHandle> elements)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(elements);
        if (!DiagramCommandSupport.TryDiagram(document, diagram, out var sourceDiagram, out _))
        {
            return Reject("DMN_DRD_NOT_FOUND", "The source diagram was not found or is ambiguous.");
        }

        var handles = elements.ToHashSet();
        if (handles.Count == 0) return Reject("DMN_DRD_EMPTY_SELECTION", "Select at least one semantic node.");
        var selected = handles.Select(handle => DiagramCommandSupport.FindSemantic(document, handle)).ToArray();
        if (selected.Any(static item => item is not (DmnDrgElement or DmnArtifact or DmnRequirement))
            || selected.OfType<DmnRequirement>().Any(requirement => !selected.OfType<DmnDrgElement>()
                .Any(owner => owner.Requirements.Any(item => item.Handle == requirement.Handle))))
        {
            return Reject("DMN_DRD_CLIPBOARD_SELECTION", "Select complete DRG nodes or artifacts; an explicitly selected requirement also needs its owner.");
        }

        if (!document.Imports.IsEmpty)
        {
            return Reject("DMN_DRD_CLIPBOARD_UNSUPPORTED", "Clipboard capture does not copy imports or imported expression dependencies.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return Reject("DMN_EDIT_UNSAFE", "The source document cannot be exported safely.");
        var counts = DiagramReferenceSafety.CountIds(export.Bytes!);
        var selectedIds = selected.OfType<DmnElement>().Where(static item => item.Id is not null)
            .Select(static item => item.Id!).ToHashSet(StringComparer.Ordinal);
        var associations = document.Artifacts.OfType<DmnAssociation>().Where(item =>
            selectedIds.Any(id => DiagramCommandSupport.ReferencesId(item.Source, id))
            && selectedIds.Any(id => DiagramCommandSupport.ReferencesId(item.Target, id)));
        var artifacts = selected.OfType<DmnArtifact>().Concat(associations).DistinctBy(static item => item.Handle).ToImmutableArray();
        var graph = new DmnDocument
        {
            Definitions = new DmnDefinitions
            {
                Namespace = document.Definitions.Namespace,
                ExpressionLanguage = document.Definitions.ExpressionLanguage,
                TypeLanguage = document.Definitions.TypeLanguage,
                NamespaceDeclarations = document.Definitions.NamespaceDeclarations,
            },
            DrgElements = selected.OfType<DmnDrgElement>().ToImmutableArray(),
            Artifacts = artifacts,
        };
        var semanticIds = DmnModelTraversal.SemanticNodes(graph).OfType<DmnElement>()
            .Where(static item => item.Id is not null).Select(static item => item.Id!).ToHashSet(StringComparer.Ordinal);
        var depictions = sourceDiagram.Elements.Where(item => semanticIds.Any(id =>
            DiagramCommandSupport.RefersTo(item.DmnElementRef, id, document.Definitions.Namespace))).ToImmutableArray();
        if (!depictions.All(DiagramCommandSupport.ValidDepiction))
        {
            return Reject("DMN_DRD_INVALID_GEOMETRY", "The selected depictions contain invalid or nonfinite geometry.");
        }

        graph = graph with { DiagramInterchange = new DmnDiagramInterchange { Diagrams = [new Model.Di.DmnDiagram { Elements = depictions }] } };
        var nodes = DmnModelTraversal.SemanticNodes(graph).Skip(1).Concat(DmnModelTraversal.DiagramNodes(graph).Skip(2)).ToArray();
        var originalProjection = document.Source is null ? null : Index(DmnXmlProjection.Original(document.Source));
        foreach (var node in nodes)
        {
            if (node is DmnOpaqueElement or DmnOpaqueExpression
                || node is DmnDiagramElement { SharedStyle: not null }
                || node is DmnDiagramLabel { SharedStyle: not null }
                || node is DmnDividerLine { SharedStyle: not null }
                || !SupportedType(node))
            {
                return Reject("DMN_DRD_CLIPBOARD_UNSUPPORTED", "The selection contains opaque content, shared styles or an unsupported custom type.");
            }

            var id = Identifier(node);
            if (id is not null && (!DiagramCommandSupport.IsValidId(id) || counts.GetValueOrDefault(id) != 1))
            {
                return Reject("DMN_DRD_AMBIGUOUS_ID", "Every copied XML id must be valid and globally unique, including preserved XML.");
            }

            if (node.SourceIdentity is not null && originalProjection is not null
                && originalProjection.TryGetValue(node.Handle.ToString(), out var projected)
                && !OnlyModeledXml(projected, document.Source!))
            {
                return Reject("DMN_DRD_CLIPBOARD_UNSUPPORTED", "Preserved XML in the selection cannot be copied without loss.");
            }
        }

        if (string.IsNullOrWhiteSpace(graph.Definitions.Namespace))
        {
            return Reject("DMN_DRD_ID_REQUIRED", "Clipboard capture requires a model namespace.");
        }

        try
        {
            var identifiers = nodes.Select(Identifier).OfType<string>().ToDictionary(static id => id, static id => id, StringComparer.Ordinal);
            var clone = new DmnGraphCloneSupport(identifiers, graph.Definitions.Namespace);
            var snapshot = graph with
            {
                DrgElements = graph.DrgElements.Select(item => (DmnDrgElement)clone.Clone(item)).ToImmutableArray(),
                Artifacts = graph.Artifacts.Select(item => (DmnArtifact)clone.Clone(item)).ToImmutableArray(),
                DiagramInterchange = new DmnDiagramInterchange
                {
                    Diagrams = [new Model.Di.DmnDiagram { Elements = depictions.Select(item => (DmnDiagramElement)clone.Clone(item)).ToImmutableArray() }],
                },
            };
            var safe = DmnXmlWriter.Write(snapshot);
            if (!safe.Success) return Reject("DMN_DRD_CLIPBOARD_UNSUPPORTED", "The selected graph cannot be cloned and exported without loss.");
            var problem = ValidateSnapshot(snapshot, safe.Bytes!);
            return problem is null ? new DmnGraphCaptureResult(new DmnGraphClipboard(snapshot)) : Reject(problem.ErrorCode!, problem.Message!);
        }
        catch (InvalidOperationException exception)
        {
            return Reject("DMN_DRD_CLIPBOARD_EXTERNAL_REFERENCE", exception.Message);
        }
    }

    private DmnGraphClipboard(DmnDocument snapshot) => Snapshot = snapshot;

    internal DmnDocument Snapshot { get; }

    internal static string? Identifier(DmnNode node) => node switch
    {
        DmnElement element => element.Id,
        DmnDiagramElement element => element.Id,
        DmnDiagramLabel label => label.Id,
        DmnDividerLine divider => divider.Id,
        _ => null,
    };

    private static DmnGraphCaptureResult Reject(string code, string message) => new(null, code, message);

    private static DmnEditResult? ValidateSnapshot(DmnDocument snapshot, byte[] xml)
    {
        foreach (var owner in snapshot.DrgElements)
        {
            var sources = new HashSet<(DmnRequirementKind Kind, DmnElementHandle Source)>();
            foreach (var requirement in owner.Requirements)
            {
                var source = DiagramCommandSupport.ResolveReference(snapshot, requirement.Source);
                var kind = requirement.Kind switch
                {
                    DmnRequirementKind.Information => DmnRelationshipKind.InformationRequirement,
                    DmnRequirementKind.Knowledge => DmnRelationshipKind.KnowledgeRequirement,
                    _ => DmnRelationshipKind.AuthorityRequirement,
                };
                if (source is null) return DiagramCommandSupport.Missing();
                var rule = DmnRelationshipRules.Check(kind, DiagramCommandSupport.EndpointKind(source), DiagramCommandSupport.EndpointKind(owner));
                if (!rule.IsAllowed) return DmnEditResult.Reject(rule.Code!, rule.Reason!);
                var sourceKind = source switch
                {
                    DmnDecision => DmnRequirementSourceKind.Decision,
                    DmnInputData => DmnRequirementSourceKind.Input,
                    DmnKnowledgeSource => DmnRequirementSourceKind.Authority,
                    _ => DmnRequirementSourceKind.Knowledge,
                };
                if (requirement.SourceKind != sourceKind)
                {
                    return DmnEditResult.Reject("DMN_DRD_INVALID_RELATIONSHIP", "The copied requirement's reference kind does not match its source.");
                }

                if (!sources.Add((requirement.Kind, source.Handle)))
                {
                    return DmnEditResult.Reject("DMN_DRD_DUPLICATE_RELATIONSHIP", "The selected graph contains duplicate requirements.");
                }

                var cycle = DiagramRequirementSafety.Check(snapshot, kind, source, owner, xml);
                if (cycle is not null) return cycle;
            }

            if (owner is not DmnDecisionService service) continue;
            foreach (var reference in service.OutputDecisions.Concat(service.EncapsulatedDecisions).Concat(service.InputDecisions).Concat(service.InputData))
            {
                var member = DiagramCommandSupport.ResolveReference(snapshot, reference);
                var isInputData = service.InputData.Contains(reference);
                if (isInputData ? member is not DmnInputData : member is not DmnDecision)
                {
                    return DmnEditResult.Reject("DMN_DRD_MEMBERSHIP_KIND", "The selected graph contains an invalid explicit service member.");
                }

                var cycle = DiagramRequirementSafety.Check(snapshot, DmnRelationshipKind.KnowledgeRequirement, member!, service, xml);
                if (cycle is not null) return cycle;
            }
        }

        foreach (var association in snapshot.Artifacts.OfType<DmnAssociation>())
        {
            var endpoints = DiagramCommandSupport.RelationshipEndpoints(snapshot, association);
            if (endpoints.Source is null || endpoints.Target is null) return DiagramCommandSupport.Missing();
            var rule = DmnRelationshipRules.Check(DmnRelationshipKind.Association,
                DiagramCommandSupport.EndpointKind(endpoints.Source), DiagramCommandSupport.EndpointKind(endpoints.Target));
            if (!rule.IsAllowed) return DmnEditResult.Reject(rule.Code!, rule.Reason!);
        }

        var counts = DiagramReferenceSafety.CountIds(xml);
        var diagram = snapshot.DiagramInterchange!.Diagrams[0];
        foreach (var edge in diagram.Elements.OfType<DmnEdge>())
        {
            var relationships = DmnModelTraversal.SemanticNodes(snapshot).OfType<DmnElement>()
                .Where(item => DiagramCommandSupport.RefersTo(edge.DmnElementRef, item.Id, snapshot.Definitions.Namespace)).Take(2).ToArray();
            if (relationships.Length != 1) return DiagramCommandSupport.Missing();
            var endpoints = DiagramCommandSupport.RelationshipEndpoints(snapshot, relationships[0]);
            if (endpoints.Source is null || endpoints.Target is null
                || !DiagramCommandSupport.ValidEndpoint(diagram, edge.SourceElement, endpoints.Source, snapshot.Definitions.Namespace, counts)
                || !DiagramCommandSupport.ValidEndpoint(diagram, edge.TargetElement, endpoints.Target, snapshot.Definitions.Namespace, counts))
            {
                return DmnEditResult.Reject("DMN_DRD_EDGE_ENDPOINT", "The copied edge's explicit endpoints must match its semantic relationship.");
            }
        }

        return null;
    }

    private static bool SupportedType(DmnNode node)
    {
        var type = node switch
        {
            DmnExpression expression => expression.TypeRef,
            DmnInformationItem item => item.TypeRef,
            DmnOutputClause output => output.TypeRef,
            _ => null,
        };
        return type is null or "Any" or "string" or "number" or "boolean" or "date" or "time"
            or "date and time" or "days and time duration" or "years and months duration"
            or "list" or "context" or "range" or "function";
    }

    private static Dictionary<string, DmnXmlNode> Index(DmnXmlNode root)
    {
        var result = new Dictionary<string, DmnXmlNode>(StringComparer.Ordinal);
        var pending = new Stack<DmnXmlNode>();
        pending.Push(root);
        while (pending.TryPop(out var node))
        {
            result.Add(node.Key, node);
            foreach (var child in node.Groups.SelectMany(static group => group.Children)) pending.Push(child);
        }

        return result;
    }

    private static bool OnlyModeledXml(DmnXmlNode projected, DmnSourceDocument source)
    {
        if (projected.Opaque is not null || !source.Elements.TryGetValue(projected.Key, out var location)) return false;
        var actual = location.Element;
        if (actual.Name != projected.Name) return false;
        if (actual.Attributes().Any(attribute => !attribute.IsNamespaceDeclaration
            && (attribute.Name.Namespace != XNamespace.None
                || !projected.Attributes.TryGetValue(attribute.Name.LocalName, out var modeled)
                || modeled.Value != attribute.Value))) return false;
        if (actual.Attributes().Where(static attribute => attribute.IsNamespaceDeclaration).Any(attribute =>
            source.OriginalModel.Definitions.NamespaceDeclarations.GetValueOrDefault(
                attribute.Name.LocalName == "xmlns" ? string.Empty : attribute.Name.LocalName) != attribute.Value)) return false;
        if (actual.Nodes().Any(static node => node is XComment or XProcessingInstruction)) return false;
        if (projected.IsText) return !actual.HasElements && actual.Value == projected.Text;
        if (actual.Nodes().OfType<XText>().Any(static text => !string.IsNullOrWhiteSpace(text.Value))) return false;
        var children = projected.Groups.SelectMany(static group => group.Children).ToArray();
        if (actual.Elements().Count() != children.Length) return false;
        return children.All(child => source.Elements.TryGetValue(child.Key, out var childLocation)
            && ReferenceEquals(childLocation.Element.Parent, actual) && OnlyModeledXml(child, source));
    }
}
