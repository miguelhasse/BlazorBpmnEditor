using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private void CheckDiagram(DocumentContext context)
    {
        if (context.Document.DiagramInterchange is not { } interchange)
        {
            Add("DMN_DI_MISSING", DmnDiagnosticSeverity.Information, "The document has no decision-requirements diagram.", context.Document.Definitions);
            return;
        }

        var (styles, hasUnknownStyles) = IndexDiagramStyles(context);
        if (interchange.Diagrams.IsEmpty)
        {
            Add("DMN_DI_MISSING", DmnDiagnosticSeverity.Information, "The document has no decision-requirements diagram.", context.Document.Definitions);
            return;
        }

        foreach (var diagram in interchange.Diagrams)
        {
            CheckDiagramStyle(diagram.SharedStyle, diagram, styles, hasUnknownStyles, context.OpaqueSource);
            foreach (var element in diagram.Elements)
            {
                CheckDiagramStyle(element.SharedStyle, element, styles, hasUnknownStyles, context.OpaqueSource);
                if (element.Label is { } label)
                {
                    CheckDiagramStyle(label.SharedStyle, label, styles, hasUnknownStyles, context.OpaqueSource);
                }

                if (element.DmnElementRef is null)
                {
                    Add("DMN_DI_REFERENCE_MISSING", DmnDiagnosticSeverity.Warning, "A diagram element has no semantic reference.", element, "dmnElementRef");
                    _diagramComplete = false;
                }
                else
                {
                    var semantic = ResolveDiagramSemantic(context, element.DmnElementRef, element);
                    if (semantic is not null && ((element is DmnShape && !IsShapeElement(semantic))
                        || (element is DmnEdge && semantic is not DmnRequirement and not DmnAssociation)))
                    {
                        Add("DMN_DI_REFERENCE_KIND", DmnDiagnosticSeverity.Error,
                            "The diagram element references an incompatible semantic element.", element, "dmnElementRef");
                    }
                }

                switch (element)
                {
                    case DmnShape shape:
                        CheckBounds(shape);
                        if (shape.DividerLine is { } divider)
                        {
                            CheckDiagramStyle(divider.SharedStyle, divider, styles, hasUnknownStyles, context.OpaqueSource);
                        }

                        break;
                    case DmnEdge edge:
                        if (edge.Waypoints.Length < 2)
                        {
                            Add("DMN_DI_WAYPOINTS_MISSING", DmnDiagnosticSeverity.Warning, "A diagram edge has fewer than two waypoints.", edge, "waypoint");
                        }

                        if (edge.Waypoints.Any(static point => point.X is null || point.Y is null
                            || !double.IsFinite(point.X.Value) || !double.IsFinite(point.Y.Value)))
                        {
                            Add("DMN_DI_WAYPOINT_INVALID", DmnDiagnosticSeverity.Warning, "A diagram edge has a missing or invalid waypoint coordinate.", edge, "waypoint");
                        }

                        if (edge.SourceElement is { } source) CheckDiagramEndpoint(context, diagram, edge, source, "sourceElement");
                        if (edge.TargetElement is { } target) CheckDiagramEndpoint(context, diagram, edge, target, "targetElement");
                        break;
                }
            }
        }
    }

    private (Dictionary<string, int> Styles, bool HasUnknownStyles) IndexDiagramStyles(DocumentContext context)
    {
        var styles = new Dictionary<string, int>(StringComparer.Ordinal);
        var existingIds = context.SemanticNodes.Concat(context.DiagramNodes)
            .Select(GetId)
            .Where(static id => !string.IsNullOrEmpty(id))
            .ToHashSet(StringComparer.Ordinal);
        existingIds.UnionWith(context.OpaqueSource.KnownIds.Keys);
        var unknown = false;
        var source = context.Document.Source;
        var knownElements = new HashSet<XElement>();
        foreach (var style in context.Document.DiagramInterchange?.Styles ?? [])
        {
            if (source is null || !ReferenceEquals(style.SourceIdentity, source.Identity)
                || style.SourceHandle != style.Handle
                || !source.Elements.TryGetValue(style.Handle.ToString(), out var sourceElement)
                || sourceElement.Element.Name.LocalName != style.LocalName
                || sourceElement.Element.Name.NamespaceName != style.NamespaceUri
                || !string.Equals(source.GetOriginalElementXml(style.Handle), style.SourceXml, StringComparison.Ordinal))
            {
                unknown = true;
                continue;
            }

            knownElements.Add(sourceElement.Element);
            var id = (string?)sourceElement.Element.Attribute("id");
            if (string.IsNullOrEmpty(id))
            {
                continue;
            }

            styles.TryGetValue(id, out var count);
            styles[id] = count + 1;
            if (count != 0 || existingIds.Contains(id))
            {
                Add("DMN_ID_DUPLICATE", DmnDiagnosticSeverity.Error, $"The XML id '{id}' is not unique.", style, "id");
                _graphComplete = false;
            }

            try
            {
                XmlConvert.VerifyNCName(id);
            }
            catch (XmlException)
            {
                Add("DMN_ID_INVALID", DmnDiagnosticSeverity.Error, $"The XML id '{id}' is not a valid XML name.", style, "id");
            }
        }

        if (source is not null && source.Parsed.Descendants(XName.Get("DMNStyle", DmnNamespaces.Diagram))
            .Any(element => !knownElements.Contains(element)))
        {
            unknown = true;
        }

        return (styles, unknown);
    }

    private void CheckDiagramStyle(
        string? reference,
        DmnNode owner,
        Dictionary<string, int> styles,
        bool hasUnknownStyles,
        OpaqueSourceIndex opaque)
    {
        if (reference is null)
        {
            return;
        }

        styles.TryGetValue(reference, out var count);
        if (count > 1 || (count > 0 && opaque.KnownIds.ContainsKey(reference)))
        {
            Add("DMN_DI_STYLE_AMBIGUOUS", DmnDiagnosticSeverity.Error, "The shared style id is ambiguous.", owner, "sharedStyle");
            _diagramComplete = false;
        }
        else if (hasUnknownStyles || opaque.HasUnknownIds || opaque.UncertainIds.Contains(reference))
        {
            Add("DMN_DI_STYLE_UNCHECKED", DmnDiagnosticSeverity.Warning,
                "The shared style cannot be resolved uniquely against preserved content.", owner, "sharedStyle");
            _diagramComplete = false;
        }
        else if (count == 0)
        {
            Add("DMN_DI_STYLE_MISSING", DmnDiagnosticSeverity.Error, "The shared style does not exist.", owner, "sharedStyle");
            _diagramComplete = false;
        }
    }

    private DmnElement? ResolveDiagramSemantic(DocumentContext context, DmnQualifiedName reference, DmnDiagramElement element)
    {
        if (string.IsNullOrWhiteSpace(reference.NamespaceUri))
        {
            Add("DMN_DI_REFERENCE_UNRESOLVED", DmnDiagnosticSeverity.Warning, "The diagram semantic QName has no resolved namespace.", element, "dmnElementRef");
            _diagramComplete = false;
            return null;
        }

        DocumentContext? targetContext;
        if (string.Equals(reference.NamespaceUri, context.Document.Definitions.Namespace, StringComparison.Ordinal))
        {
            targetContext = context;
        }
        else
        {
            var imports = context.Document.Imports.Where(import =>
                string.Equals(import.Namespace, reference.NamespaceUri, StringComparison.Ordinal)).ToArray();
            targetContext = FindImportContext(context, imports, element, "dmnElementRef", forDiagram: true);
        }

        if (targetContext is null)
        {
            _diagramComplete = false;
            return null;
        }

        var elementCount = targetContext.ElementsById.TryGetValue(reference.LocalName, out var matches) ? matches.Length : 0;
        if (elementCount != 1) _diagramComplete = false;
        return FindElement(targetContext, reference.LocalName, element, "dmnElementRef", forDiagram: true);
    }

    private void CheckDiagramEndpoint(
        DocumentContext context,
        DmnDiagramModel diagram,
        DmnEdge edge,
        DmnQualifiedName reference,
        string property)
    {
        if (string.IsNullOrWhiteSpace(reference.NamespaceUri)
            || !string.Equals(reference.NamespaceUri, context.Document.Definitions.Namespace, StringComparison.Ordinal))
        {
            Add("DMN_DI_ENDPOINT_UNRESOLVED", DmnDiagnosticSeverity.Warning,
                "The diagram endpoint QName is not resolved in this model's namespace.", edge, property);
            _diagramComplete = false;
            return;
        }

        var matches = diagram.Elements.Where(item => string.Equals(item.Id, reference.LocalName, StringComparison.Ordinal)).ToArray();
        if (matches.Length == 0)
        {
            Add("DMN_DI_ENDPOINT_MISSING", DmnDiagnosticSeverity.Error, "The diagram endpoint does not exist in this diagram.", edge, property);
            _diagramComplete = false;
        }
        else if (matches.Length > 1)
        {
            Add("DMN_DI_ENDPOINT_AMBIGUOUS", DmnDiagnosticSeverity.Error, "The diagram endpoint id is ambiguous.", edge, property);
            _diagramComplete = false;
        }
        else if (matches[0] is not DmnShape)
        {
            Add("DMN_DI_ENDPOINT_KIND", DmnDiagnosticSeverity.Error, "The diagram edge endpoint must be a shape.", edge, property);
        }
    }

    private static bool IsShapeElement(DmnElement element) =>
        element is DmnDrgElement or DmnArtifact and not DmnAssociation;

    private void CheckBounds(DmnShape shape)
    {
        var bounds = shape.Bounds;
        if (bounds?.X is not { } x || bounds.Y is not { } y
            || bounds.Width is not { } width || bounds.Height is not { } height)
        {
            Add("DMN_DI_BOUNDS_MISSING", DmnDiagnosticSeverity.Warning, "A diagram shape has incomplete bounds.", shape, "bounds");
            return;
        }

        if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(width) || !double.IsFinite(height)
            || width < 0 || height < 0)
        {
            Add("DMN_DI_BOUNDS_INVALID", DmnDiagnosticSeverity.Error, "A diagram shape has invalid bounds.", shape, "bounds");
        }
    }
}
