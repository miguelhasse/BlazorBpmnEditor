using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

// Linked into both kit projects: the Standard and Fluent simulation panels must behave identically.
public sealed class SimulationPanelTests : BunitContext
{
    private const string Walkthrough = """
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL" id="defs" targetNamespace="urn:test">
          <process id="Process_1" isExecutable="true">
            <startEvent id="Start"/>
            <userTask id="Review" name="Review order"/>
            <exclusiveGateway id="Approved" name="Approved?"/>
            <endEvent id="Shipped" name="Shipped"/>
            <endEvent id="Rejected" name="Rejected"/>
            <sequenceFlow id="f1" sourceRef="Start" targetRef="Review"/>
            <sequenceFlow id="f2" sourceRef="Review" targetRef="Approved"/>
            <sequenceFlow id="yes" name="Yes" sourceRef="Approved" targetRef="Shipped"/>
            <sequenceFlow id="no" name="No" sourceRef="Approved" targetRef="Rejected"/>
          </process>
        </definitions>
        """;

    private static readonly string[] Actions = ["play", "step-back", "step", "restart", "replay", "stop", "speed", "exit"];

    public SimulationPanelTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Fact]
    public void ShowsTheModelingContentAndAnEnterButtonUntilSimulating()
    {
        var target = RenderPanel(out _);

        Assert.Contains("Properties go here", target.Cut.Markup, StringComparison.Ordinal);
        Assert.Equal("false", target.Cut.Find(".bpmn-simulation").GetAttribute("data-simulation-active"));
        Assert.Equal("Simulate", target.Cut.Find("[data-simulation-action=enter]").TextContent.Trim());
        Assert.Empty(target.Cut.FindAll("[role=toolbar]"));
    }

    [Fact]
    public void EnteringShowsTheSameControlsInEveryKitAndMakesTheEditorReadOnly()
    {
        var target = RenderPanel(out _);

        target.Cut.Find("[data-simulation-action=enter]").Click();

        target.Cut.WaitForAssertion(() => Assert.Equal(BpmnEditorMode.Simulation, target.Session.Mode));
        Assert.True(target.Session.State.IsReadOnly);
        Assert.DoesNotContain("Properties go here", target.Cut.Markup, StringComparison.Ordinal);
        var toolbar = target.Cut.Find("[role=toolbar]");
        Assert.Equal("Simulation controls", toolbar.GetAttribute("aria-label"));
        foreach (var action in Actions) Assert.NotNull(toolbar.QuerySelector($"[data-simulation-action={action}]"));
        Assert.NotNull(target.Cut.Find("[data-simulation-action=start]"));
        Assert.Equal("polite", target.Cut.Find("[role=status]").GetAttribute("aria-live"));
        foreach (var section in new[] { "decisions", "tasks", "events", "time", "tokens", "activities", "scopes", "variables", "journal", "diagnostics" })
            Assert.NotNull(target.Cut.Find($"[data-simulation-section={section}]"));
    }

    [Fact]
    public void WalksThroughATaskAndADecisionThenReturnsToModelingWithTheDocumentUnchanged()
    {
        var target = RenderPanel(out var document);
        var before = BpmnXmlWriter.Write(document).Xml;
        target.Cut.Find("[data-simulation-action=enter]").Click();
        target.Cut.WaitForElement("[data-simulation-action=start]").Click();

        StepUntil(target, "[data-simulation-complete=Review]").Click();
        StepUntil(target, "[data-simulation-branch=yes]").Click();
        StepUntil(target, "[data-simulation-status=Completed]");

        Assert.NotEmpty(target.Cut.FindAll("[data-simulation-journal]"));
        Assert.Contains(target.Cut.FindAll("[data-simulation-journal]"), entry => entry.GetAttribute("data-simulation-journal") == "FlowsSelected");
        Assert.Contains("Completed", target.Cut.Find("[role=status]").TextContent, StringComparison.Ordinal);

        target.Cut.Find("[data-simulation-action=stop]").Click();
        target.Cut.WaitForAssertion(() => Assert.Equal("NotStarted", target.Cut.Find("[data-simulation-status]").GetAttribute("data-simulation-status")));
        target.Cut.Find("[data-simulation-action=exit]").Click();

        target.Cut.WaitForAssertion(() => Assert.Equal(BpmnEditorMode.Modeling, target.Session.Mode));
        Assert.False(target.Session.State.IsReadOnly);
        Assert.Same(document, target.Session.EditedDocument);
        Assert.Equal(before, BpmnXmlWriter.Write(target.Session.EditedDocument!).Xml);
        Assert.False(target.Session.CanUndo);
        Assert.Null(target.Session.ExecutionState);
    }

    [Fact]
    public void TheTimelineIsAKeyboardListboxThatSeeks()
    {
        var target = RenderPanel(out _);
        target.Cut.Find("[data-simulation-action=enter]").Click();
        target.Cut.WaitForElement("[data-simulation-action=start]").Click();
        StepUntil(target, "[data-simulation-complete=Review]");
        var listbox = target.Cut.Find("[role=listbox]");
        var head = target.Cut.FindAll("[role=option]").Count - 1;

        listbox.KeyDown(new KeyboardEventArgs { Key = "Home" });
        target.Cut.WaitForAssertion(() => Assert.Equal("true", target.Cut.FindAll("[role=option]")[0].GetAttribute("aria-selected")));
        Assert.Equal(target.Cut.FindAll("[role=option]")[0].Id, target.Cut.Find("[role=listbox]").GetAttribute("aria-activedescendant"));
        Assert.Empty(target.Cut.FindAll("[data-simulation-complete]"));

        target.Cut.Find("[role=listbox]").KeyDown(new KeyboardEventArgs { Key = "End" });
        target.Cut.WaitForAssertion(() => Assert.Equal("true", target.Cut.FindAll("[role=option]")[head].GetAttribute("aria-selected")));
        Assert.NotNull(target.Cut.Find("[data-simulation-complete=Review]"));
    }

    [Fact]
    public void ReplayReportsThatTheRecordingReproduces()
    {
        var target = RenderPanel(out _);
        target.Cut.Find("[data-simulation-action=enter]").Click();
        target.Cut.WaitForElement("[data-simulation-action=start]").Click();
        StepUntil(target, "[data-simulation-complete=Review]");

        target.Cut.Find("[data-simulation-action=replay]").Click();

        target.Cut.WaitForAssertion(() => Assert.Equal("equivalent", target.Cut.Find("[data-simulation-replay]").GetAttribute("data-simulation-replay")));
    }

    [Fact]
    public void DisposingThePanelReturnsTheEditorToModeling()
    {
        var target = RenderPanel(out _);
        target.Cut.Find("[data-simulation-action=enter]").Click();
        target.Cut.WaitForAssertion(() => Assert.Equal(BpmnEditorMode.Simulation, target.Session.Mode));

        target.Scope.Render(parameters => parameters.Add(scope => scope.ChildContent, (RenderFragment)(_ => { })));

        target.Scope.WaitForAssertion(() => Assert.Equal(BpmnEditorMode.Modeling, target.Session.Mode));
        Assert.False(target.Session.State.IsReadOnly);
    }

    private TestScope<DynamicComponent> RenderPanel(out Model.BpmnDocument document)
    {
        var doc = BpmnXmlReader.Read(Walkthrough).Document;
        document = doc;
        RenderFragment modeling = builder => builder.AddContent(0, "Properties go here");
        return this.Render<DynamicComponent>(
            p => p.Add(c => c.Type, KitFixture.SimulationPanel)
                .Add(c => c.Parameters, new Dictionary<string, object> { ["ModelingContent"] = modeling }),
            scope: p => p.Add(c => c.Document, doc));
    }

    private static AngleSharp.Dom.IElement StepUntil(TestScope<DynamicComponent> target, string selector)
    {
        for (var steps = 0; steps < 30 && target.Cut.FindAll(selector).Count == 0; steps++)
        {
            target.Cut.Find("[data-simulation-action=step]").Click();
        }

        return target.Cut.WaitForElement(selector);
    }
}
