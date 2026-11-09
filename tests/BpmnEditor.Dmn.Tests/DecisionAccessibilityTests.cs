using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn.Tests;

public sealed class DecisionAccessibilityTests : DecisionUiTestContext
{
    [Fact]
    public async Task PickerExposesCommonSelectorsAndRevisionAwareAccessibleNames()
    {
        var otherRevision = new BpmnDecisionReference("document-a", "urn:decisions", "Approve", "Approve order", "dmn-v2");
        var noRevision = new BpmnDecisionReference("document-a", "urn:decisions", "Approve", "Approve order");
        Host.Search = (_, _) => Task.FromResult(BpmnDecisionCatalogResult.FromDecisions([Decision, otherRevision, noRevision]));
        var document = Document();
        var editor = await RenderPanelAsync(new ZeebeDecisionBindingAdapter(), document);
        var current = editor.Find("[data-bpmn-decision-picker] [data-decision-field=current]");
        Assert.Equal("Decision", editor.Find($"label[for='{current.Id}']").TextContent.Trim());
        Assert.Equal("Choose decision", editor.Find("[data-decision-action=choose]").TextContent.Trim());
        Assert.Equal("Edit decision binding", editor.Find("[data-decision-action=edit-binding]").TextContent.Trim());

        await editor.Find("[data-decision-action=choose]").ClickAsync(new());

        var region = editor.Find("[data-bpmn-decision-picker] [role=region]");
        Assert.Equal("Decision binding", region.GetAttribute("aria-label"));
        var search = editor.Find("[data-decision-field=search]");
        Assert.Equal("Search decisions", editor.Find($"label[for='{search.Id}']").TextContent.Trim());
        Assert.Equal("Search", editor.Find("[data-decision-action=search]").TextContent.Trim());
        Assert.Equal("Cancel", editor.Find("[data-decision-action=cancel]").TextContent.Trim());
        Assert.Equal("Matching decisions", editor.Find("[data-decision-results]").GetAttribute("aria-label"));
        var results = editor.FindAll("[data-decision-results] [data-decision-action=select]");
        Assert.Equal(
        [
            "Approve order, decision Approve, namespace urn:decisions, document document-a, authoring revision dmn-v1",
            "Approve order, decision Approve, namespace urn:decisions, document document-a, authoring revision dmn-v2",
            "Approve order, decision Approve, namespace urn:decisions, document document-a",
        ], results.Select(result => result.GetAttribute("aria-label")).ToArray());
        Assert.All(results, result => Assert.Equal("false", result.GetAttribute("aria-pressed")));

        await results[0].ClickAsync(new());

        Assert.Equal("true", editor.FindAll("[data-decision-action=select]")[0].GetAttribute("aria-pressed"));
        Assert.Contains("authoring revision dmn-v1", editor.Find("[data-decision-selected]").TextContent, StringComparison.Ordinal);
        Assert.Same(document, editor.Instance.Session.EditedDocument);
        Assert.False(editor.Instance.Session.CanUndo);
        var resultVariable = editor.Find("[data-decision-field=result-variable]");
        Assert.Equal("Result variable", editor.Find($"label[for='{resultVariable.Id}']").TextContent.Trim());
        Assert.True(resultVariable.HasAttribute("required"));
        Assert.Equal("Apply decision binding", editor.Find("[data-decision-action=apply]").TextContent.Trim());

        await editor.Find("[data-decision-action=apply]").ClickAsync(new());

        var status = editor.Find("[data-decision-status][role=alert]");
        Assert.Equal("true", resultVariable.GetAttribute("aria-invalid"));
        Assert.Equal(status.Id, resultVariable.GetAttribute("aria-describedby"));
        Assert.Same(document, editor.Instance.Session.EditedDocument);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManualReferenceAndResultFieldsHaveSharedLabels(bool zeebe)
    {
        IBpmnDecisionBindingAdapter adapter = zeebe ? new ZeebeDecisionBindingAdapter() : new Camunda7DecisionBindingAdapter();
        var editor = await RenderPanelAsync(adapter);

        await editor.Find("[data-decision-action=edit-binding]").ClickAsync(new());

        var reference = editor.Find("[data-decision-field=reference]");
        var resultVariable = editor.Find("[data-decision-field=result-variable]");
        Assert.Equal("Decision reference", editor.Find($"label[for='{reference.Id}']").TextContent.Trim());
        Assert.Equal("Result variable", editor.Find($"label[for='{resultVariable.Id}']").TextContent.Trim());
        Assert.True(reference.HasAttribute("required"));
        Assert.Equal(zeebe, resultVariable.HasAttribute("required"));
        Assert.NotNull(editor.Find("[data-decision-field=binding]"));
        Assert.NotNull(editor.Find("[data-decision-field=version-tag]"));
        Assert.Equal("Apply decision binding", editor.Find("[data-decision-action=apply]").TextContent.Trim());
    }

    [Fact]
    public void CurrentReferenceExposesPropertyHelpAndLinkedError()
    {
        Services.AddBpmnEditor();
        var entry = new BpmnPropertyEntry("decision", "Decision", BpmnPropertyEntryKind.Text, "Approve")
        {
            Tooltip = "Decision tooltip",
            Description = "Decision help",
            Error = "Decision error",
        };
        var context = new BpmnPropertyEntryContext(entry, default, default, false, 0);
        var root = Render<BpmnPropertyScopeProvider>(parameters => parameters
            .AddChildContent<BpmnDecisionPicker>(picker => picker.Add(component => component.Context, context)));
        var current = root.Find("[data-decision-field=current]");
        var error = root.Find("[role=alert]");

        Assert.Equal("Decision tooltip", root.Find("[data-bpmn-decision-picker]").GetAttribute("title"));
        Assert.Contains("Decision help", root.Markup, StringComparison.Ordinal);
        Assert.Equal("Decision error", error.TextContent.Trim());
        Assert.Equal("true", current.GetAttribute("aria-invalid"));
        Assert.Equal(error.Id, current.GetAttribute("aria-describedby"));
    }
}
