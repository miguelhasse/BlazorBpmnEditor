using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed partial class DmnReadContext
{
    private DmnDiagramInterchange ReadInterchange(XElement element) => Track(element, new DmnDiagramInterchange
    {
        Diagrams = element.Elements(Diagram + "DMNDiagram").Select(ReadDiagram).ToImmutableArray(),
        Styles = element.Elements(Diagram + "DMNStyle").Select(ReadOpaque).ToImmutableArray(),
    });

    private DmnDiagramModel ReadDiagram(XElement element)
    {
        var diagram = new DmnDiagramModel();
        return Track(element, diagram with
        {
            Id = Attribute(element, "id"),
            Name = Attribute(element, "name"),
            Documentation = Attribute(element, "documentation"),
            Resolution = ReadDouble(element, "resolution", diagram.Handle),
            SharedStyle = Attribute(element, "sharedStyle"),
            UseAlternativeInputDataShape = ReadBoolean(element, "useAlternativeInputDataShape", diagram.Handle),
            Size = ReadOptional(element.Element(Diagram + "Size"), ReadSize),
            Elements = element.Elements()
                .Select(ReadDiagramElement)
                .Where(static item => item is not null)
                .Cast<DmnDiagramElement>()
                .ToImmutableArray(),
        });
    }

    private DmnDiagramElement? ReadDiagramElement(XElement element)
    {
        if (element.Name == Diagram + "DMNShape") return ReadShape(element);
        if (element.Name == Diagram + "DMNEdge") return ReadEdge(element);
        return null;
    }

    private DmnShape ReadShape(XElement element)
    {
        var shape = new DmnShape();
        shape = Track(element, shape with
        {
            Id = Attribute(element, "id"),
            DmnElementRef = ReadQualifiedName(element, "dmnElementRef", shape.Handle),
            SharedStyle = Attribute(element, "sharedStyle"),
            IsListedInputData = ReadBoolean(element, "isListedInputData", shape.Handle),
            IsCollapsed = ReadBoolean(element, "isCollapsed", shape.Handle),
            Bounds = ReadOptional(element.Element(DiagramCommon + "Bounds"), ReadBounds),
            Label = ReadOptional(element.Element(Diagram + "DMNLabel"), ReadLabel),
            DividerLine = ReadOptional(element.Element(Diagram + "DMNDecisionServiceDividerLine"), ReadDivider),
        });
        if (shape.Bounds is null)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_MISSING_BOUNDS", DmnDiagnosticSeverity.Warning,
                "A diagram shape has no bounds; none were generated.", shape.Handle));
        }

        return shape;
    }

    private DmnEdge ReadEdge(XElement element)
    {
        var edge = new DmnEdge();
        return Track(element, edge with
        {
            Id = Attribute(element, "id"),
            DmnElementRef = ReadQualifiedName(element, "dmnElementRef", edge.Handle),
            SharedStyle = Attribute(element, "sharedStyle"),
            SourceElement = ReadQualifiedName(element, "sourceElement", edge.Handle),
            TargetElement = ReadQualifiedName(element, "targetElement", edge.Handle),
            Label = ReadOptional(element.Element(Diagram + "DMNLabel"), ReadLabel),
            Waypoints = element.Elements(DiagramInterchange + "waypoint").Select(ReadPoint).ToImmutableArray(),
        });
    }

    private DmnBounds ReadBounds(XElement element)
    {
        var bounds = new DmnBounds();
        return Track(element, bounds with
        {
            X = ReadDouble(element, "x", bounds.Handle),
            Y = ReadDouble(element, "y", bounds.Handle),
            Width = ReadDouble(element, "width", bounds.Handle),
            Height = ReadDouble(element, "height", bounds.Handle),
        });
    }

    private DmnSize ReadSize(XElement element)
    {
        var size = new DmnSize();
        return Track(element, size with
        {
            Width = ReadDouble(element, "width", size.Handle),
            Height = ReadDouble(element, "height", size.Handle),
        });
    }

    private DmnPoint ReadPoint(XElement element)
    {
        var point = new DmnPoint();
        return Track(element, point with
        {
            X = ReadDouble(element, "x", point.Handle),
            Y = ReadDouble(element, "y", point.Handle),
        });
    }

    private DmnDiagramLabel ReadLabel(XElement element)
    {
        var result = Track(element, new DmnDiagramLabel
        {
            Id = Attribute(element, "id"),
            SharedStyle = Attribute(element, "sharedStyle"),
            Bounds = ReadOptional(element.Element(DiagramCommon + "Bounds"), ReadBounds),
        });
        return result with { Text = ReadText(element, result, Diagram + "Text") };
    }

    private DmnDividerLine ReadDivider(XElement element) => Track(element, new DmnDividerLine
    {
        Id = Attribute(element, "id"),
        SharedStyle = Attribute(element, "sharedStyle"),
        Waypoints = element.Elements(DiagramInterchange + "waypoint").Select(ReadPoint).ToImmutableArray(),
    });

    private double? ReadDouble(XElement element, string name, DmnElementHandle handle)
    {
        var text = Attribute(element, name);
        if (text is null) return null;
        try
        {
            var value = XmlConvert.ToDouble(text);
            if (double.IsFinite(value)) return value;
        }
        catch (FormatException)
        {
        }

        _diagnostics.Add(new DmnInterchangeDiagnostic(
            "DMN_IMPORT_INVALID_GEOMETRY", DmnDiagnosticSeverity.Warning,
            $"The {name} coordinate is invalid or non-finite; its source value remains preserved.", handle));
        return null;
    }

    private bool? ReadBoolean(XElement element, string name, DmnElementHandle handle)
    {
        var text = Attribute(element, name);
        if (text is null) return null;
        try
        {
            return XmlConvert.ToBoolean(text);
        }
        catch (FormatException)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_INVALID_BOOLEAN", DmnDiagnosticSeverity.Warning,
                $"The {name} value is invalid; its source value remains preserved.", handle));
            return null;
        }
    }

    private DmnQualifiedName? ReadQualifiedName(XElement element, string name, DmnElementHandle handle)
    {
        var lexical = Attribute(element, name);
        if (lexical is null) return null;
        var trimmed = lexical.Trim();
        var colon = trimmed.IndexOf(':');
        var prefix = colon < 0 ? null : trimmed[..colon];
        var local = colon < 0 ? trimmed : trimmed[(colon + 1)..];
        string? namespaceUri = null;
        try
        {
            XmlConvert.VerifyNCName(local);
            if (prefix is not null) XmlConvert.VerifyNCName(prefix);
            namespaceUri = prefix is null
                ? element.GetDefaultNamespace().NamespaceName
                : element.GetNamespaceOfPrefix(prefix)?.NamespaceName;
        }
        catch (Exception exception) when (exception is XmlException or ArgumentException)
        {
        }

        if (namespaceUri is null)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_UNRESOLVED_QNAME", DmnDiagnosticSeverity.Warning,
                $"The {name} QName cannot be resolved in its original namespace context.", handle));
        }

        return new DmnQualifiedName(lexical, namespaceUri);
    }
}
