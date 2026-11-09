using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
#if !STANDARD_DMN
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.FluentUI.AspNetCore.Components;
using FluentIcons = Microsoft.FluentUI.AspNetCore.Components.Icons;
#endif

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Contracts;

public sealed class DmnMenuParityTests : BunitContext
{
    private const string Source = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
          xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
          xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
          xmlns:t="urn:menu" id="defs" namespace="urn:menu">
          <decision id="decision" name="Eligibility"/>
          <textAnnotation id="annotation"><text>Note</text></textAnnotation>
          <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
            <dmndi:DMNShape id="decisionShape" dmnElementRef="t:decision"><dc:Bounds x="100" y="100" width="160" height="80"/></dmndi:DMNShape>
            <dmndi:DMNShape id="noteShape" dmnElementRef="t:annotation"><dc:Bounds x="300" y="100" width="120" height="80"/></dmndi:DMNShape>
          </dmndi:DMNDiagram></dmndi:DMNDI>
        </definitions>
        """;

    public DmnMenuParityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
#if STANDARD_DMN
        Services.AddDmnEditor();
#else
        Services.AddFluentUIComponents();
        Services.AddFluentDmnEditor();
#endif
    }

    [Fact]
    public async Task SelectionWithoutAppendOffersCommonActions()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Source).Document, "menu");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = canvas.Projection.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.TextAnnotation).Key;
        var guard = await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(new DmnContextualActionsState
        {
            Key = key,
            X = 100,
            Y = 100,
            Width = 120,
            Height = 80,
            Guard = guard,
        }, session.CaptureGuard()));

        Assert.Empty(editor.FindAll("[data-dmn-append]"));
        Assert.NotNull(editor.Find("[data-dmn-action='rename']"));
        Assert.NotNull(editor.Find("[data-dmn-action='delete']"));
        Assert.Equal("menu", editor.Find("[data-dmn-action='more']").GetAttribute("aria-haspopup"));
#if STANDARD_DMN
        var glyphs = editor.FindAll(".dmn-actions__glyph");
        Assert.Collection(glyphs,
            glyph => Assert.Equal("\u270e", glyph.TextContent),
            glyph => Assert.Equal("\u2715", glyph.TextContent),
            glyph => Assert.Equal("\u22ef", glyph.TextContent));
        Assert.All(glyphs, glyph => Assert.Equal("true", glyph.GetAttribute("aria-hidden")));
#else
        var actions = editor.FindComponent<FluentDmnContextualActions>();
        Assert.Single(actions.FindComponents<FluentIcon<FluentIcons.Regular.Size20.Edit>>());
        Assert.Single(actions.FindComponents<FluentIcon<FluentIcons.Regular.Size20.Delete>>());
        Assert.Single(actions.FindComponents<FluentIcon<FluentIcons.Regular.Size20.MoreHorizontal>>());
#endif
    }

    [Fact]
    public async Task HostMenuShowsSemanticFormRejectsStaleRequestsAndClosesOnExternalEdit()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Source).Document, "menu");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = canvas.Projection.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.Decision).Key;
        await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        var request = new DmnContextMenuState
        {
            Key = key,
            X = 100,
            Y = 50,
            Guard = session.CaptureGuard(),
            Commands = [new() { Command = "rename", Label = "Rename" }, new() { Command = "delete", Label = "Delete" }],
        };
        await editor.InvokeAsync(() => bridge.ContextMenuRequestedAsync(request));
        Assert.Equal("Eligibility", editor.Find(".dmn-menu").GetAttribute("aria-label"));
        Assert.Equal(2, editor.FindAll(".dmn-menu [data-dmn-command]").Count);
        Assert.NotEmpty(editor.FindAll(".dmn-menu [data-dmn-field]"));
        Assert.Empty(editor.FindAll(".dmn-menu .dmn-properties__outline"));
#if STANDARD_DMN
        Assert.Collection(editor.FindAll(".dmn-menu [data-dmn-command]"),
            button => Assert.Equal("Rename", button.TextContent.Trim()),
            button => Assert.Equal("Delete", button.TextContent.Trim()));
        Assert.All(editor.FindAll(".dmn-menu [data-dmn-command]"), button => Assert.Empty(button.Children));
#else
        var menuButtons = editor.FindComponents<FluentButton>()
            .Where(button => button.Instance.AdditionalAttributes?.ContainsKey("data-dmn-command") == true).ToArray();
        Assert.Collection(menuButtons,
            button => Assert.IsType<FluentIcons.Regular.Size20.Edit>(button.Instance.IconStart),
            button => Assert.IsType<FluentIcons.Regular.Size20.Delete>(button.Instance.IconStart));
        Assert.All(menuButtons, button => Assert.True(button.Instance.IconOnly));
#endif

#if STANDARD_DMN
        var form = editor.FindComponent<DmnPropertyForm>().Instance;
#else
        var form = editor.FindComponent<FluentDmnPropertyForm>().Instance;
#endif
        await editor.InvokeAsync(() => form.EditStarted.InvokeAsync());
        var decision = session.Document.DrgElements.OfType<DmnDecision>().Single();
        await editor.InvokeAsync(() => session.Execute(new DmnSetDecisionPropertyCommand(
            decision.Handle, DmnDecisionProperty.Name, "Changed")));
        Assert.NotEmpty(editor.FindAll(".dmn-menu"));
        await editor.InvokeAsync(() => form.EditCompleted.InvokeAsync(
            DmnEditResult.Reject("DMN_STALE_STATE", "The draft belongs to an older revision.")));
        Assert.Empty(editor.FindAll(".dmn-menu"));
        await editor.InvokeAsync(() => bridge.ContextMenuRequestedAsync(request));
        Assert.Empty(editor.FindAll(".dmn-menu"));
    }

    private IRenderedComponent<DynamicComponent> RenderEditor(DmnEditorSession session) =>
        Render<DynamicComponent>(builder => builder
#if STANDARD_DMN
            .Add(component => component.Type, typeof(DmnEditor))
#else
            .Add(component => component.Type, typeof(FluentDmnEditor))
#endif
            .Add(component => component.Parameters, new Dictionary<string, object> { ["Session"] = session }));
}
