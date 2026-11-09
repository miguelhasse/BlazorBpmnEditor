using System.Text;
using AngleSharp.Dom;
using Bunit;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Resources;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Validation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using DmnDiagnosticSeverity = Hasseware.AspNetCore.Components.Dmn.Validation.DmnDiagnosticSeverity;
#if !STANDARD_DMN
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.FluentUI.AspNetCore.Components;
#endif

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Contracts;

/// <summary>
/// The composition contract both DMN kits share with the BPMN editors: landmarked regions, replaceable
/// parts, the stencil listbox, toolbar viewport commands, the property panel, the validation footer and
/// the in-canvas logic drill-down.
/// </summary>
public sealed class DmnKitParityTests : BunitContext
{
    private const string Source = """
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                     xmlns:v="urn:vendor" id="defs" namespace="urn:parity">
          <decision id="decision" name="Original">
            <extensionElements><v:setting>preserve me</v:setting></extensionElements>
            <literalExpression id="expression"><text>1 + 1</text></literalExpression>
          </decision>
        </definitions>
        """;

    private const string Diagram = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
          xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
          xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
          xmlns:t="urn:canvas" id="defs" namespace="urn:canvas">
          <inputData id="input" name="Applicant"/>
          <decision id="decision" name="Eligibility">
            <literalExpression id="expression"><text>true</text></literalExpression>
          </decision>
          <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
            <dmndi:DMNShape id="inputShape" dmnElementRef="t:input"><dc:Bounds x="10" y="20" width="100" height="60"/></dmndi:DMNShape>
            <dmndi:DMNShape id="decisionShape" dmnElementRef="t:decision"><dc:Bounds x="300" y="200" width="120" height="80"/></dmndi:DMNShape>
          </dmndi:DMNDiagram></dmndi:DMNDI>
        </definitions>
        """;

    public DmnKitParityTests()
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
    public async Task PropertyFormEditsRequirementMetadataWithoutAnOutlineAndBracketsItsEdits()
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        using var session = new DmnEditorSession(document, "properties");
        var requirement = document.DrgElements.OfType<DmnDecision>().First().Requirements.Single();
        session.Select(new DmnEditorSelection(requirement.Handle));
        var events = new List<string>();
        var editor = RenderEditor(session, new()
        {
            ["PanelContent"] = PropertyForm(
                () => events.Add($"start:{session.Revision}"),
                result => events.Add($"end:{session.Revision}:{result.IsSuccess}")),
        });

        Assert.Empty(editor.FindAll(".dmn-properties__outline"));
        Assert.Single(editor.FindAll("[data-dmn-property-form]"));
        await CommitFieldAsync(editor, $"{requirement.Handle}:Label", "Dependency");
        await CommitFieldAsync(editor, $"{requirement.Handle}:Description", "Metadata");

        var updated = session.Document.DrgElements.OfType<DmnDecision>().First().Requirements.Single();
        Assert.Equal("Dependency", updated.Label);
        Assert.Equal("Metadata", updated.Description);
        Assert.Equal("start:0|end:1:True|start:1|end:2:True", string.Join('|', events));
        var export = DmnXmlWriter.Write(session.Document);
        Assert.True(export.Success);
        var roundTrip = DmnXmlReader.Read(Encoding.UTF8.GetString(export.Bytes!)).Document;
        var restored = roundTrip.DrgElements.OfType<DmnDecision>().First().Requirements.Single();
        Assert.Equal("Dependency", restored.Label);
        Assert.Equal("Metadata", restored.Description);
        Assert.Equal("#input", restored.Source?.Href);
    }

    [Fact]
    public async Task PropertyFormUsesReconnectForEndpointsAndPreservesSourceBackedRequirementOwnership()
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        using var session = new DmnEditorSession(document, "properties");
        var requirement = document.DrgElements.OfType<DmnDecision>().First().Requirements.Single();
        session.Select(new DmnEditorSelection(requirement.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var input = document.DrgElements.OfType<DmnInputData>().Last();
        var originalDiagram = session.Document.DiagramInterchange;

        AssertSelector(editor, $"{requirement.Handle}:Source");
        AssertReadOnlyField(editor, $"{requirement.Handle}:Target");
        await SelectPropertyAsync(editor, $"{requirement.Handle}:Source", input.Handle.ToString());

        var updated = session.Document.DrgElements.OfType<DmnDecision>().First().Requirements.Single();
        Assert.Equal("#input2", updated.Source?.Href);
        Assert.Equal(requirement.Handle, updated.Handle);
        Assert.Equal(originalDiagram!.Diagrams.SelectMany(item => item.Elements),
            session.Document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements));
        Assert.True(session.CanUndo);
    }

    [Fact]
    public async Task PropertyFormUsesTypedAssociationDirectionAndEndpointSelectors()
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        using var session = new DmnEditorSession(document, "properties");
        var association = document.Artifacts.OfType<DmnAssociation>().Single();
        session.Select(new DmnEditorSelection(association.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var input = document.DrgElements.OfType<DmnInputData>().Last();
        var geometry = session.Document.DiagramInterchange;

        AssertSelector(editor, $"{association.Handle}:AssociationDirection");
        AssertSelector(editor, $"{association.Handle}:Source");
        AssertSelector(editor, $"{association.Handle}:Target");
        await SelectPropertyAsync(editor, $"{association.Handle}:AssociationDirection", "Both");
        await SelectPropertyAsync(editor, $"{association.Handle}:Source", input.Handle.ToString());

        var updated = session.Document.Artifacts.OfType<DmnAssociation>().Single();
        Assert.Equal("Both", updated.AssociationDirection);
        Assert.Equal("#input2", updated.Source?.Href);
        Assert.Equal(geometry!.Diagrams.SelectMany(item => item.Elements),
            session.Document.DiagramInterchange!.Diagrams.SelectMany(item => item.Elements));
        Assert.True(DmnXmlWriter.Write(session.Document).Success);
    }

    [Fact]
    public void PropertyFormRetainsUnresolvedReferencesAndUnknownSelectorValues()
    {
        var source = RelationshipSource
            .Replace("associationDirection=\"None\"", "associationDirection=\"VendorDirection\"", StringComparison.Ordinal)
            .Replace("<sourceRef href=\"#input\"/>", "<sourceRef href=\"external.dmn#input\"/>", StringComparison.Ordinal);
        var document = DmnXmlReader.Read(source).Document;
        using var session = new DmnEditorSession(document, "properties");
        var originalExport = DmnXmlWriter.Write(session.Document);
        var association = document.Artifacts.OfType<DmnAssociation>().Single();
        session.Select(new DmnEditorSelection(association.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });

        AssertReadOnlyField(editor, $"{association.Handle}:Source");
        Assert.Contains("external.dmn#input", editor.Find("[data-dmn-property-form]").InnerHtml);
        Assert.Contains("VendorDirection", editor.Find("[data-dmn-property-form]").InnerHtml);
        Assert.False(session.CanUndo);
        var export = DmnXmlWriter.Write(session.Document);
        Assert.True(export.Success);
        Assert.Equal(originalExport.Bytes, export.Bytes);
    }

    [Fact]
    public async Task PropertyFormClearRemovesOptionalMetadata()
    {
        var document = DmnXmlReader.Read(RelationshipSource
            .Replace("<association id=\"association\"", "<association label=\"Optional\" id=\"association\"", StringComparison.Ordinal)).Document;
        using var session = new DmnEditorSession(document, "properties");
        var association = document.Artifacts.OfType<DmnAssociation>().Single();
        session.Select(new DmnEditorSelection(association.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var key = $"{association.Handle}:Label";

        await editor.Find($"[data-dmn-field='{key}'] [data-dmn-action='clear-field']").ClickAsync(new MouseEventArgs());

        Assert.Null(session.Document.Artifacts.OfType<DmnAssociation>().Single().Label);
        var export = DmnXmlWriter.Write(session.Document);
        Assert.True(export.Success);
        Assert.Null(DmnXmlReader.Read(Encoding.UTF8.GetString(export.Bytes!)).Document.Artifacts.OfType<DmnAssociation>().Single().Label);
    }

    [Theory]
    [InlineData(DiagramServiceMembershipKind.OutputDecision)]
    [InlineData(DiagramServiceMembershipKind.EncapsulatedDecision)]
    [InlineData(DiagramServiceMembershipKind.InputDecision)]
    [InlineData(DiagramServiceMembershipKind.InputData)]
    public async Task PropertyFormAddsAndRemovesEachServiceMembershipWithoutTouchingGeometry(DiagramServiceMembershipKind kind)
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        var service = new DmnDecisionService
        {
            Id = "service",
            Name = "Service",
        };
        document = document with { DrgElements = document.DrgElements.Add(service) };
        using var session = new DmnEditorSession(document, "properties");
        session.Select(new DmnEditorSelection(service.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var member = document.DrgElements.First(item =>
            kind == DiagramServiceMembershipKind.InputData ? item is DmnInputData : item is DmnDecision);
        var key = $"{service.Handle}:{kind}:{member.Handle}";
        var geometry = session.Document.DiagramInterchange;

        AssertSelector(editor, key);
        await SelectPropertyAsync(editor, key, "true");
        Assert.True(ServiceReferences().Any(reference => reference.Href == $"#{member.Id}"),
            editor.FindAll(".dmn-editor__notices") is { Count: > 0 } notices ? notices[0].TextContent : null);
        await SelectPropertyAsync(editor, key, "false");
        Assert.DoesNotContain(ServiceReferences(), reference => reference.Href == $"#{member.Id}");
        Assert.Equal(geometry, session.Document.DiagramInterchange);
        Assert.Empty(session.Document.DrgElements.OfType<DmnDecisionService>().Single().InputData);

        IEnumerable<DmnElementReference> ServiceReferences()
        {
            var updated = session.Document.DrgElements.OfType<DmnDecisionService>().Single();
            return kind switch
            {
                DiagramServiceMembershipKind.OutputDecision => updated.OutputDecisions,
                DiagramServiceMembershipKind.EncapsulatedDecision => updated.EncapsulatedDecisions,
                DiagramServiceMembershipKind.InputDecision => updated.InputDecisions,
                _ => updated.InputData,
            };
        }
    }

    [Fact]
    public async Task PropertyFormPreservesUnresolvedServiceMembersAndReportsUnsafeAdditions()
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        var service = new DmnDecisionService
        {
            Id = "service",
            Name = "Service",
            InputData = [new DmnElementReference { Href = "external.dmn#input" }],
        };
        document = document with { DrgElements = document.DrgElements.Add(service) };
        using var session = new DmnEditorSession(document, "properties");
        session.Select(new DmnEditorSelection(service.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var member = document.DrgElements.OfType<DmnDecision>().Single();
        var original = DmnXmlWriter.Write(session.Document);

        Assert.Contains("external.dmn#input", editor.Find("[data-dmn-property-form]").InnerHtml);
        await SelectPropertyAsync(editor, $"{service.Handle}:OutputDecision:{member.Handle}", "true");

        Assert.Equal(original.Bytes, DmnXmlWriter.Write(session.Document).Bytes);
        Assert.Contains("DMN_DRD_UNRESOLVED_DEPENDENCY", editor.Find(".dmn-editor__notices").TextContent);
    }

    [Fact]
    public async Task PropertyFormRefusesAStaleSelectorAndDisablesSelectorsInReadOnlyMode()
    {
        var document = DmnXmlReader.Read(RelationshipSource).Document;
        using var session = new DmnEditorSession(document, "properties");
        var association = document.Artifacts.OfType<DmnAssociation>().Single();
        session.Select(new DmnEditorSelection(association.Handle));
        var editor = RenderEditor(session, new() { ["PanelContent"] = PropertyForm() });
        var key = $"{association.Handle}:AssociationDirection";
#if STANDARD_DMN
        editor.Find($"[data-dmn-field='{key}'] select").Focus();
#else
        var field = editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == key);
        field.FindComponent<FluentSelect<DmnPropertyOption, string>>().Find("[blazor\\:onfocusin]").FocusIn();
#endif
        await editor.InvokeAsync(() => session.Execute(new DmnDiagramSetElementPropertyCommand(
            association.Handle, DiagramElementProperty.Label, "External edit")));
        await SelectPropertyAsync(editor, key, "Both");
        Assert.NotEqual("Both", session.Document.Artifacts.OfType<DmnAssociation>().Single().AssociationDirection);

        await editor.InvokeAsync(() => session.SetReadOnly(true));
#if STANDARD_DMN
        Assert.True(editor.Find($"[data-dmn-field='{key}'] select").HasAttribute("disabled"));
#else
        Assert.True(editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == key)
            .FindComponent<FluentSelect<DmnPropertyOption, string>>().Instance.Disabled);
#endif
    }

    private const string RelationshipSource = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
          xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
          xmlns:di="http://www.omg.org/spec/DMN/20180521/DI/"
          xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
          xmlns:t="urn:properties" id="definitions" namespace="urn:properties">
          <inputData id="input" name="Input"/>
          <inputData id="input2" name="Other input"/>
          <decision id="decision" name="Decision">
            <informationRequirement id="requirement"><requiredInput href="#input"/></informationRequirement>
          </decision>
          <textAnnotation id="annotation"><text>Note</text></textAnnotation>
          <association id="association" associationDirection="None">
            <sourceRef href="#input"/><targetRef href="#annotation"/>
          </association>
          <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
            <dmndi:DMNShape id="inputShape" dmnElementRef="t:input"><dc:Bounds x="10" y="20" width="100" height="60"/></dmndi:DMNShape>
            <dmndi:DMNShape id="input2Shape" dmnElementRef="t:input2"><dc:Bounds x="10" y="120" width="100" height="60"/></dmndi:DMNShape>
            <dmndi:DMNShape id="decisionShape" dmnElementRef="t:decision"><dc:Bounds x="300" y="20" width="120" height="80"/></dmndi:DMNShape>
            <dmndi:DMNShape id="annotationShape" dmnElementRef="t:annotation"><dc:Bounds x="300" y="220" width="120" height="80"/></dmndi:DMNShape>
            <dmndi:DMNEdge id="requirementEdge" dmnElementRef="t:requirement"><di:waypoint x="110" y="50"/><di:waypoint x="300" y="50"/></dmndi:DMNEdge>
            <dmndi:DMNEdge id="associationEdge" dmnElementRef="t:association"><di:waypoint x="110" y="50"/><di:waypoint x="300" y="250"/></dmndi:DMNEdge>
          </dmndi:DMNDiagram></dmndi:DMNDI>
        </definitions>
        """;

    private static RenderFragment PropertyForm(Action? started = null, Action<DmnEditResult>? completed = null) => builder =>
    {
#if STANDARD_DMN
        builder.OpenComponent<DmnPropertyForm>(0);
#else
        builder.OpenComponent<FluentDmnPropertyForm>(0);
#endif
        builder.AddAttribute(1, "EditStarted", EventCallback.Factory.Create(new object(), started ?? (() => { })));
        builder.AddAttribute(2, "EditCompleted", EventCallback.Factory.Create(new object(), completed ?? (_ => { })));
        builder.CloseComponent();
    };

    private static void AssertSelector(IRenderedComponent<DynamicComponent> editor, string key)
    {
#if STANDARD_DMN
        Assert.NotNull(editor.Find($"[data-dmn-field='{key}'] select"));
#else
        Assert.NotNull(editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == key)
            .FindComponent<FluentSelect<DmnPropertyOption, string>>());
#endif
    }

    private static void AssertReadOnlyField(IRenderedComponent<DynamicComponent> editor, string key)
    {
#if STANDARD_DMN
        Assert.True(editor.Find($"[data-dmn-field='{key}'] input").HasAttribute("readonly"));
#else
        var label = editor.Find($"[data-dmn-field='{key}'] label span").TextContent;
        var control = editor.FindComponents<FluentTextInput>().Single(field => field.Instance.AriaLabel == label);
        Assert.True(control.Instance.ReadOnly);
#endif
    }

    private static async Task SelectPropertyAsync(IRenderedComponent<DynamicComponent> editor, string key, string value)
    {
#if STANDARD_DMN
        editor.Find($"[data-dmn-field='{key}'] select").Change(value);
        await Task.CompletedTask;
#else
        var field = editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == key);
        var select = field.FindComponent<FluentSelect<DmnPropertyOption, string>>();
        await select.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(value));
#endif
    }

    [Fact]
    public async Task ProjectionIsReusedForAccessChangesButRebuiltForSelectionAndDocumentChanges()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "projection");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var original = canvas.Projection;
        var guard = session.CaptureGuard();

        await editor.InvokeAsync(() => session.SetReadOnly(true));
        Assert.True(canvas.ReadOnly);
        Assert.Same(original, canvas.Projection);
        Assert.False(session.IsCurrent(guard));
        await editor.InvokeAsync(() => session.SetReadOnly(false));
        Assert.Same(original, canvas.Projection);

        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = original.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.Decision).Key;
        await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        Assert.NotSame(original, canvas.Projection);
        Assert.True(canvas.Projection.View.Shapes.Single(shape => shape.Key == key).IsSelected);

        var selected = canvas.Projection;
        var replacement = DmnXmlReader.Read(Diagram.Replace("Eligibility", "Updated", StringComparison.Ordinal)).Document;
        await editor.InvokeAsync(() => session.Reset(replacement, "replacement"));
        Assert.NotSame(selected, canvas.Projection);
        Assert.Contains(canvas.Projection.View.Shapes, shape => shape.Name == "Updated");
    }

    [Fact]
    public async Task ContextualActionsAreLocalizedPositionedAndDispatchTheCurrentGuard()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "toolbar");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var key = canvas.Projection.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.Decision).Key;
        var guard = await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        var state = new DmnContextualActionsState
        {
            Key = key,
            X = 10d,
            Y = 20d,
            Width = 160d,
            Height = 60d,
            AppendKinds = [DmnDiagramShapeKind.Decision, DmnDiagramShapeKind.InputData, DmnDiagramShapeKind.KnowledgeSource],
            Guard = guard,
        };
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state, session.CaptureGuard()));

        var toolbar = editor.Find(".dmn-actions");
        Assert.Equal("toolbar", toolbar.GetAttribute("role"));
        Assert.Equal("vertical", toolbar.GetAttribute("aria-orientation"));
        Assert.Equal("left:196px;top:20px;", toolbar.GetAttribute("style"));
        Assert.Equal(3, editor.FindAll("[data-dmn-append]").Count);
        Assert.All(editor.FindAll("[data-dmn-append]"), button =>
        {
            Assert.False(string.IsNullOrWhiteSpace(button.GetAttribute("aria-label")));
            Assert.Equal(button.GetAttribute("aria-label"), button.GetAttribute("title"));
            Assert.NotNull(button.QuerySelector("svg path"));
        });

        await editor.Find("[data-dmn-append='2']").ClickAsync(new MouseEventArgs());

        var invocation = Assert.Single(JSInterop.Invocations, call => call.Identifier == "executeDmnAppendAction");
        Assert.Equal(key, invocation.Arguments[1]);
        Assert.Equal(DmnDiagramShapeKind.InputData, invocation.Arguments[2]);
        Assert.Equal(guard, invocation.Arguments[3]);
        Assert.False(session.CanUndo);

        var fallback = editor.FindComponent<DmnDiagram>();
        var fallbackRenderCount = fallback.RenderCount;
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state with { X = 110d, Y = -30d }, session.CaptureGuard()));
        Assert.Equal(fallbackRenderCount, fallback.RenderCount);
        Assert.Equal("left:296px;top:-30px;", editor.Find(".dmn-actions").GetAttribute("style"));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(null, session.CaptureGuard()));
        Assert.Empty(editor.FindAll(".dmn-actions"));
    }

    [Fact]
    public async Task ContextualActionsIgnoreStaleAnchorsAndHideForMultipleSelectionReadOnlyAndDrillDown()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "toolbar");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var bridge = new DmnJointDiagramEventBridge(canvas);
        var keys = canvas.Projection.View.Shapes.Select(shape => shape.Key).ToArray();
        var decision = session.Document.DrgElements.OfType<DmnDecision>().Single();
        var key = canvas.Projection.View.Shapes.Single(shape => shape.Kind == DmnDiagramShapeKind.Decision).Key;
        var guard = await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        var state = new DmnContextualActionsState
        {
            Key = key,
            Width = 160d,
            Height = 60d,
            AppendKinds = [DmnDiagramShapeKind.Decision],
            Guard = guard,
        };
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state, session.CaptureGuard()));
        Assert.Single(editor.FindAll(".dmn-actions"));

        await editor.InvokeAsync(() => bridge.SelectManyAsync(keys, session.CaptureGuard()));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state, session.CaptureGuard()));
        Assert.Empty(editor.FindAll(".dmn-actions"));

        guard = await editor.InvokeAsync(() => bridge.SelectManyAsync([key], session.CaptureGuard()));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state with { Guard = guard }, session.CaptureGuard()));
        Assert.Single(editor.FindAll(".dmn-actions"));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(null, state.Guard!));
        Assert.Single(editor.FindAll(".dmn-actions"));
        await editor.InvokeAsync(() => session.SetReadOnly(true));
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state, session.CaptureGuard()));
        Assert.Empty(editor.FindAll(".dmn-actions"));

        await editor.InvokeAsync(() => session.SetReadOnly(false));
        guard = session.CaptureGuard();
        await editor.InvokeAsync(() => bridge.ContextualActionsChangedAsync(state with { Guard = guard }, session.CaptureGuard()));
        Assert.Single(editor.FindAll(".dmn-actions"));
        await editor.InvokeAsync(() => session.OpenLogic(decision.Handle));
        Assert.Empty(editor.FindAll(".dmn-actions"));
    }

    [Fact]
    public void EditingOptionsAndLegacyHighlightPrecedenceMatchAcrossKits()
    {
        var parsed = DmnXmlReader.Read(Encoding.UTF8.GetBytes(Diagram));
        using var session = new DmnEditorSession(parsed.Document!, "options-parity");
        var options = DmnEditingOptions.Default with
        {
            GridSize = 25d,
            HighlightDropTarget = false,
            Keyboard = DmnKeyboardOptions.Default with { Bindings = [new("copy", "k")] },
        };
        var editor = RenderEditor(session, new() { ["EditingOptions"] = options });
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        Assert.Same(options, canvas.EditingOptions);
        Assert.False(canvas.HighlightDropTarget);

        var overridden = RenderEditor(session, new() { ["EditingOptions"] = options, ["HighlightDropTarget"] = true });
        Assert.True(overridden.FindComponent<DmnJointDiagram>().Instance.HighlightDropTarget);
    }

    [Fact]
    public void RegionsAreLandmarkedLikeTheBpmnEditor()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);

        Assert.Equal("DMN editor", editor.Find("section[data-dmn-editor]").GetAttribute("aria-label"));
        Assert.Equal("Editor toolbar", editor.Find(".dmn-editor__toolbar [role='toolbar']").GetAttribute("aria-label"));
        Assert.Equal("Shapes", editor.Find(".dmn-editor__stencil[role='region']").GetAttribute("aria-label"));
        Assert.Equal("DMN stencil", editor.Find(".dmn-editor__stencil [role='listbox']").GetAttribute("aria-label"));
        var canvas = editor.Find(".dmn-editor__canvas[role='region']");
        Assert.Equal("Decision requirements diagram", canvas.GetAttribute("aria-label"));
        Assert.Equal("drd", canvas.GetAttribute("data-dmn-view"));
        Assert.Equal("Properties", editor.Find(".dmn-editor__panel[role='region']").GetAttribute("aria-label"));
        Assert.Equal("Validation", editor.Find(".dmn-editor__footer [data-dmn-validation][role='region']").GetAttribute("aria-label"));
        Assert.Empty(editor.FindAll(".dmn-properties__outline"));
    }

    [Fact]
    public void SlotsReplaceTheDefaultParts()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session, new()
        {
            ["ToolbarContent"] = Marker("toolbar"),
            ["StencilContent"] = Marker("stencil"),
            ["PanelContent"] = Marker("panel"),
            ["Footer"] = Marker("footer"),
            ["Dialogs"] = Marker("dialogs"),
            ["CanvasOverlays"] = Marker("overlay"),
        });

        Assert.Empty(editor.FindAll("[role='toolbar']"));
        Assert.Empty(editor.FindAll("[role='listbox']"));
        Assert.Empty(editor.FindAll("[data-dmn-properties]"));
        Assert.Empty(editor.FindAll("[data-dmn-validation]"));
        Assert.NotNull(editor.Find(".dmn-editor__toolbar [data-slot='toolbar']"));
        Assert.NotNull(editor.Find(".dmn-editor__stencil [data-slot='stencil']"));
        Assert.NotNull(editor.Find(".dmn-editor__panel [data-slot='panel']"));
        Assert.NotNull(editor.Find(".dmn-editor__footer [data-slot='footer']"));
        Assert.NotNull(editor.Find(".dmn-editor__canvas [data-slot='overlay']"));
        Assert.NotNull(editor.Find("[data-dmn-editor] > [data-slot='dialogs']"));
    }

    [Fact]
    public void RegionsCanBeHiddenAndTheStencilLeavesWhileReadOnly()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session, new()
        {
            ["ShowStencil"] = false,
            ["ShowPanel"] = false,
            ["ShowValidation"] = false,
        });
        Assert.Empty(editor.FindAll(".dmn-editor__stencil, .dmn-editor__panel, .dmn-editor__footer"));

        var readOnly = RenderEditor(session, new() { ["ReadOnly"] = true });
        Assert.Empty(readOnly.FindAll(".dmn-editor__stencil"));
        Assert.NotNull(readOnly.Find(".dmn-editor__panel"));
        Assert.Equal("Read-only", readOnly.Find("[role='toolbar'] [role='status']").TextContent.Trim());
    }

    [Fact]
    public void StencilFollowsTheBpmnListboxContract()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);

        var options = editor.FindAll("[role='listbox'] [role='option']");
        Assert.Equal(6, options.Count);
        Assert.Equal(2, editor.FindAll("[role='listbox'] [role='group']").Count);
        Assert.Equal(["0", "-1", "-1", "-1", "-1", "-1"], options.Select(option => option.GetAttribute("tabindex")));
        Assert.All(options, option =>
        {
            Assert.Equal("false", option.GetAttribute("aria-selected"));
            Assert.Equal("true", option.GetAttribute("draggable"));
            Assert.False(string.IsNullOrWhiteSpace(option.GetAttribute("title")));
            Assert.False(string.IsNullOrWhiteSpace(option.QuerySelector("svg.dmn-stencil__icon path.dmn-stencil__glyph")?.GetAttribute("d")));
            Assert.False(string.IsNullOrWhiteSpace(option.QuerySelector(".dmn-stencil__label")?.TextContent));
        });

        var decisionGlyph = Option(editor, DmnDiagramShapeKind.Decision).QuerySelector("path.dmn-stencil__glyph")!;
        Assert.Equal("currentColor", decisionGlyph.GetAttribute("fill"));
        Assert.Equal("none", decisionGlyph.GetAttribute("stroke"));

        var serviceGlyph = Option(editor, DmnDiagramShapeKind.DecisionService).QuerySelector("path.dmn-stencil__glyph")!;
        Assert.Equal("var(--dmn-surface-background, #fff)", serviceGlyph.GetAttribute("fill"));
        Assert.Equal("currentColor", serviceGlyph.GetAttribute("stroke"));
        Assert.Equal("2", serviceGlyph.GetAttribute("stroke-width"));

        Option(editor, DmnDiagramShapeKind.Decision).Click();
        Assert.Equal(DmnDiagramShapeKind.Decision, session.ArmedTool);
        Assert.Equal("true", Option(editor, DmnDiagramShapeKind.Decision).GetAttribute("aria-selected"));
        Option(editor, DmnDiagramShapeKind.Decision).Click();
        Assert.Null(session.ArmedTool);

        StencilKey(Option(editor, DmnDiagramShapeKind.InputData), "Enter");
        Assert.Equal(DmnDiagramShapeKind.InputData, session.ArmedTool);
        StencilKey(Option(editor, DmnDiagramShapeKind.InputData), "Escape");
        Assert.Null(session.ArmedTool);

        Option(editor, DmnDiagramShapeKind.TextAnnotation).DragStart();
        Assert.Equal(DmnDiagramShapeKind.TextAnnotation, session.ArmedTool);
        editor.InvokeAsync(() => session.SetReadOnly(true));
        editor.WaitForAssertion(() =>
        {
            Assert.Null(session.ArmedTool);
            Assert.Empty(editor.FindAll("[role='listbox']"));
        });
    }

    [Fact]
    public void StencilKeyboardRovesLikeAListbox()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);
        var kinds = editor.FindAll("[role='listbox'] [role='option']")
            .Select(option => (DmnDiagramShapeKind)int.Parse(option.GetAttribute("data-dmn-stencil")!, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();

        StencilKey(Option(editor, kinds[0]), "ArrowUp");
        AssertTabStop(editor, kinds[0]);
        StencilKey(Option(editor, kinds[0]), "ArrowDown");
        AssertTabStop(editor, kinds[1]);
        Assert.Contains(JSInterop.Invocations, invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus");
        StencilKey(Option(editor, kinds[1]), "End");
        AssertTabStop(editor, kinds[^1]);
        StencilKey(Option(editor, kinds[^1]), "ArrowRight");
        AssertTabStop(editor, kinds[^1]);
        StencilKey(Option(editor, kinds[^1]), "Home");
        AssertTabStop(editor, kinds[0]);
        Option(editor, kinds[2]).Focus();
        AssertTabStop(editor, kinds[2]);
        StencilKey(Option(editor, kinds[2]), "ArrowLeft");
        AssertTabStop(editor, kinds[1]);

        StencilKey(Option(editor, kinds[1]), " ");
        Assert.Equal(kinds[1], session.ArmedTool);
        Assert.Equal("true", Option(editor, kinds[1]).GetAttribute("aria-selected"));
        StencilKey(Option(editor, kinds[1]), "Escape");
        Assert.Null(session.ArmedTool);
        StencilKey(Option(editor, kinds[1]), "Enter");
        Assert.Equal(kinds[1], session.ArmedTool);
        StencilKey(Option(editor, kinds[1]), "Enter");
        Assert.Null(session.ArmedTool);
    }

    [Fact]
    public async Task PropertyPanelAssignsAMissingIdAndRefusesRenamingAnExistingOne()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" id="defs" namespace="urn:parity">
              <decision name="Nameless"/>
              <inputData id="input" name="Applicant"/>
            </definitions>
            """).Document, "ids");
        var decision = Decision(session);
        Assert.Null(decision.Id);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        DmnEditResult? rejected = null;
        var editor = RenderEditor(session, new()
        {
            ["EditRejected"] = EventCallback.Factory.Create<DmnEditResult>(this, result => rejected = result),
        });

        await CommitFieldAsync(editor, $"{decision.Handle}:Id", "assigned");
        Assert.Equal("assigned", Decision(session).Id);
        Assert.Null(rejected);

        await CommitFieldAsync(editor, $"{decision.Handle}:Id", "input");
        Assert.Equal("assigned", Decision(session).Id);
        Assert.NotNull(rejected?.ErrorCode);

        await CommitFieldAsync(editor, $"{decision.Handle}:Id", "renamed");
        Assert.Equal("assigned", Decision(session).Id);
        Assert.Equal("DMN_DRD_ID_IMMUTABLE", rejected?.ErrorCode);

        await CommitFieldAsync(editor, $"{decision.Handle}:Name", "Named");
        Assert.Equal("Named", Decision(session).Name);
    }

    [Fact]
    public async Task DiagramNavigatorCreatesRenamesSwitchesAndDeletesDiagrams()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        var editor = RenderEditor(session);
        var navigator = editor.Find("[data-dmn-diagrams][role='group']");
        Assert.Equal("Diagrams", navigator.GetAttribute("aria-label"));
        var original = Assert.Single(Diagrams(session));

        await editor.Find("[data-dmn-action='create-diagram']").ClickAsync(new MouseEventArgs());
        Assert.Equal(2, Diagrams(session).Length);
        var created = Diagrams(session)[1];
        Assert.Equal("Diagram 2", created.Name);
        Assert.Equal(created.Handle, session.Selection?.Diagram);

        await CommitFieldAsync(editor, $"{created.Handle}:Name", "Overview");
        Assert.Equal("Overview", Diagrams(session)[1].Name);

        await SelectDiagramAsync(editor, original.Handle);
        Assert.Equal(original.Handle, session.Selection?.Diagram);
        await SelectDiagramAsync(editor, created.Handle);
        Assert.Equal(created.Handle, session.Selection?.Diagram);

        await editor.Find("[data-dmn-action='delete-diagram']").ClickAsync(new MouseEventArgs());
        Assert.Equal(2, Diagrams(session).Length);
        await editor.Find("[data-dmn-action='cancel-delete-diagram']").ClickAsync(new MouseEventArgs());
        Assert.Empty(editor.FindAll("[data-dmn-action='confirm-delete-diagram']"));

        await editor.Find("[data-dmn-action='delete-diagram']").ClickAsync(new MouseEventArgs());
        await editor.Find("[data-dmn-action='confirm-delete-diagram']").ClickAsync(new MouseEventArgs());
        Assert.Equal(original.Handle, Assert.Single(Diagrams(session)).Handle);
        Assert.Equal(original.Handle, session.Selection?.Diagram);
    }

    [Fact]
    public void PartialDiagramStillReportsMalformedDepictionsAndShowsListedInputs()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
              xmlns:dmndi="https://www.omg.org/spec/DMN/20230324/DMNDI/"
              xmlns:dc="http://www.omg.org/spec/DMN/20180521/DC/"
              xmlns:t="urn:canvas" id="defs" namespace="urn:canvas">
              <inputData id="listed" name="Listed input"/>
              <inputData id="malformed" name="Malformed input"/>
              <decision id="omitted" name="Omitted decision"/>
              <decision id="decision" name="Eligibility">
                <informationRequirement id="requirement"><requiredInput href="#listed"/></informationRequirement>
              </decision>
              <dmndi:DMNDI><dmndi:DMNDiagram id="diagram">
                <dmndi:DMNShape id="listedShape" dmnElementRef="t:listed" isListedInputData="true"/>
                <dmndi:DMNShape id="malformedShape" dmnElementRef="t:malformed"/>
                <dmndi:DMNShape id="decisionShape" dmnElementRef="t:decision"><dc:Bounds x="10" y="20" width="160" height="90"/></dmndi:DMNShape>
              </dmndi:DMNDiagram></dmndi:DMNDI>
            </definitions>
            """).Document, "partial-diagram");

        var editor = RenderEditor(session);

        var unpositioned = Assert.Single(editor.FindAll(".dmn-diagram__unpositioned [data-dmn-key]"));
        Assert.Contains("Malformed input", unpositioned.TextContent, StringComparison.Ordinal);
        Assert.Single(editor.FindAll(".dmn-diagram__listed [data-dmn-type='edge']"));
        var diagnosticCodes = editor.FindAll(".dmn-validation__list--projection .dmn-validation__code")
            .Select(item => item.TextContent);
        Assert.Contains("MissingShapeBounds", diagnosticCodes);
        Assert.DoesNotContain("UnplacedElement", diagnosticCodes);
    }

    [Fact]
    public async Task DiagramDeletionConfirmedAfterAnotherEditIsRefused()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        DmnEditResult? rejected = null;
        var editor = RenderEditor(session, new()
        {
            ["EditRejected"] = EventCallback.Factory.Create<DmnEditResult>(this, result => rejected = result),
        });
        var diagram = Assert.Single(Diagrams(session));

        await editor.Find("[data-dmn-action='delete-diagram']").ClickAsync(new MouseEventArgs());
        await editor.InvokeAsync(() => session.Execute(new DmnDiagramSetNameCommand(diagram.Handle, "Newer")));
        await editor.Find("[data-dmn-action='confirm-delete-diagram']").ClickAsync(new MouseEventArgs());

        Assert.Equal("Newer", Assert.Single(Diagrams(session)).Name);
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
    }

    [Fact]
    public void DiagramNavigatorOnlySwitchesWhileReadOnly()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        session.SetReadOnly(true);
        var editor = RenderEditor(session);

        Assert.True(editor.Find("[data-dmn-action='create-diagram']").HasAttribute("disabled"));
        Assert.True(editor.Find("[data-dmn-action='delete-diagram']").HasAttribute("disabled"));
        Assert.Empty(editor.FindAll("[data-dmn-diagrams] [data-dmn-action='clear-field']"));
        Assert.NotNull(editor.Find("[data-dmn-diagram-choice]"));

        var hidden = RenderEditor(session, new() { ["ToolbarContent"] = ToolbarWithoutDiagrams() });
        Assert.Empty(hidden.FindAll("[data-dmn-diagrams]"));
    }
    [Theory]
    [InlineData("zoom-in", "zoomIn")]
    [InlineData("zoom-out", "zoomOut")]
    [InlineData("zoom-reset", "reset")]
    [InlineData("zoom-fit", "fitToContent")]
    public void ToolbarViewportCommandsReachTheAttachedCanvas(string action, string command)
    {
        JSInterop.SetupDmnComponents();
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        var editor = RenderEditor(session);

        editor.WaitForAssertion(() => Assert.False(editor.Find($"[data-dmn-action='{action}']").HasAttribute("disabled")));
        editor.Find($"[data-dmn-action='{action}']").Click();

        Assert.Contains(JSInterop.Invocations, invocation =>
            invocation.Identifier == "executeDmnViewportCommand" && Equals(invocation.Arguments[^1], command));
    }

    [Fact]
    public void ViewportCommandsAreUnavailableWhileTheLogicReplacesTheCanvas()
    {
        JSInterop.SetupDmnComponents();
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        var editor = RenderEditor(session);
        editor.WaitForAssertion(() => Assert.False(editor.Find("[data-dmn-action='zoom-in']").HasAttribute("disabled")));

        editor.InvokeAsync(() => session.OpenLogic(Decision(session).Handle));

        editor.WaitForAssertion(() => Assert.True(editor.Find("[data-dmn-action='zoom-in']").HasAttribute("disabled")));
    }

    [Fact]
    public async Task LogicOpensInTheCanvasRegionWithABreadcrumbBackToTheDrd()
    {
        using var session = SessionWithSelectedDecision();
        var decision = Decision(session);
        var editor = RenderEditor(session);

        await editor.Find("[data-dmn-logic] [data-dmn-action='open-logic']").ClickAsync(new MouseEventArgs());

        Assert.Equal(decision.Handle, session.DrilledElement);
        var canvas = editor.Find(".dmn-editor__canvas[role='region']");
        Assert.Equal("logic", canvas.GetAttribute("data-dmn-view"));
        Assert.Equal("Logic of Original", canvas.GetAttribute("aria-label"));
        Assert.Equal(decision.Handle.ToString(), canvas.QuerySelector("[data-dmn-logic-view]")!.GetAttribute("data-dmn-logic-view"));
        var breadcrumb = editor.Find("nav.dmn-logic__breadcrumb");
        Assert.Equal("Location", breadcrumb.GetAttribute("aria-label"));
        Assert.Equal("Original", breadcrumb.QuerySelector("[aria-current='page']")!.TextContent.Trim());
        Assert.Contains("DRD", breadcrumb.QuerySelector("[data-dmn-action='close-logic']")!.TextContent, StringComparison.Ordinal);
        Assert.Empty(editor.FindComponents<DmnJointDiagram>());

        await editor.Find("[data-dmn-action='close-logic']").ClickAsync(new MouseEventArgs());

        Assert.Null(session.DrilledElement);
        Assert.Equal("drd", editor.Find(".dmn-editor__canvas").GetAttribute("data-dmn-view"));
        Assert.Empty(editor.FindAll("[data-dmn-logic-view]"));
    }

    [Fact]
    public async Task DrillDownFollowsTheDocument()
    {
        using var session = new DmnEditorSession(new DmnDocument
        {
            Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:parity" },
            DrgElements =
            [
                new DmnInputData { Id = "input", Name = "Remaining" },
                new DmnDecision { Id = "decision", Name = "Removable", Logic = new DmnLiteralExpression { Text = "1" } },
            ],
        }, "removable");
        var decision = Decision(session);
        var editor = RenderEditor(session);

        await editor.InvokeAsync(() => Assert.True(session.OpenLogic(decision.Handle)));
        Assert.NotEmpty(editor.FindAll("[data-dmn-logic-view]"));
        var deleted = await editor.InvokeAsync(() => session.Execute(new DmnDiagramDeleteElementCommand(decision.Handle)));
        Assert.True(deleted.IsSuccess, $"{deleted.ErrorCode}: {deleted.Message}");
        editor.WaitForAssertion(() => Assert.Empty(editor.FindAll("[data-dmn-logic-view]")));
        Assert.Null(session.DrilledElement);

        await editor.InvokeAsync(() => Assert.True(session.Undo().IsSuccess));
        await editor.InvokeAsync(() => Assert.True(session.OpenLogic(Decision(session).Handle)));
        await editor.InvokeAsync(() => session.Reset(DmnXmlReader.Read(Source).Document, "other"));
        editor.WaitForAssertion(() => Assert.Empty(editor.FindAll("[data-dmn-logic-view]")));
        Assert.Null(session.DrilledElement);
    }

    [Fact]
    public async Task CanvasDrillDownRequestsOpenTheDecisionLogic()
    {
        JSInterop.SetupDmnComponents();
        using var session = new DmnEditorSession(DmnXmlReader.Read(Diagram).Document, "diagram");
        var editor = RenderEditor(session);
        var canvas = editor.FindComponent<DmnJointDiagram>().Instance;
        var key = canvas.Projection.View.Shapes.Single(shape => shape.SemanticId == "decision").Key;

        await editor.InvokeAsync(() => new DmnJointDiagramEventBridge(canvas).DrillDownAsync(key, session.CaptureGuard()));

        Assert.Equal(Decision(session).Handle, session.DrilledElement);
        editor.WaitForAssertion(() => Assert.NotEmpty(editor.FindAll("[data-dmn-logic-view]")));
    }

    [Fact]
    public async Task ValidationFindingsReturnToTheDrdAndSelectTheElement()
    {
        using var session = SessionWithSelectedDecision();
        var decision = Decision(session);
        DmnEditorSelection? navigated = null;
        var report = new DmnValidationReport(
            [new("structure", DmnValidationCheckStatus.Completed)],
            [new DmnDiagnostic("DMN_TEST", DmnDiagnosticSeverity.Warning, "Check this") { ElementHandle = decision.Handle.ToString() }]);
        var editor = RenderEditor(session, new()
        {
            ["ValidationReport"] = report,
            ["NavigationRequested"] = EventCallback.Factory.Create<DmnEditorSelection>(this, selection => navigated = selection),
        });
        await editor.InvokeAsync(() => session.OpenLogic(decision.Handle));

        Assert.Contains("1 warnings", editor.Find("[data-dmn-validation] [role='status']").TextContent, StringComparison.Ordinal);
        await editor.Find(".dmn-validation__item--warning [data-dmn-action='open-diagnostic']").ClickAsync(new MouseEventArgs());

        Assert.Equal(decision.Handle, navigated?.Element);
        Assert.Null(session.DrilledElement);
    }

    [Fact]
    public async Task DecisionsWithoutLogicCanAddATableAndOpenIt()
    {
        using var session = new DmnEditorSession(DmnXmlReader.Read("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" id="defs" namespace="urn:parity">
              <decision id="decision" name="Empty"/>
            </definitions>
            """).Document, "empty");
        Assert.True(session.Select(new DmnEditorSelection(Decision(session).Handle)));
        var editor = RenderEditor(session);

        await editor.Find("[data-dmn-action='create-table']").ClickAsync(new MouseEventArgs());

        Assert.IsType<DmnDecisionTable>(Decision(session).Logic);
        Assert.Equal(Decision(session).Handle, session.DrilledElement);
        editor.WaitForAssertion(() => Assert.NotNull(editor.Find("[data-dmn-logic-view] [data-dmn-policy-help]")));
        Assert.True(session.Undo().IsSuccess);
        editor.WaitForAssertion(() => Assert.Empty(editor.FindAll("[data-dmn-logic-view] [data-dmn-policy-help]")));
    }

    [Fact]
    public async Task ReadOnlyNavigationAndLosslessExportHaveTheSameContract()
    {
        var original = Encoding.UTF8.GetBytes(Source);
        using var session = new DmnEditorSession(DmnXmlReader.Read(original.AsMemory()).Document, "source", "revision");
        session.SetReadOnly(true);
        var decision = Decision(session);
        DmnExportResult? exported = null;
        var imports = 0;
        var editor = RenderEditor(session, new()
        {
            ["XmlImportRequested"] = EventCallback.Factory.Create(this, () => imports++),
            ["XmlExported"] = EventCallback.Factory.Create<DmnExportResult>(this, result => exported = result),
        });

        Assert.True(editor.Find("[data-dmn-action='import']").HasAttribute("disabled"));
        Assert.True(editor.Find("[data-dmn-action='undo']").HasAttribute("disabled"));
        Assert.False(editor.Find("[data-dmn-action='export']").HasAttribute("disabled"));
        await editor.InvokeAsync(() => Assert.True(session.Select(new DmnEditorSelection(decision.Handle))));
        await editor.Find("[data-dmn-action='open-logic']").ClickAsync(new MouseEventArgs());
        Assert.Equal(decision.Handle, session.DrilledElement);
        await editor.Find("[data-dmn-action='export']").ClickAsync(new MouseEventArgs());

        Assert.Equal(decision.Handle, session.Selection?.Element);
        Assert.True(exported?.Success);
        Assert.Equal(original, exported!.Bytes);
        Assert.Equal(0, imports);
        Assert.Equal(0, session.Revision);
    }

    [Fact]
    public async Task LiteralEditsAndHistoryProduceTheSameSnapshots()
    {
        using var session = SessionWithSelectedDecision();
        var expression = Assert.IsType<DmnLiteralExpression>(Decision(session).Logic);
        Assert.True(session.OpenLogic(Decision(session).Handle));
        var changes = new List<DmnDocument>();
        var editor = RenderEditor(session, new()
        {
            ["DocumentChanged"] = EventCallback.Factory.Create<DmnDocument>(this, document => changes.Add(document)),
        });

        await BeginExpressionDraftAsync(editor, expression.Handle, "salary * 2");
        Assert.Equal("1 + 1", Literal(session).Text);
        await CommitExpressionDraftAsync(editor, expression.Handle, "salary * 2");
        Assert.Equal("salary * 2", Literal(session).Text);
        await editor.Find("[data-dmn-action='undo']").ClickAsync(new MouseEventArgs());
        Assert.Equal("1 + 1", Literal(session).Text);
        await editor.Find("[data-dmn-action='redo']").ClickAsync(new MouseEventArgs());
        Assert.Equal("salary * 2", Literal(session).Text);
        editor.WaitForAssertion(() => Assert.Equal(3, changes.Count));

        var export = DmnXmlWriter.Write(session.Document);
        Assert.True(export.Success);
        Assert.Contains("preserve me", Encoding.UTF8.GetString(export.Bytes!), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StaleLiteralDraftCannotOverwriteANewerEdit()
    {
        using var session = SessionWithSelectedDecision();
        var expression = Assert.IsType<DmnLiteralExpression>(Decision(session).Logic);
        Assert.True(session.OpenLogic(Decision(session).Handle));
        DmnEditResult? rejected = null;
        var editor = RenderEditor(session, new()
        {
            ["EditRejected"] = EventCallback.Factory.Create<DmnEditResult>(this, result => rejected = result),
        });

        await BeginExpressionDraftAsync(editor, expression.Handle, "stale");
        await editor.InvokeAsync(() => session.Execute(new DmnSetExpressionPropertyCommand(
            expression.Handle, DmnExpressionProperty.Text, "newer")));
        await CommitExpressionDraftAsync(editor, expression.Handle, "stale");

        Assert.Equal("newer", Literal(session).Text);
        Assert.Equal("DMN_STALE_STATE", rejected?.ErrorCode);
        Assert.Contains("DMN_STALE_STATE", editor.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TableCellsRetainOrientationAndVerbatimUnaryTests()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" id="defs" namespace="urn:parity">
              <decision id="d" name="Decision">
                <decisionTable id="table" preferredOrientation="Rule-as-Column">
                  <input id="input"><inputExpression id="expr"><text>amount</text></inputExpression></input>
                  <output id="output" name="result" />
                  <rule id="rule">
                    <inputEntry id="entry"><text>&lt;= 1000</text></inputEntry>
                    <outputEntry id="result"><text>"yes"</text></outputEntry>
                  </rule>
                </decisionTable>
              </decision>
            </definitions>
            """;
        using var session = new DmnEditorSession(DmnXmlReader.Read(xml).Document, "table");
        var decision = Decision(session);
        Assert.True(session.OpenLogic(decision.Handle));
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        var entry = Assert.Single(Assert.Single(table.Rules).InputEntries);
        var editor = RenderEditor(session);

        await BeginExpressionDraftAsync(editor, entry.Handle, ">= 2000", "Rule 1, input 1");
        await CommitExpressionDraftAsync(editor, entry.Handle, ">= 2000", "Rule 1, input 1");
        table = Assert.IsType<DmnDecisionTable>(Decision(session).Logic);
        Assert.Equal("Rule-as-Column", table.PreferredOrientation);
        Assert.Equal(">= 2000", Assert.Single(Assert.Single(table.Rules).InputEntries).Text);
        await editor.Find("[data-dmn-action='undo']").ClickAsync(new MouseEventArgs());
        table = Assert.IsType<DmnDecisionTable>(Decision(session).Logic);
        Assert.Equal("<= 1000", Assert.Single(Assert.Single(table.Rules).InputEntries).Text);
    }

    [Theory]
    [InlineData(null, "At most one rule may match. More than one match is a violation.")]
    [InlineData("UNIQUE", "At most one rule may match. More than one match is a violation.")]
    [InlineData("FIRST", "Use the output of the first matching rule. Rule order matters.")]
    [InlineData("PRIORITY", "Use the matching output with the highest output priority.")]
    [InlineData("ANY", "Matching rules must produce the same output value.")]
    [InlineData("COLLECT", "Collect outputs from all matching rules.")]
    [InlineData("RULE ORDER", "Return outputs from all matching rules in rule order.")]
    [InlineData("OUTPUT ORDER", "Return matching outputs sorted by output priority.")]
    public void HitPolicyHelpMatchesTheSelectedPolicy(string? policy, string expected)
    {
        using var session = SessionWithTable(policy, null);
        var editor = RenderEditor(session);

        Assert.Equal(expected, editor.Find("[data-dmn-policy-help]").TextContent.Trim());
        Assert.Equal(policy == "COLLECT", editor.FindAll("[data-dmn-aggregation-help]").Count == 1);
    }

    [Theory]
    [InlineData(null, "No aggregation is applied; matching outputs are collected.")]
    [InlineData("SUM", "Sum the numeric outputs of matching rules.")]
    [InlineData("COUNT", "Count the matching rules.")]
    [InlineData("MIN", "Return the smallest matching output.")]
    [InlineData("MAX", "Return the largest matching output.")]
    public void CollectAggregationHelpMatchesTheSelectedAggregation(string? aggregation, string expected)
    {
        using var session = SessionWithTable("COLLECT", aggregation);
        var editor = RenderEditor(session);

        Assert.Equal("Collect outputs from all matching rules.", editor.Find("[data-dmn-policy-help]").TextContent.Trim());
        Assert.Equal(expected, editor.Find("[data-dmn-aggregation-help]").TextContent.Trim());
    }

    [Fact]
    public async Task RuleDuplicationUsesTheSharedCommandInBothKits()
    {
        using var session = SessionWithTable("UNIQUE", null);
        var original = Assert.Single(Table(session).Rules);
        var editor = RenderEditor(session);

        await editor.Find($"[data-dmn-rule-actions='{original.Handle}'] [data-dmn-action='duplicate-rule']")
            .ClickAsync(new MouseEventArgs());

        var rules = Table(session).Rules;
        Assert.Equal(2, rules.Length);
        Assert.Equal(original.InputEntries[0].Text, rules[1].InputEntries[0].Text);
        Assert.Equal(original.OutputEntries[0].Text, rules[1].OutputEntries[0].Text);
        Assert.NotEqual(original.Handle, rules[1].Handle);
        Assert.NotEqual(original.InputEntries[0].Handle, rules[1].InputEntries[0].Handle);
        Assert.NotEqual(original.OutputEntries[0].Handle, rules[1].OutputEntries[0].Handle);
        Assert.Contains("Duplicate rule 1", editor.Markup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RuleContextActionsInsertAtTheRequestedPositionInBothKits()
    {
        using var session = SessionWithTable("UNIQUE", null);
        var original = Assert.Single(Table(session).Rules);
        var editor = RenderEditor(session);

        await editor.Find($"[data-dmn-rule-actions='{original.Handle}'] [data-dmn-action='insert-rule-before']")
            .ClickAsync(new MouseEventArgs());

        var rules = Table(session).Rules;
        Assert.Equal(2, rules.Length);
        Assert.NotEqual(original.Handle, rules[0].Handle);
        Assert.Equal(original.Handle, rules[1].Handle);
        Assert.Equal(string.Empty, rules[0].InputEntries[0].Text);
        Assert.Equal("> 0", rules[1].InputEntries[0].Text);
    }

    [Fact]
    public void ToolbarActionsExposeTheSameAccessibleNames()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);

        foreach (var (action, name) in new[]
        {
            ("zoom-out", "Zoom out"),
            ("zoom-in", "Zoom in"),
            ("zoom-reset", "Reset zoom"),
            ("zoom-fit", "Fit to content"),
            ("import", "Import"),
            ("export", "Export"),
            ("undo", "Undo"),
            ("redo", "Redo"),
            ("validate", "Validate"),
        })
        {
            var button = editor.Find($"[role='toolbar'] [data-dmn-action='{action}']");
            Assert.Equal(name, button.GetAttribute("aria-label") ?? button.TextContent.Trim());
        }
    }

    [Fact]
    public void HostCanOverrideTheSharedStringsWithoutAffectingTheSession()
    {
        Services.AddSingleton<IStringLocalizer<DmnStrings>, TestLocalizer<DmnStrings>>();
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);

        Assert.Equal("host:Toolbar.Import", editor.Find("[data-dmn-action='import']").TextContent.Trim());
        Assert.Equal("host:Editor.AriaLabel", editor.Find("[data-dmn-editor]").GetAttribute("aria-label"));
        Assert.Equal("Original", Decision(session).Name);
    }

    private IRenderedComponent<DynamicComponent> RenderEditor(DmnEditorSession session, Dictionary<string, object>? extra = null)
    {
        var parameters = extra ?? [];
        parameters["Session"] = session;
#if STANDARD_DMN
        var editorType = typeof(DmnEditor);
#else
        var editorType = typeof(FluentDmnEditor);
#endif
        return Render<DynamicComponent>(builder => builder
            .Add(component => component.Type, editorType)
            .Add(component => component.Parameters, parameters));
    }

    private static RenderFragment Marker(string slot) => builder =>
    {
        builder.OpenElement(0, "span");
        builder.AddAttribute(1, "data-slot", slot);
        builder.CloseElement();
    };

    [Fact]
    public void StencilOptionsUseTheScrollSuppressingDmnKeyEvent()
    {
        using var session = SessionWithSelectedDecision();
        var editor = RenderEditor(session);

        // Core's dmndiagramkeydown event prevents page scrolling for arrows, Home, End and Space on
        // [role=option][data-dmn-stencil] inside .dmn-stencil; plain onkeydown cannot do that per key.
        var options = editor.FindAll(".dmn-stencil [role='option'][data-dmn-stencil]");
        Assert.NotEmpty(options);
        foreach (var option in options)
        {
            Assert.True(option.HasAttribute("blazor:ondmndiagramkeydown"));
            Assert.False(option.HasAttribute("blazor:onkeydown"));
        }
    }

    private static void StencilKey(IElement option, string key) =>
        option.TriggerEvent("ondmndiagramkeydown", new KeyboardEventArgs { Key = key });
    private static IElement Option(IRenderedComponent<DynamicComponent> editor, DmnDiagramShapeKind kind) =>
        editor.Find($"[role='option'][data-dmn-stencil='{(int)kind}']");

    private static void AssertTabStop(IRenderedComponent<DynamicComponent> editor, DmnDiagramShapeKind kind) =>
        editor.WaitForAssertion(() => Assert.Equal(
            [((int)kind).ToString(System.Globalization.CultureInfo.InvariantCulture)],
            editor.FindAll("[role='option'][tabindex='0']").Select(option => option.GetAttribute("data-dmn-stencil"))));

    private static System.Collections.Immutable.ImmutableArray<Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram> Diagrams(DmnEditorSession session) =>
        session.Document.DiagramInterchange?.Diagrams ?? [];

    private static RenderFragment ToolbarWithoutDiagrams() => builder =>
    {
#if STANDARD_DMN
        builder.OpenComponent<DmnToolbar>(0);
#else
        builder.OpenComponent<FluentDmnToolbar>(0);
#endif
        builder.AddAttribute(1, "ShowDiagrams", false);
        builder.CloseComponent();
    };

    private static async Task CommitFieldAsync(IRenderedComponent<DynamicComponent> editor, string key, string value)
    {
#if STANDARD_DMN
        var input = editor.Find($"[data-dmn-field='{key}'] input, [data-dmn-field='{key}'] textarea");
        input.Focus();
        input.Input(value);
        input.Change(value);
        await Task.CompletedTask;
#else
        var field = editor.FindComponents<FluentDmnField>().Single(candidate => candidate.Instance.Identifier == key);
        if (field.Instance.Multiline)
        {
            var input = field.FindComponent<FluentTextArea>();
            await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
        }
        else
        {
            var input = field.FindComponent<FluentTextInput>();
            await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
        }
        await CommitAsync(field);
#endif
    }

    private static async Task SelectDiagramAsync(IRenderedComponent<DynamicComponent> editor, DmnElementHandle diagram)
    {
#if STANDARD_DMN
        editor.Find("select[data-dmn-diagram-choice]").Change(diagram.ToString());
        await Task.CompletedTask;
#else
        var select = editor.FindComponent<FluentSelect<DmnDiagramChoice, string>>();
        await select.InvokeAsync(() => select.Instance.ValueChanged.InvokeAsync(diagram.ToString()));
#endif
    }
    private static DmnEditorSession SessionWithSelectedDecision()
    {
        var session = new DmnEditorSession(DmnXmlReader.Read(Source).Document, "source", "revision");
        Assert.True(session.Select(new DmnEditorSelection(Decision(session).Handle)));
        return session;
    }

    private static DmnEditorSession SessionWithTable(string? hitPolicy, string? aggregation)
    {
        var decision = new DmnDecision
        {
            Id = "decision",
            Name = "Decision",
            Logic = new DmnDecisionTable
            {
                HitPolicy = hitPolicy,
                Aggregation = aggregation,
                Inputs =
                [
                    new DmnInputClause
                    {
                        Id = "input",
                        InputExpression = new DmnLiteralExpression { Text = "amount" },
                    },
                ],
                Outputs = [new DmnOutputClause { Name = "result" }],
                Rules =
                [
                    new DmnDecisionRule
                    {
                        Id = "rule",
                        InputEntries = [new DmnUnaryTests { Id = "input-entry", Text = "> 0" }],
                        OutputEntries = [new DmnLiteralExpression { Id = "output-entry", Text = "1" }],
                    },
                ],
            },
        };
        var session = new DmnEditorSession(
            new DmnDocument
            {
                Definitions = new DmnDefinitions { Id = "definitions", Name = "Example", Namespace = "urn:parity" },
                DrgElements = [decision],
            },
            "table-source",
            "revision");
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.True(session.OpenLogic(decision.Handle));
        return session;
    }

    private static DmnDecision Decision(DmnEditorSession session) =>
        Assert.Single(session.Document.DrgElements.OfType<DmnDecision>());

    private static DmnDecisionTable Table(DmnEditorSession session) =>
        Assert.IsType<DmnDecisionTable>(Decision(session).Logic);

    private static DmnLiteralExpression Literal(DmnEditorSession session) =>
        Assert.IsType<DmnLiteralExpression>(Decision(session).Logic);

    private static async Task BeginExpressionDraftAsync(
        IRenderedComponent<DynamicComponent> editor, DmnElementHandle handle, string value, string label = "Expression")
    {
#if STANDARD_DMN
        var control = ExpressionControl(editor, label);
        control.Focus();
        control.Input(value);
        await Task.CompletedTask;
#else
        var field = ExpressionField(editor, handle);
        var input = field.FindComponent<FluentTextArea>();
        await input.InvokeAsync(() => input.Instance.ValueChanged.InvokeAsync(value));
#endif
    }

    private static async Task CommitExpressionDraftAsync(
        IRenderedComponent<DynamicComponent> editor, DmnElementHandle handle, string value, string label = "Expression")
    {
#if STANDARD_DMN
        ExpressionControl(editor, label).Change(value);
        await Task.CompletedTask;
#else
        await CommitAsync(ExpressionField(editor, handle));
#endif
    }

#if STANDARD_DMN
    private static IElement ExpressionControl(IRenderedComponent<DynamicComponent> editor, string name) =>
        editor.FindAll("[data-dmn-logic-view] label")
            .Single(label => label.QuerySelector("span")?.TextContent == name)
            .QuerySelector("textarea")!;
#else
    private static IRenderedComponent<FluentDmnField> ExpressionField(
        IRenderedComponent<DynamicComponent> editor, DmnElementHandle handle) =>
        editor.FindComponents<FluentDmnField>().Single(field => field.Instance.Identifier == $"{handle}:Text");

    private static Task CommitAsync(IRenderedComponent<FluentDmnField> field)
    {
        var areas = field.FindComponents<FluentTextArea>();
        if (areas.Count > 0)
        {
            return areas[0].InvokeAsync(() => areas[0].Instance.OnFocusOut.InvokeAsync(new FocusEventArgs()));
        }

        var input = field.FindComponent<FluentTextInput>();
        return input.InvokeAsync(() => input.Instance.OnFocusOut.InvokeAsync(new FocusEventArgs()));
    }
#endif

    private sealed class TestLocalizer<T> : IStringLocalizer<T>
    {
        public LocalizedString this[string name] => new(name, $"host:{name}");

        public LocalizedString this[string name, params object[] arguments] => new(name, $"host:{name}");

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
    }
}
