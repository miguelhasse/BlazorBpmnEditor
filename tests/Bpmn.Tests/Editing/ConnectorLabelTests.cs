using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Editing;

/// <summary>
/// Dragging a connector's label: <see cref="MoveLabelCommand"/>.
/// </summary>
public sealed class ConnectorLabelTests
{
    private static readonly Bounds Moved = new(150, 60, 40, 20);

    [Fact]
    public void ReplacesTheBoundsAndKeepsTheRestOfTheLabel()
    {
        var document = WithLabel(new BpmnLabel("Label_1", new Bounds(150, 145, 30, 14), "Style_1"));

        var result = BpmnDocumentEditor.Apply(document, new MoveLabelCommand("Flow_1", Moved));

        Assert.True(result.IsApplied);
        var label = Assert.IsType<BpmnLabel>(EdgeOf(result.Document, "Flow_1").Label);
        Assert.Equal(Moved, label.Bounds);
        Assert.Equal("Label_1", label.Id);
        Assert.Equal("Style_1", label.StyleId);
    }

    [Fact]
    public void GivesALabellessConnectorALabel()
    {
        var document = WithLabel(null);

        var result = BpmnDocumentEditor.Apply(document, new MoveLabelCommand("Flow_1", Moved));

        Assert.True(result.IsApplied);
        Assert.Equal(Moved, EdgeOf(result.Document, "Flow_1").Label?.Bounds);
    }

    [Fact]
    public void LeavesTheRouteAndTheConnectorAlone()
    {
        var document = WithLabel(null);

        var result = BpmnDocumentEditor.Apply(document, new MoveLabelCommand("Flow_1", Moved));

        Assert.Equal(EdgeOf(document, "Flow_1").Waypoints, EdgeOf(result.Document, "Flow_1").Waypoints);
        Assert.Equal(document.SequenceFlows, result.Document.SequenceFlows);
    }

    [Fact]
    public void RefusesALabelOfSomethingWithNoEdge()
    {
        var result = BpmnDocumentEditor.Apply(WithLabel(null), new MoveLabelCommand("Task_A", Moved));

        Assert.False(result.IsApplied);
        Assert.Equal("EDIT-064", Assert.Single(result.Rejections).Code);
    }

    [Theory]
    [InlineData(double.NaN, 20, "DI-003")]
    [InlineData(40, double.PositiveInfinity, "DI-003")]
    [InlineData(0, 20, "DI-002")]
    [InlineData(40, -1, "DI-002")]
    public void RefusesBoundsThatCannotBeDrawn(double width, double height, string code)
    {
        var result = BpmnDocumentEditor.Apply(
            WithLabel(null),
            new MoveLabelCommand("Flow_1", new Bounds(150, 60, width, height)));

        Assert.False(result.IsApplied);
        var rejection = Assert.Single(result.Rejections);
        Assert.Equal(code, rejection.Code);
        Assert.Equal("Flow_1", rejection.ElementId);
    }

    [Fact]
    public void RefusesAnUnknownDiagram()
    {
        var result = BpmnDocumentEditor.Apply(
            WithLabel(null),
            new MoveLabelCommand("Flow_1", Moved) { DiagramId = "Diagram_Missing" });

        Assert.False(result.IsApplied);
    }

    [Fact]
    public void UndoesAndRedoesAsOneStep()
    {
        var initial = WithLabel(null);
        var history = new BpmnEditHistory(initial);

        var result = history.Apply(new MoveLabelCommand("Flow_1", Moved) { DiagramId = initial.Diagrams[0].Id });

        Assert.True(result.IsApplied);
        Assert.Equal("Move label", history.UndoLabel);
        Assert.Same(initial, history.Undo());
        Assert.Same(result.Document, history.Redo());
    }

    [Fact]
    public void SurvivesARoundTripThroughTheWriter()
    {
        var result = BpmnDocumentEditor.Apply(WithLabel(null), new MoveLabelCommand("Flow_1", Moved));

        var reread = BpmnXmlReader.Read(BpmnXmlWriter.Write(result.Document).Xml);

        Assert.Equal(Moved, EdgeOf(reread.Document, "Flow_1").Label?.Bounds);
    }

    // --- fixtures -------------------------------------------------------------

    private static BpmnEdge EdgeOf(BpmnDocument document, string connectorId) =>
        document.Diagrams.SelectMany(diagram => diagram.Plane.Edges)
            .Single(edge => edge.BpmnElement == connectorId);

    private static BpmnDocument WithLabel(BpmnLabel? label)
    {
        var document = new BpmnDocumentBuilder("Process_1")
            .Node("Event_1", BpmnFlowNodeType.StartEvent, new Bounds(80, 120, 36, 36), "Start")
            .Node("Task_A", BpmnFlowNodeType.UserTask, new Bounds(220, 100, 100, 80), "A")
            .Flow("Flow_1", "Event_1", "Task_A", [new DiPoint(116, 138), new DiPoint(220, 138)], "Go")
            .Build();

        var plane = document.Diagrams[0].Plane;
        return document with
        {
            Diagrams =
            [
                document.Diagrams[0] with
                {
                    Plane = plane with
                    {
                        Edges = [.. plane.Edges.Select(edge => edge.BpmnElement == "Flow_1" ? edge with { Label = label } : edge)],
                    },
                },
            ],
        };
    }
}
