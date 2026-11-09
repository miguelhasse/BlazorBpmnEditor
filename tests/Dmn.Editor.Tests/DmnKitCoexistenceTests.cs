using Bunit;
using Hasseware.AspNetCore.Components.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using Hasseware.AspNetCore.Components.Dmn.Tests;
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editor;

public sealed class DmnKitCoexistenceTests : BunitContext
{
    [Fact]
    public void StandardKitDoesNotReferenceBpmnOrFluentPackages()
    {
        var references = typeof(DmnEditor).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty);

        Assert.DoesNotContain(references, name =>
            name.Contains("Bpmn", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("Hasseware.FluentUI.", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.FluentUI.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BothKitsCanShareServicesWithoutSharingDocumentsOrHistory(bool standardFirst)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupDmnComponents();
        Services.AddFluentUIComponents();
        if (standardFirst)
        {
            Services.AddDmnEditor();
            Services.AddFluentDmnEditor();
        }
        else
        {
            Services.AddFluentDmnEditor();
            Services.AddDmnEditor();
        }

        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" id="defs" namespace="urn:coexist">
              <decision id="d" name="Original"><literalExpression id="e"><text>1</text></literalExpression></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.Single(document.DrgElements.OfType<DmnDecision>());
        using var standardSession = new DmnEditorSession(document, "standard");
        using var fluentSession = new DmnEditorSession(document, "fluent");
        var standard = Render<DmnEditor>(parameters => parameters.Add(component => component.Session, standardSession));
        var fluent = Render<FluentDmnEditor>(parameters => parameters.Add(component => component.Session, fluentSession));

        await standard.InvokeAsync(() => standardSession.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Standard edit")));
        await fluent.InvokeAsync(() => fluentSession.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Fluent edit")));
        await standard.Find("[data-dmn-action='undo']").ClickAsync(new MouseEventArgs());

        Assert.Equal("Original", Assert.Single(standardSession.Document.DrgElements.OfType<DmnDecision>()).Name);
        Assert.Equal("Fluent edit", Assert.Single(fluentSession.Document.DrgElements.OfType<DmnDecision>()).Name);
        Assert.True(fluentSession.CanUndo);
        Assert.NotEmpty(standard.FindAll(".dmn-editor[data-dmn-editor]"));
        Assert.NotEmpty(fluent.FindAll(".fluent-dmn-editor[data-dmn-editor]"));
    }
}
