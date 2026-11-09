using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DiagramGeometryCommandTests
{
    [Fact]
    public void RenameDiagramChangesOnlyNameAndIsUndoable()
    {
        var document = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var originalXml = DiagramTestData.Export(document);

        var result = session.Execute(new DmnDiagramSetNameCommand(diagram.Handle, "Renamed diagram"));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(originalXml.Replace($"name=\"{diagram.Name}\"", "name=\"Renamed diagram\"", StringComparison.Ordinal),
            DiagramTestData.Export(session.Document));
        Assert.Same(document.DiagramInterchange.Diagrams[1], session.Document.DiagramInterchange!.Diagrams[1]);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal("Renamed diagram", session.Document.DiagramInterchange!.Diagrams[0].Name);
        Assert.False(session.Execute(new DmnDiagramSetNameCommand(diagram.Handle, "Renamed diagram")).IsChanged);
    }

    [Fact]
    public void MoveAndResizeOneShapePreservesOtherDiagramsEdgesAndLexicalGeometry()
    {
        var document = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var first = document.DiagramInterchange!.Diagrams[0];
        var second = document.DiagramInterchange.Diagrams[1];
        var shape = first.Elements.OfType<DmnShape>().Single(item => item.Id == "shape_request");
        var edge = first.Elements.OfType<DmnEdge>().Single(item => item.Id == "edge_request_review");
        var originalXml = DiagramTestData.Export(document);

        var moved = session.Execute(new DmnDiagramMoveShapeCommand(first.Handle, shape.Handle, 100.25, 210.3456789012345));

        Assert.True(moved.IsSuccess, moved.Message);
        var movedXml = DiagramTestData.Export(session.Document);
        Assert.Equal(originalXml.Replace("x=\"-12.125\" y=\"210.3456789012345\"", "x=\"100.25\" y=\"210.3456789012345\"", StringComparison.Ordinal), movedXml);
        Assert.Contains("width=\"160\"", movedXml, StringComparison.Ordinal);
        Assert.Same(second, session.Document.DiagramInterchange!.Diagrams[1]);
        Assert.Same(edge, session.Document.DiagramInterchange.Diagrams[0].Elements.OfType<DmnEdge>().Single(item => item.Handle == edge.Handle));

        var fixedSize = session.Execute(new DmnDiagramResizeShapeCommand(first.Handle, shape.Handle, 140, 50));
        Assert.Equal("DMN_DRD_FIXED_SIZE", fixedSize.ErrorCode);
        Assert.Equal(movedXml, DiagramTestData.Export(session.Document));

        var service = first.Elements.OfType<DmnShape>().Single(item => item.Id == "shape_service");
        var resized = session.Execute(new DmnDiagramResizeShapeCommand(first.Handle, service.Handle, 480, 240, 290, 70));
        Assert.True(resized.IsSuccess, resized.Message);
        var updated = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnShape>().Single(item => item.Handle == service.Handle);
        Assert.Equal(290, updated.Bounds!.X);
        Assert.Equal(70, updated.Bounds.Y);
        Assert.Equal(480, updated.Bounds.Width);
        Assert.True(session.Undo().IsChanged);
        Assert.Equal(movedXml, DiagramTestData.Export(session.Document));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.True(session.Redo().IsChanged);
        Assert.Equal(movedXml, DiagramTestData.Export(session.Document));
    }

    [Fact]
    public void MissingBoundsRequireExplicitGeometryWithoutCreatingIds()
    {
        var document = DiagramTestData.Fixture("missing-di-geometry.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var shape = diagram.Elements.OfType<DmnShape>().Single(item => item.DmnElementRef?.LocalName == "decision_review");
        var edge = Assert.Single(diagram.Elements.OfType<DmnEdge>());
        var move = session.Execute(new DmnDiagramMoveShapeCommand(diagram.Handle, shape.Handle, 1, 2));
        var resize = session.Execute(new DmnDiagramResizeShapeCommand(diagram.Handle, shape.Handle, 20, 30));
        var set = session.Execute(new DmnDiagramSetBoundsCommand(diagram.Handle, shape.Handle, 1, 2, 20, 30));

        Assert.Equal("DMN_DRD_MISSING_BOUNDS", move.ErrorCode);
        Assert.Equal("DMN_DRD_MISSING_BOUNDS", resize.ErrorCode);
        Assert.True(set.IsSuccess, set.Message);
        var actual = Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements.OfType<DmnShape>()
            .Single(item => item.Handle == shape.Handle);
        Assert.Null(actual.Id);
        Assert.Equal(1, actual.Bounds!.X);
        Assert.Empty(Assert.Single(session.Document.DiagramInterchange.Diagrams).Elements.OfType<DmnEdge>().Single().Waypoints);
        Assert.Same(edge, Assert.Single(session.Document.DiagramInterchange.Diagrams).Elements.OfType<DmnEdge>().Single());
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void InvalidCoordinatesAndDimensionsRefuseWithoutChangingGeometry()
    {
        var shape = new DmnShape { Bounds = new DmnBounds { X = 1, Y = 2, Width = 3, Height = 4 } };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(), shape);
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");

        var nan = session.Execute(new DmnDiagramMoveShapeCommand(diagram.Handle, shape.Handle, double.NaN, 2));
        var negative = session.Execute(new DmnDiagramResizeShapeCommand(diagram.Handle, shape.Handle, -1, 4));
        var invalidResizePosition = session.Execute(new DmnDiagramResizeShapeCommand(
            diagram.Handle, shape.Handle, 5, 6, double.NaN, 3));
        var infinity = session.Execute(new DmnDiagramSetBoundsCommand(diagram.Handle, shape.Handle, 1, 2, 3, double.PositiveInfinity));

        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", nan.ErrorCode);
        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", negative.ErrorCode);
        Assert.Contains("coordinates", invalidResizePosition.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", infinity.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void CreatingDepictionsAndDiagramsRejectsInvalidExplicitGeometry()
    {
        var node = new DmnDecision { Id = "node" };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(node));
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");
        var badShape = new DmnShape { Bounds = new DmnBounds { X = double.NaN, Width = 1 } };
        var badLabel = new DmnShape { Label = new DmnDiagramLabel { Bounds = new DmnBounds { Height = -1 } } };
        var badDiagram = new DmnDiagramModel { Size = new DmnSize { Width = double.PositiveInfinity } };

        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", session.Execute(
            new DmnDiagramCreateDepictionCommand(diagram.Handle, node.Handle, badShape)).ErrorCode);
        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", session.Execute(
            new DmnDiagramCreateNodeCommand(new DmnInputData { Id = "input" }, diagram.Handle, badLabel)).ErrorCode);
        Assert.Equal("DMN_DRD_INVALID_GEOMETRY", session.Execute(new DmnDiagramCreateCommand(badDiagram)).ErrorCode);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void EditWaypointPreservesOrderOtherPointsAndOriginalLexicalContent()
    {
        var document = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var edge = diagram.Elements.OfType<DmnEdge>().Single(item => item.Id == "edge_request_review");
        var editedPoints = edge.Waypoints.SetItem(0, edge.Waypoints[0] with { X = 123.5 });
        var originalXml = DiagramTestData.Export(document);

        var result = session.Execute(new DmnDiagramSetWaypointsCommand(diagram.Handle, edge.Handle, editedPoints));

        Assert.True(result.IsSuccess, result.Message);
        var before = FormattableString.Invariant($"x=\"{edge.Waypoints[0].X:R}\"");
        Assert.Equal(originalXml.Replace(before, "x=\"123.5\"", StringComparison.Ordinal), DiagramTestData.Export(session.Document));
        var updated = session.Document.DiagramInterchange!.Diagrams[0].Elements.OfType<DmnEdge>().Single(item => item.Handle == edge.Handle);
        Assert.Equal(edge.Waypoints.Select(point => point.Handle), updated.Waypoints.Select(point => point.Handle));
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void RemovingWaypointWithVendorMetadataRefuses()
    {
        var document = DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/" xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <dmndi:DMNDI><dmndi:DMNDiagram><dmndi:DMNEdge id="edge"><di:waypoint x="1" y="2" v:keep="yes"/><di:waypoint x="3" y="4"/></dmndi:DMNEdge></dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document;
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var edge = Assert.Single(diagram.Elements.OfType<DmnEdge>());
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(new DmnDiagramSetWaypointsCommand(diagram.Handle, edge.Handle, edge.Waypoints.RemoveAt(0)));

        Assert.False(result.IsSuccess);
        Assert.Contains(result.Diagnostics, static item => item.Code == "DMN_EXPORT_UNSAFE");
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ExplicitDividerAndNotationFlagsDoNotInventGeometry()
    {
        var service = new DmnDecisionService { Id = "service" };
        var input = new DmnInputData { Id = "input" };
        var serviceShape = new DmnShape { DmnElementRef = DiagramTestData.Reference("service") };
        var inputShape = new DmnShape { DmnElementRef = DiagramTestData.Reference("input") };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(service, input), serviceShape, inputShape);
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");
        var points = new[] { new DmnPoint { X = 1, Y = 2 }, new DmnPoint { X = 3, Y = 2 } }.ToImmutableArray();

        Assert.True(session.Execute(new DmnDiagramSetDividerCommand(diagram.Handle, serviceShape.Handle, points)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramSetShapeFlagCommand(
            diagram.Handle, serviceShape.Handle, DiagramShapeProperty.IsCollapsed, true)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramSetShapeFlagCommand(
            diagram.Handle, inputShape.Handle, DiagramShapeProperty.IsListedInputData, true)).IsSuccess);
        Assert.True(session.Execute(new DmnDiagramSetAlternativeInputCommand(diagram.Handle, true)).IsSuccess);
        var current = Assert.Single(session.Document.DiagramInterchange!.Diagrams);
        var updatedService = current.Elements.OfType<DmnShape>().Single(item => item.Handle == serviceShape.Handle);
        var updatedInput = current.Elements.OfType<DmnShape>().Single(item => item.Handle == inputShape.Handle);
        Assert.True(current.UseAlternativeInputDataShape);
        Assert.True(updatedService.IsCollapsed);
        Assert.True(updatedInput.IsListedInputData);
        Assert.Null(updatedService.Bounds);
        Assert.Null(updatedInput.Bounds);
        Assert.Equal(points, updatedService.DividerLine!.Waypoints);
        var wrongKind = session.Execute(new DmnDiagramSetShapeFlagCommand(
            diagram.Handle, serviceShape.Handle, DiagramShapeProperty.IsListedInputData, true));
        Assert.Equal("DMN_DRD_SHAPE_KIND", wrongKind.ErrorCode);
    }

    [Fact]
    public void ExistingSemanticNodeAndRelationshipCanGainExplicitDepictions()
    {
        var source = new DmnInputData { Id = "source" };
        var requirement = new DmnRequirement { Id = "requirement", Source = new DmnElementReference { Href = "#source" } };
        var target = new DmnDecision { Id = "target", Requirements = [requirement] };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(source, target));
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var shape = new DmnShape { Id = "shape" };
        var edge = new DmnEdge { Id = "edge" };
        using var session = new DmnEditorSession(document, "document");

        var shapeResult = session.Execute(new DmnDiagramCreateDepictionCommand(diagram.Handle, source.Handle, shape));
        var edgeResult = session.Execute(new DmnDiagramCreateDepictionCommand(diagram.Handle, requirement.Handle, edge));

        Assert.True(shapeResult.IsSuccess, shapeResult.Message);
        Assert.True(edgeResult.IsSuccess, edgeResult.Message);
        var elements = Assert.Single(session.Document.DiagramInterchange!.Diagrams).Elements;
        Assert.Equal("source", Assert.IsType<DmnShape>(elements[0]).DmnElementRef!.LocalName);
        Assert.Equal("requirement", Assert.IsType<DmnEdge>(elements[1]).DmnElementRef!.LocalName);
        Assert.Null(Assert.IsType<DmnShape>(elements[0]).Bounds);
        Assert.Empty(Assert.IsType<DmnEdge>(elements[1]).Waypoints);
        Assert.Same(requirement, Assert.Single(session.Document.DrgElements.OfType<DmnDecision>()).Requirements[0]);
    }

    [Fact]
    public void RemovingDepictionRefusesDanglingEdgeButLeavesSemanticWhenSafe()
    {
        var document = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var diagram = document.DiagramInterchange!.Diagrams[0];
        var shape = diagram.Elements.OfType<DmnShape>().Single(item => item.Id == "shape_request");
        var edge = diagram.Elements.OfType<DmnEdge>().Single(item => item.Id == "edge_request_review");
        var refused = session.Execute(new DmnDiagramDeleteDepictionCommand(diagram.Handle, shape.Handle));
        var removed = session.Execute(new DmnDiagramDeleteDepictionCommand(diagram.Handle, edge.Handle));

        Assert.Equal("DMN_DRD_REFERENCED", refused.ErrorCode);
        Assert.True(removed.IsSuccess, removed.Message);
        Assert.Contains(session.Document.DrgElements.OfType<DmnDecision>()
            .SelectMany(static item => item.Requirements), item => item.Id == "ir_request_review");
        Assert.DoesNotContain(session.Document.DiagramInterchange!.Diagrams[0].Elements, item => item.Handle == edge.Handle);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void DeleteDiagramRetainsOtherDiagramsAndRejectsHiddenVendorLoss()
    {
        var first = new DmnDiagramModel { Id = "first" };
        var second = new DmnDiagramModel { Id = "second" };
        var document = DiagramTestData.Empty() with
        {
            DiagramInterchange = new DmnDiagramInterchange { Diagrams = [first, second] },
        };
        using var session = new DmnEditorSession(document, "document");

        Assert.True(session.Execute(new DmnDiagramDeleteCommand(first.Handle)).IsSuccess);
        Assert.Equal(second.Handle, Assert.Single(session.Document.DiagramInterchange!.Diagrams).Handle);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);

        var original = DiagramTestData.Fixture("drd-multiple-diagrams.dmn");
        using var other = new DmnEditorSession(original, "fixture");
        original = other.Document;
        var result = other.Execute(new DmnDiagramDeleteCommand(original.DiagramInterchange!.Diagrams[0].Handle));
        Assert.False(result.IsSuccess);
        Assert.Same(original, other.Document);
    }

    [Fact]
    public void CompoundCreationAndConnectionAreOneUndoEntryAndRejectAtomically()
    {
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty());
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        var source = new DmnInputData { Id = "source" };
        var target = new DmnDecision { Id = "target" };
        var command = new DmnCompoundCommand(
        [
            new DmnDiagramCreateNodeCommand(source, diagram.Handle, new DmnShape()),
            new DmnDiagramCreateNodeCommand(target, diagram.Handle, new DmnShape()),
            new DmnDiagramConnectCommand(DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement { Id = "requirement" }),
        ]);
        using var session = new DmnEditorSession(document, "document");

        var result = session.Execute(command);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(2, session.Document.DrgElements.Length);
        Assert.True(session.Undo().IsChanged);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        Assert.True(session.Redo().IsChanged);

        using var failed = new DmnEditorSession(document, "failed");
        var bad = new DmnCompoundCommand(
        [
            new DmnDiagramCreateNodeCommand(source),
            new DmnDiagramConnectCommand(DmnRelationshipKind.InformationRequirement, source.Handle, target.Handle, new DmnRequirement()),
        ]);
        Assert.False(failed.Execute(bad).IsSuccess);
        Assert.Same(document, failed.Document);
        Assert.False(failed.CanUndo);
    }

    [Fact]
    public void SelectionChangeMakesCapturedGeometryGuardStale()
    {
        var node = new DmnDecision { Id = "decision" };
        var shape = new DmnShape
        {
            DmnElementRef = DiagramTestData.Reference("decision"),
            Bounds = new DmnBounds { X = 0, Y = 0, Width = 10, Height = 10 },
        };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(node), shape);
        var diagram = Assert.Single(document.DiagramInterchange!.Diagrams);
        using var session = new DmnEditorSession(document, "document");
        document = session.Document;
        var guard = session.CaptureGuard();
        Assert.True(session.Select(new DmnEditorSelection(node.Handle, diagram.Handle, shape.Handle)));

        var result = session.Execute(new DmnDiagramMoveShapeCommand(diagram.Handle, shape.Handle, 10, 20), guard);

        Assert.Equal("DMN_STALE_STATE", result.ErrorCode);
        Assert.Same(document, session.Document);
    }
}
