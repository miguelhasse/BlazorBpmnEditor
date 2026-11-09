using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionManualBindingTests : DecisionUiTestContext
{
    [Fact]
    public async Task CamundaDynamicReferenceShowsWarningAndPreservesExpressions()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        var document = Document();
        var editor = await RenderPanelAsync(adapter, document);
        await Button(editor, "Edit decision binding").ClickAsync(new());
        editor.Find("[data-bpmn-decision-picker] input[id$='-reference']").Input("${decisionKey}");
        editor.Find("[data-bpmn-decision-picker] input[id$='-binding']").Input("version");
        editor.Find("[data-bpmn-decision-picker] input[id$='-version']").Input("${revision}");
        editor.Find("[data-bpmn-decision-picker] input[id$='-tenant']").Input("${tenant}");

        Assert.Contains("saved without resolving a source decision", editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.True(editor.Find("[data-bpmn-decision-picker] input[id$='-version']").HasAttribute("required"));
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("${decisionKey}", binding.DecisionRef);
        Assert.Equal("version", binding.DecisionRefBinding);
        Assert.Equal("${revision}", binding.DecisionRefVersion);
        Assert.Equal("${tenant}", binding.DecisionRefTenantId);
        Assert.Empty(Host.Lookups);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ZeebeDynamicReferenceCanBeAuthoredWithoutCatalogServices()
    {
        var adapter = new ZeebeDecisionBindingAdapter();
        Services.AddBpmnEditorDmn();
        Services.AddBpmnEditor(options => options.UseDecisionProfile(adapter));
        var document = Document();
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));

        await Button(editor, "Edit decision binding").ClickAsync(new());
        editor.Find("[data-bpmn-decision-picker] input[id$='-reference']").Input("= decisionKey");
        editor.Find("[data-bpmn-decision-picker] input[id$='-result']").Input("outcome");
        Assert.Contains("saved without resolving a source decision", editor.Find("[data-bpmn-decision-picker]").TextContent, StringComparison.OrdinalIgnoreCase);
        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<ZeebeDecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("= decisionKey", binding.DecisionId);
        Assert.Equal("outcome", binding.ResultVariable);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task ManualStaticReferenceRequiresUniqueAuthorizedResolution()
    {
        var other = new BpmnDecisionReference("document-b", "urn:other", "Approve", "Other", "v2");
        Host.Resolve = (_, _) => Task.FromResult(BpmnDecisionResolution.FromCandidates([Decision, other]));
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await Button(editor, "Edit decision binding").ClickAsync(new());
        editor.Find("[data-bpmn-decision-picker] input[id$='-reference']").Input("Approve");

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("ambiguous", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Approve", Assert.Single(Host.Lookups).DecisionId);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ManualStaticReferenceAppliesUniqueResolvedBindingAsOneEdit()
    {
        var adapter = new Camunda7DecisionBindingAdapter();
        var document = Document();
        var editor = await RenderPanelAsync(adapter, document);
        await Button(editor, "Edit decision binding").ClickAsync(new());
        editor.Find("[data-bpmn-decision-picker] input[id$='-reference']").Input("Approve");

        await Button(editor, "Apply decision binding").ClickAsync(new());

        var binding = Assert.IsType<Camunda7DecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!));
        Assert.Equal("Approve", binding.DecisionRef);
        Assert.Equal("Approve", Assert.Single(Host.Lookups).DecisionId);
        Assert.True(editor.Instance.Session.CanUndo);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ManualStaticReferenceCannotBeAppliedWithoutResolver()
    {
        Services.AddBpmnEditorDmn();
        Services.AddBpmnEditor(options => options.UseDecisionProfile(new Camunda7DecisionBindingAdapter()));
        var document = Document();
        var editor = Render<BpmnEditorScope>(parameters => parameters
            .Add(component => component.Document, document)
            .Add(component => component.KitDefaults, BpmnStandardDefaults.Kit)
            .AddChildContent<BpmnPropertyPanel>());
        await editor.InvokeAsync(() => editor.Instance.Session.SetSelectionAsync([TaskId]));
        await Button(editor, "Edit decision binding").ClickAsync(new());
        editor.Find("[data-bpmn-decision-picker] input[id$='-reference']").Input("Approve");

        await Button(editor, "Apply decision binding").ClickAsync(new());

        Assert.Contains("unavailable", editor.Find("[data-bpmn-decision-picker] [role=alert]").TextContent, StringComparison.OrdinalIgnoreCase);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
    }

    [Fact]
    public async Task ManualEmptyReferenceReportsAccessibleRequiredField()
    {
        var document = Document();
        var editor = await RenderPanelAsync(new Camunda7DecisionBindingAdapter(), document);
        await Button(editor, "Edit decision binding").ClickAsync(new());

        await Button(editor, "Apply decision binding").ClickAsync(new());

        var alert = editor.Find("[data-bpmn-decision-picker] [role=alert]");
        var reference = editor.Find("[data-bpmn-decision-picker] input[id$='-reference']");
        Assert.Contains("DMN-C7-REFERENCE", alert.TextContent, StringComparison.Ordinal);
        Assert.Equal("true", reference.GetAttribute("aria-invalid"));
        Assert.Equal(alert.Id, reference.GetAttribute("aria-describedby"));
        Assert.True(reference.HasAttribute("required"));
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Fact]
    public async Task HostEditorReplacesAllBuiltInFieldsForManualBinding()
    {
        RenderFragment<BpmnDecisionDraftEditorContext> template = context => builder =>
        {
            var binding = Assert.IsType<Camunda7DecisionBinding>(context.Binding);
            builder.OpenElement(0, "label");
            builder.AddAttribute(1, "for", "custom-reference");
            builder.AddContent(2, "Custom reference");
            builder.CloseElement();
            builder.OpenElement(3, "input");
            builder.AddAttribute(4, "id", "custom-reference");
            builder.AddAttribute(5, "value", binding.DecisionRef);
            builder.AddAttribute(6, "oninput", EventCallback.Factory.Create<ChangeEventArgs>(
                this, args => context.BindingChanged.InvokeAsync(binding with { DecisionRef = args.Value as string })));
            builder.CloseElement();
        };
        var adapter = new Camunda7DecisionBindingAdapter();
        var document = Document();
        var (_, editor) = await RenderScopedPanelAsync(adapter, document, bindingEditor: template);

        await editor.Find("[data-decision-action=edit-binding]").ClickAsync(new());
        Assert.Empty(editor.FindAll("[data-decision-field=reference]"));
        Assert.Single(editor.FindAll("#custom-reference"));
        editor.Find("#custom-reference").Input("${customDecision}");
        await editor.Find("[data-decision-action=apply]").ClickAsync(new());

        Assert.Equal("${customDecision}",
            Assert.IsType<Camunda7DecisionBinding>(adapter.Read(editor.Instance.Session.EditedDocument!.FindFlowNode(TaskId)!)).DecisionRef);
        Assert.Empty(Host.Lookups);
        await editor.InvokeAsync(editor.Instance.Session.UndoAsync);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }
}
