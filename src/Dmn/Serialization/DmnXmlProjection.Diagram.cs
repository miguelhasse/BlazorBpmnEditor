using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static partial class DmnXmlProjection
{
    private static DmnXmlNode Interchange(DmnDiagramInterchange item) =>
        Node(item, Diagram + "DMNDI")
            .Group("diagrams", Items(item.Diagrams, item.Handle).Select(DiagramNode))
            .Group("styles", Items(item.Styles, item.Handle).Select(Opaque));

    private static DmnXmlNode DiagramNode(DmnDiagramModel item) =>
        Node(item, Diagram + "DMNDiagram")
            .Attribute("id", item.Id)
            .Attribute("name", item.Name)
            .Attribute("documentation", item.Documentation)
            .Attribute("resolution", Number(item.Resolution, item.Handle))
            .Attribute("sharedStyle", item.SharedStyle)
            .Attribute("useAlternativeInputDataShape", Boolean(item.UseAlternativeInputDataShape))
            .Group("size", Optional(item.Size, Size))
            .Group("elements", Items(item.Elements, item.Handle).Select(DiagramElement));

    private static DmnXmlNode DiagramElement(DmnDiagramElement item) => item switch
    {
        DmnShape shape => Shape(shape),
        DmnEdge edge => Edge(edge),
        _ => throw new DmnProjectionException("An unknown DMNDI element cannot be exported.", item.Handle),
    };

    private static DmnXmlNode Shape(DmnShape item) =>
        Node(item, Diagram + "DMNShape")
            .Attribute("id", item.Id)
            .Attribute("sharedStyle", item.SharedStyle)
            .QualifiedAttribute("dmnElementRef", item.DmnElementRef)
            .Attribute("isListedInputData", Boolean(item.IsListedInputData))
            .Attribute("isCollapsed", Boolean(item.IsCollapsed))
            .Group("bounds", Optional(item.Bounds, Bounds))
            .Group("label", Optional(item.Label, Label))
            .Group("divider", Optional(item.DividerLine, Divider));

    private static DmnXmlNode Edge(DmnEdge item) =>
        Node(item, Diagram + "DMNEdge")
            .Attribute("id", item.Id)
            .Attribute("sharedStyle", item.SharedStyle)
            .QualifiedAttribute("dmnElementRef", item.DmnElementRef)
            .QualifiedAttribute("sourceElement", item.SourceElement)
            .QualifiedAttribute("targetElement", item.TargetElement)
            .Group("waypoints", Items(item.Waypoints, item.Handle).Select(Point))
            .Group("label", Optional(item.Label, Label));

    private static DmnXmlNode Bounds(DmnBounds item) =>
        Node(item, DiagramCommon + "Bounds")
            .Attribute("x", Number(item.X, item.Handle))
            .Attribute("y", Number(item.Y, item.Handle))
            .Attribute("width", Number(item.Width, item.Handle))
            .Attribute("height", Number(item.Height, item.Handle));

    private static DmnXmlNode Size(DmnSize item) =>
        Node(item, Diagram + "Size")
            .Attribute("width", Number(item.Width, item.Handle))
            .Attribute("height", Number(item.Height, item.Handle));

    private static DmnXmlNode Point(DmnPoint item) =>
        Node(item, DiagramInterchange + "waypoint")
            .Attribute("x", Number(item.X, item.Handle))
            .Attribute("y", Number(item.Y, item.Handle));

    private static DmnXmlNode Label(DmnDiagramLabel item) =>
        Node(item, Diagram + "DMNLabel")
            .Attribute("id", item.Id)
            .Attribute("sharedStyle", item.SharedStyle)
            .Group("bounds", Optional(item.Bounds, Bounds))
            .Group("text", Scalar(item, Diagram + "Text", item.Text));

    private static DmnXmlNode Divider(DmnDividerLine item) =>
        Node(item, Diagram + "DMNDecisionServiceDividerLine")
            .Attribute("id", item.Id)
            .Attribute("sharedStyle", item.SharedStyle)
            .Group("waypoints", Items(item.Waypoints, item.Handle).Select(Point));
}
