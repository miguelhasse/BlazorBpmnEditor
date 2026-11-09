using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramInteractionTests : BunitContext
{
    [Fact]
    public void ClickShapeRequestsSelectionWithoutChangingView()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = View();
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='first']").Click();

        Assert.NotNull(request);
        Assert.Equal(DmnDiagramSelectionMode.Replace, request.Mode);
        Assert.Equal(new DmnDiagramElementReference(DmnDiagramElementKind.Shape, "first", "shape-1", "decision-1"), request.Element);
        Assert.False(view.Shapes[0].IsSelected);
        Assert.Equal("false", diagram.Find("[data-dmn-key='first']").GetAttribute("aria-pressed"));
    }

    [Theory]
    [InlineData(true, false, false, DmnDiagramSelectionMode.Toggle)]
    [InlineData(false, true, false, DmnDiagramSelectionMode.Toggle)]
    [InlineData(false, false, true, DmnDiagramSelectionMode.Extend)]
    public void ClickModifiersRequestsTheCorrespondingSelectionMode(
        bool control,
        bool meta,
        bool shift,
        DmnDiagramSelectionMode expected)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='first']").Click(new MouseEventArgs { CtrlKey = control, MetaKey = meta, ShiftKey = shift });

        Assert.NotNull(request);
        Assert.Equal(expected, request.Mode);
    }

    [Fact]
    public void ClickDiagramBackgroundRequestsClearSelection()
    {
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("svg").Click();

        Assert.NotNull(request);
        Assert.Null(request.Element);
        Assert.Equal(DmnDiagramSelectionMode.Replace, request.Mode);
    }

    [Fact]
    public void ClickSecondaryButtonDoesNotRequestSelection()
    {
        var requests = new List<DmnDiagramSelectionRequest>();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, requests.Add));

        diagram.Find("[data-dmn-key='first']").Click(new MouseEventArgs { Button = 2 });

        Assert.Empty(requests);
    }

    [Fact]
    public void RenderSelectionUpdatedByOwnerUpdatesAccessiblePressedState()
    {
        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View()));
        var selected = View() with { Shapes = [View().Shapes[0] with { IsSelected = true }] };

        diagram.Render(parameters => parameters.Add(component => component.Diagram, selected));

        Assert.Equal("true", diagram.Find("[data-dmn-key='first']").GetAttribute("aria-pressed"));
        Assert.Contains("is-selected", diagram.Find("[data-dmn-key='first']").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void KeyDownArrowMovesFocusAndRequestsSelectionIncludingMissingGeometry()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = View() with
        {
            Shapes =
            [
                View().Shapes[0],
                new DmnDiagramShape { Key = "second", Kind = DmnDiagramShapeKind.InputData, Name = "Input" },
            ],
        };
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "ArrowRight" });

        Assert.NotNull(request);
        Assert.Equal("second", request.Element!.Key);
        Assert.Equal("0", diagram.Find("[data-dmn-key='second']").GetAttribute("tabindex"));
        Assert.Equal("-1", diagram.Find("[data-dmn-key='first']").GetAttribute("tabindex"));
        Assert.Single(diagram.FindAll("[role='button'][tabindex='0']"));
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void KeyDownShiftArrowRequestsSelectionExtension()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = View() with { Shapes = [View().Shapes[0], Shape("second")] };
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "ArrowDown", ShiftKey = true });

        Assert.Equal(DmnDiagramSelectionMode.Extend, request!.Mode);
        Assert.Equal("second", request.Element!.Key);
    }

    [Theory]
    [InlineData("Home", "first")]
    [InlineData("End", "third")]
    public void KeyDownHomeOrEndFocusesTheCorrespondingItem(string key, string expected)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = View() with
        {
            Shapes = [View().Shapes[0], Shape("second") with { IsSelected = true }, Shape("third")],
        };
        DmnDiagramSelectionRequest? request = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.SelectionRequested, value => request = value));

        diagram.Find("[data-dmn-key='second']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = key });

        Assert.Equal(expected, request!.Element!.Key);
        Assert.Equal("0", diagram.Find($"[data-dmn-key='{expected}']").GetAttribute("tabindex"));
    }

    [Fact]
    public void KeyDownArrowAtBoundaryDoesNotWrap()
    {
        var requests = new List<DmnDiagramSelectionRequest>();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, requests.Add));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "ArrowLeft" });

        Assert.Empty(requests);
        Assert.Equal("0", diagram.Find("[data-dmn-key='first']").GetAttribute("tabindex"));
    }

    [Fact]
    public void KeyDownTabOrUnrelatedKeyDoesNotChangeSelection()
    {
        var requests = new List<DmnDiagramSelectionRequest>();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, requests.Add));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Tab" });

        Assert.Empty(requests);
        Assert.Equal("0", diagram.Find("[data-dmn-key='first']").GetAttribute("tabindex"));
    }

    [Fact]
    public void KeyDownEnterInReadOnlyRequestsSelectionAndInspection()
    {
        DmnDiagramSelectionRequest? selection = null;
        DmnDiagramGestureRequest? gesture = null;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.ReadOnly, true)
            .Add(component => component.SelectionRequested, value => selection = value)
            .Add(component => component.GestureRequested, value => gesture = value));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal("first", selection!.Element!.Key);
        Assert.Equal(DmnDiagramGestureKind.Inspect, gesture!.Kind);
        Assert.Equal("decision-1", gesture.Element.SemanticId);
    }

    [Theory]
    [InlineData("Delete", DmnDiagramGestureKind.Delete)]
    [InlineData("F2", DmnDiagramGestureKind.Rename)]
    public void KeyDownEditGestureInReadOnlyDoesNotRequestAnEdit(string key, DmnDiagramGestureKind ignored)
    {
        var requests = new List<DmnDiagramGestureRequest>();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.ReadOnly, true)
            .Add(component => component.GestureRequested, requests.Add));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = key });

        Assert.Empty(requests);
        Assert.NotEqual(DmnDiagramGestureKind.Inspect, ignored);
    }

    [Theory]
    [InlineData("Delete", DmnDiagramGestureKind.Delete)]
    [InlineData("F2", DmnDiagramGestureKind.Rename)]
    public void KeyDownEditGestureWhenEnabledOnlyRequestsTheGesture(string key, DmnDiagramGestureKind expected)
    {
        DmnDiagramGestureRequest? request = null;
        var view = View();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.ReadOnly, false)
            .Add(component => component.GestureRequested, value => request = value));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = key });

        Assert.Equal(expected, request!.Kind);
        Assert.Equal("first", request.Element.Key);
        Assert.Single(view.Shapes);
        Assert.Equal("decision-1", view.Shapes[0].SemanticId);
    }

    [Fact]
    public void KeyDownRepeatedDeleteDoesNotEmitRepeatedGesture()
    {
        var requests = new List<DmnDiagramGestureRequest>();
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.ReadOnly, false)
            .Add(component => component.GestureRequested, requests.Add));

        diagram.Find("[data-dmn-key='first']").TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = "Delete", Repeat = true });

        Assert.Empty(requests);
    }

    [Fact]
    public void DoubleClickReadOnlyEdgeRequestsInspection()
    {
        DmnDiagramGestureRequest? request = null;
        var edge = new DmnDiagramEdge
        {
            Key = "edge",
            EdgeId = "edge-di",
            SemanticId = "requirement",
            Kind = DmnDiagramEdgeKind.InformationRequirement,
            Waypoints = [new(0, 0), new(10, 10)],
        };
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, new DmnDiagramView { Edges = [edge] })
            .Add(component => component.GestureRequested, value => request = value));

        diagram.Find("[data-dmn-key='edge']").TriggerEvent("ondblclick", new MouseEventArgs());

        Assert.Equal(DmnDiagramGestureKind.Inspect, request!.Kind);
        Assert.Equal(new DmnDiagramElementReference(DmnDiagramElementKind.Edge, "edge", "edge-di", "requirement"), request.Element);
    }

    [Fact]
    public async Task FocusExistingItemUsesFrameworkFocusInteropAsync()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, View()));

        var focused = await diagram.InvokeAsync(() => diagram.Instance.FocusAsync());

        Assert.True(focused);
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task FocusEmptyDiagramReturnsFalseAsync()
    {
        var diagram = Render<DmnDiagram>();

        var focused = await diagram.InvokeAsync(() => diagram.Instance.FocusAsync());

        Assert.False(focused);
    }

    [Fact]
    public void RenderDuplicateShapeHandlesThrowsInsteadOfMergingElements()
    {
        var view = new DmnDiagramView { Shapes = [Shape("same"), Shape("same")] };

        var error = Assert.Throws<ArgumentException>(() => Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view)));

        Assert.Contains("Duplicate", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderSameHandleForShapeAndEdgeKeepsTheirKindsDistinct()
    {
        var view = new DmnDiagramView
        {
            Shapes = [Shape("same")],
            Edges = [new DmnDiagramEdge { Key = "same", Waypoints = [new(0, 0), new(1, 1)] }],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Equal(2, diagram.FindAll("[data-dmn-key='same']").Count);
        Assert.Single(diagram.FindAll("[role='button'][tabindex='0']"));
    }

    [Fact]
    public void ClickCallbackFailurePropagatesToTheHost()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, View())
            .Add(component => component.SelectionRequested, (DmnDiagramSelectionRequest _) =>
                throw new InvalidOperationException("host callback failed")));

        var error = Assert.Throws<InvalidOperationException>(() => diagram.Find("[data-dmn-key='first']").Click());

        Assert.Equal("host callback failed", error.Message);
    }

    private static DmnDiagramView View() => new()
    {
        Shapes =
        [
            Shape("first") with { ShapeId = "shape-1", SemanticId = "decision-1" },
        ],
    };

    private static DmnDiagramShape Shape(string key) => new()
    {
        Key = key,
        Kind = DmnDiagramShapeKind.Decision,
        Name = key,
        Bounds = new DmnDiagramBounds(0, 0, 100, 50),
    };
}
