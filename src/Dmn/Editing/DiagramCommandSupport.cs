using System.Collections.Immutable;
using System.Xml;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DiagramCommandSupport
{
    internal static DmnEditResult Commit(
        DmnDocument original,
        DmnDocument candidate,
        bool checkRemovedReferences = false,
        bool checkAddedIds = false)
    {
        if (ReferenceEquals(original, candidate)) return DmnEditResult.NoChange(original);
        var export = DmnExportCache.Write(candidate);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (!checkRemovedReferences && !checkAddedIds) return DmnEditResult.Success(candidate);

        var previous = DmnExportCache.Write(original);
        if (!previous.Success) return DmnEditResult.Unsafe(previous.Diagnostics);

        var problem = DiagramReferenceSafety.Check(previous.SharedBytes!, export.SharedBytes!, checkRemovedReferences);
        return problem is null
            ? DmnEditResult.Success(candidate)
            : DmnEditResult.Reject(problem.Value.Code, problem.Value.Message);
    }

    internal static bool TryDiagram(
        DmnDocument document,
        DmnElementHandle handle,
        out DmnDiagramModel diagram,
        out int index)
    {
        diagram = null!;
        index = -1;
        if (document.DiagramInterchange is not { } interchange || interchange.Diagrams.IsDefault) return false;
        for (var position = 0; position < interchange.Diagrams.Length; position++)
        {
            if (interchange.Diagrams[position].Handle != handle) continue;
            if (index >= 0) return false;
            index = position;
            diagram = interchange.Diagrams[position];
        }

        return index >= 0;
    }

    internal static bool TryDiagramElement<T>(
        DmnDiagramModel diagram,
        DmnElementHandle handle,
        out T element,
        out int index)
        where T : DmnDiagramElement
    {
        element = null!;
        index = -1;
        if (diagram.Elements.IsDefault) return false;
        for (var position = 0; position < diagram.Elements.Length; position++)
        {
            if (diagram.Elements[position].Handle != handle) continue;
            if (index >= 0 || diagram.Elements[position] is not T typed) return false;
            index = position;
            element = typed;
        }

        return index >= 0;
    }

    internal static DmnDocument ReplaceDiagram(DmnDocument document, int index, DmnDiagramModel replacement) =>
        document with
        {
            DiagramInterchange = document.DiagramInterchange! with
            {
                Diagrams = document.DiagramInterchange.Diagrams.SetItem(index, replacement),
            },
        };

    internal static DmnElement? FindSemantic(DmnDocument document, DmnElementHandle handle)
    {
        DmnElement? match = null;
        foreach (var node in DmnModelTraversal.SemanticNodes(document))
        {
            if (node.Handle != handle) continue;
            if (match is not null || node is not DmnElement element) return null;
            match = element;
        }

        return match;
    }

    internal static DmnDocument? ReplaceSemantic(DmnDocument document, DmnElement replacement)
    {
        for (var index = 0; index < document.DrgElements.Length; index++)
        {
            var drg = document.DrgElements[index];
            if (drg.Handle == replacement.Handle && replacement is DmnDrgElement updated)
            {
                return document with { DrgElements = document.DrgElements.SetItem(index, updated) };
            }

            var requirement = drg.Requirements.FirstOrDefault(item => item.Handle == replacement.Handle);
            if (requirement is not null && replacement is DmnRequirement updatedRequirement)
            {
                var owner = drg with { Requirements = drg.Requirements.SetItem(drg.Requirements.IndexOf(requirement), updatedRequirement) };
                return document with { DrgElements = document.DrgElements.SetItem(index, owner) };
            }
        }

        for (var index = 0; index < document.Artifacts.Length; index++)
        {
            if (document.Artifacts[index].Handle == replacement.Handle && replacement is DmnArtifact artifact)
            {
                return document with { Artifacts = document.Artifacts.SetItem(index, artifact) };
            }
        }

        return null;
    }

    internal static DmnRelationshipEndpointKind EndpointKind(DmnElement element) => element switch
    {
        DmnDecision => DmnRelationshipEndpointKind.Decision,
        DmnInputData => DmnRelationshipEndpointKind.InputData,
        DmnBusinessKnowledgeModel => DmnRelationshipEndpointKind.BusinessKnowledgeModel,
        DmnKnowledgeSource => DmnRelationshipEndpointKind.KnowledgeSource,
        DmnDecisionService => DmnRelationshipEndpointKind.DecisionService,
        DmnTextAnnotation => DmnRelationshipEndpointKind.TextAnnotation,
        _ => DmnRelationshipEndpointKind.OtherDmnElement,
    };

    internal static bool IsValidId(string? id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        try
        {
            return string.Equals(XmlConvert.VerifyNCName(id), id, StringComparison.Ordinal);
        }
        catch (XmlException)
        {
            return false;
        }
    }

    internal static DmnEditResult? CheckIdAssignment(DmnDocument document, string? currentId, string? newId)
    {
        if (!IsValidId(newId))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_ID", "The XML id must be a nonempty XML NCName.");
        }

        if (currentId is not null)
        {
            return currentId == newId
                ? DmnEditResult.NoChange(document)
                : DmnEditResult.Reject("DMN_DRD_ID_IMMUTABLE", "An existing XML id cannot be replaced safely.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        if (DiagramReferenceSafety.CountIds(export.Bytes!).ContainsKey(newId!))
        {
            return DmnEditResult.Reject("DMN_DRD_DUPLICATE_ID", "The XML id is already present in the document.");
        }

        if (DiagramReferenceSafety.HasReference(export.Bytes!, newId!))
        {
            return DmnEditResult.Reject(
                "DMN_DRD_EXISTING_REFERENCE",
                "Preserved XML may already reference this id; assigning it would silently change an unresolved reference.");
        }

        return null;
    }

    internal static DmnQualifiedName? CreateReference(DmnDocument document, DmnDiagramModel diagram, string? id)
    {
        if (!IsValidId(id) || string.IsNullOrWhiteSpace(document.Definitions.Namespace)) return null;
        var targetNamespace = document.Definitions.Namespace;
        foreach (var (prefix, uri) in document.Definitions.NamespaceDeclarations)
        {
            if (prefix.Length == 0 || uri != targetNamespace) continue;
            var local = document.Source?.GetNamespaceUri(diagram.Handle, prefix);
            if (local is null || local == uri) return new DmnQualifiedName($"{prefix}:{id}", uri);
        }

        for (var index = 0; ; index++)
        {
            var prefix = index == 0 ? "dmnref" : $"dmnref{index}";
            var fromDefinitions = document.Definitions.NamespaceDeclarations.GetValueOrDefault(prefix);
            var local = document.Source?.GetNamespaceUri(diagram.Handle, prefix);
            if (fromDefinitions is not null && fromDefinitions != targetNamespace) continue;
            if (local is not null && local != targetNamespace) continue;
            if (UsesDifferentQNameBinding(document, prefix, targetNamespace)) continue;
            return new DmnQualifiedName($"{prefix}:{id}", targetNamespace);
        }
    }

    internal static bool RefersTo(DmnQualifiedName? reference, string? id, string? modelNamespace) =>
        reference is not null && id is not null && modelNamespace is not null
        && string.Equals(reference.LocalName, id, StringComparison.Ordinal)
        && string.Equals(reference.NamespaceUri, modelNamespace, StringComparison.Ordinal);

    internal static bool ValidEndpoint(
        DmnDiagramModel diagram,
        DmnQualifiedName? reference,
        DmnElement semantic,
        string? modelNamespace,
        Dictionary<string, int> idCounts)
    {
        if (reference is null) return true;
        var matches = diagram.Elements.Where(item => RefersTo(reference, item.Id, modelNamespace)).Take(2).ToArray();
        return matches.Length == 1 && idCounts.GetValueOrDefault(reference.LocalName) == 1
            && semantic.Id is not null && idCounts.GetValueOrDefault(semantic.Id) == 1
            && RefersTo(matches[0].DmnElementRef, semantic.Id, modelNamespace);
    }

    internal static DmnElement? ResolveReference(DmnDocument document, DmnElementReference? reference)
    {
        var href = reference?.Href;
        if (href is null || href.Length < 2 || href[0] != '#') return null;
        var id = Uri.UnescapeDataString(href[1..]);
        var matches = DmnModelTraversal.SemanticNodes(document).OfType<DmnElement>()
            .Where(item => item.Id == id).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] : null;
    }

    internal static bool ReferencesId(DmnElementReference? reference, string id) =>
        reference?.Href is { Length: > 1 } href && href[0] == '#'
        && string.Equals(Uri.UnescapeDataString(href[1..]), id, StringComparison.Ordinal);

    internal static (DmnElement? Source, DmnElement? Target) RelationshipEndpoints(DmnDocument document, DmnElement element)
    {
        if (element is DmnAssociation association)
        {
            return (ResolveReference(document, association.Source), ResolveReference(document, association.Target));
        }

        if (element is DmnRequirement requirement)
        {
            var owners = document.DrgElements.Where(item => item.Requirements.Any(child => child.Handle == requirement.Handle))
                .Take(2).ToArray();
            return (ResolveReference(document, requirement.Source), owners.Length == 1 ? owners[0] : null);
        }

        return (null, null);
    }

    internal static bool ValidCoordinate(double value) => double.IsFinite(value);

    internal static bool ValidExtent(double value) => double.IsFinite(value) && value >= 0;

    internal static bool ValidSize(DmnSize? size) =>
        size is null || (size.Width is null || ValidExtent(size.Width.Value))
            && (size.Height is null || ValidExtent(size.Height.Value));

    internal static bool ValidPoints(ImmutableArray<DmnPoint> points) =>
        !points.IsDefault && points.All(static point => point is not null
            && (point.X is null || double.IsFinite(point.X.Value))
            && (point.Y is null || double.IsFinite(point.Y.Value)));

    internal static bool ValidBounds(DmnBounds? bounds) =>
        bounds is null || (bounds.X is null || ValidCoordinate(bounds.X.Value))
            && (bounds.Y is null || ValidCoordinate(bounds.Y.Value))
            && (bounds.Width is null || ValidExtent(bounds.Width.Value))
            && (bounds.Height is null || ValidExtent(bounds.Height.Value));

    internal static bool ValidDepiction(DmnDiagramElement depiction) =>
        ValidBounds(depiction.Label?.Bounds) && (depiction switch
        {
            DmnShape shape => ValidBounds(shape.Bounds)
                && (shape.DividerLine is null || ValidPoints(shape.DividerLine.Waypoints)),
            DmnEdge edge => ValidPoints(edge.Waypoints),
            _ => false,
        });

    internal static DmnEditResult Missing() =>
        DmnEditResult.Reject("DMN_DRD_NOT_FOUND", "The requested semantic or diagram element was not found or is ambiguous.");

    private static bool UsesDifferentQNameBinding(DmnDocument document, string prefix, string targetNamespace)
    {
        if (document.DiagramInterchange is not { } interchange) return false;
        foreach (var element in interchange.Diagrams.SelectMany(static item => item.Elements))
        {
            var references = element is DmnEdge edge
                ? new[] { element.DmnElementRef, edge.SourceElement, edge.TargetElement }
                : [element.DmnElementRef];
            foreach (var reference in references)
            {
                if (reference is null) continue;
                var lexical = reference.LexicalValue.Trim();
                var colon = lexical.IndexOf(':');
                if (colon >= 0 && lexical[..colon] == prefix && reference.NamespaceUri != targetNamespace) return true;
            }
        }

        return false;
    }
}
