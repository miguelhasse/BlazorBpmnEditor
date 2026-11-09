using System.Text.Json;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnJointDiagramTests : BunitContext
{
    private const string ModulePath = "./_content/Hasseware.AspNetCore.Components.Dmn/Hasseware.AspNetCore.Components.Dmn.lib.module.js";

    [Fact]
    public void RedundantRendersDoNotResendTheCanvasState()
    {
        Services.AddLocalization();
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("mountDmnJointDiagram", _ => true).SetVoidResult();
        module.SetupVoid("updateDmnJointDiagram", _ => true).SetVoidResult();
        module.Setup<bool>("patchDmnJointDiagram", _ => true).SetResult(false);
        using var session = new DmnEditorSession(ReadFixture(), "source");
        var projection = DmnDiagramProjector.Project(session.Document);
        var rendered = Render<DmnJointDiagram>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Projection, projection));
        rendered.WaitForAssertion(() => Assert.Single(module.Invocations["mountDmnJointDiagram"]));

        rendered.Render();
        rendered.Render(parameters => parameters.Add(component => component.Projection, projection));

        Assert.Empty(module.Invocations["updateDmnJointDiagram"]);

        session.ArmTool(DmnDiagramShapeKind.Decision);
        rendered.Render();
        rendered.Render();
        rendered.Render(parameters => parameters.Add(component => component.Projection, DmnDiagramProjector.Project(session.Document)));

        // A refused patch (the canvas holds another revision) falls back to the whole view.
        rendered.WaitForAssertion(() => Assert.Equal(2, module.Invocations["updateDmnJointDiagram"].Count));
        Assert.Equal(2, module.Invocations["patchDmnJointDiagram"].Count);
    }

    [Fact]
    public void AcceptedPatchesSendOnlyChangedItems()
    {
        Services.AddLocalization();
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("mountDmnJointDiagram", _ => true).SetVoidResult();
        module.Setup<bool>("patchDmnJointDiagram", _ => true).SetResult(true);
        using var session = new DmnEditorSession(ReadFixture(), "source");
        var rendered = Render<DmnJointDiagram>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Projection, DmnDiagramProjector.Project(session.Document)));
        rendered.WaitForAssertion(() => Assert.Single(module.Invocations["mountDmnJointDiagram"]));

        session.ArmTool(DmnDiagramShapeKind.Decision);
        rendered.Render(parameters => parameters.Add(component => component.Projection, DmnDiagramProjector.Project(session.Document)));

        rendered.WaitForAssertion(() => Assert.Single(module.Invocations["patchDmnJointDiagram"]));
        var invocation = module.Invocations["patchDmnJointDiagram"][0];
        using var patch = JsonDocument.Parse(JsonSerializer.Serialize(invocation.Arguments[1], JsonSerializerOptions.Web));
        Assert.Equal(0, patch.RootElement.GetProperty("baseRevision").GetInt32());
        Assert.Equal(1, patch.RootElement.GetProperty("revision").GetInt32());
        Assert.Empty(patch.RootElement.GetProperty("shapes").EnumerateArray());
        Assert.Empty(patch.RootElement.GetProperty("edges").EnumerateArray());
        Assert.Empty(module.Invocations["updateDmnJointDiagram"]);
    }

    [Fact]
    public async Task CanvasLabelEditRequestOpensEditorAndEnterRenamesElement()
    {
        Services.AddLocalization();
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("mountDmnJointDiagram", _ => true).SetVoidResult();
        module.Setup<bool>("patchDmnJointDiagram", _ => true).SetResult(true);
        module.Setup<bool>("focusDmnJointDiagram", _ => true).SetResult(true);
        JSInterop.SetupVoid(invocation => invocation.Identifier.EndsWith("focus", StringComparison.Ordinal)).SetVoidResult();
        using var session = new DmnEditorSession(ReadFixture(), "source");
        var projection = DmnDiagramProjector.Project(session.Document);
        var decision = projection.View.Shapes.First(shape => shape.Kind == DmnDiagramShapeKind.Decision && shape.Bounds is not null);
        var rendered = Render<DmnJointDiagram>(parameters => parameters
            .Add(component => component.Session, session)
            .Add(component => component.Projection, projection));
        rendered.WaitForAssertion(() => Assert.Single(module.Invocations["mountDmnJointDiagram"]));
        var bridge = Assert.IsType<DotNetObjectReference<DmnJointDiagramEventBridge>>(module.Invocations["mountDmnJointDiagram"][0].Arguments[4]).Value;

        await rendered.InvokeAsync(() => bridge.LabelEditRequestedAsync(new DmnLabelEditRequest
        {
            Key = decision.Key,
            Text = decision.Name ?? string.Empty,
            Width = 120,
            Height = 20,
            FontSize = 12,
            LineHeight = 14.4,
        }, session.CaptureGuard()));
        var input = rendered.Find(".dmn-label-editor textarea");
        input.Input("Renamed on canvas");
        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        rendered.WaitForAssertion(() => Assert.Empty(rendered.FindAll(".dmn-label-editor")));
        Assert.Contains(DmnDiagramProjector.Project(session.Document).View.Shapes, shape => shape.Key == decision.Key && shape.Name == "Renamed on canvas");
        Assert.Single(module.Invocations["focusDmnJointDiagram"]);
    }

    private static DmnDocument ReadFixture() => DmnXmlReader.Read(
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "drd-multiple-diagrams.dmn")).AsMemory()).Document;
}
