using Bunit;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Bpmn.Tests.Components;

/// <summary>Modeling and Simulation modes: Simulation is read-only by another name, and leaves the document alone.</summary>
public sealed class EditorModeTests : BunitContext
{
    private const string Xml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <definitions xmlns="http://www.omg.org/spec/BPMN/20100524/MODEL" id="d" targetNamespace="urn:test">
          <process id="p"><startEvent id="s" name="Start"/></process>
        </definitions>
        """;

    public EditorModeTests() => Services.AddBpmnComponents();

    [Fact]
    public async Task SimulationMakesTheSessionAndItsConfigurationReadOnly()
    {
        var scope = Render<BpmnEditorScope>(parameters => parameters.Add(p => p.Document, BpmnXmlReader.Read(Xml).Document));
        var session = scope.Instance.Session;

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Simulation));

        Assert.Equal(BpmnEditorMode.Simulation, session.Mode);
        Assert.Equal(BpmnEditorMode.Simulation, session.State.Mode);
        Assert.True(session.State.IsReadOnly);
        Assert.True(session.State.Configuration.IsReadOnly);

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Modeling));

        Assert.False(session.State.IsReadOnly);
        Assert.False(session.State.Configuration.IsReadOnly);
    }

    [Fact]
    public async Task LeavingSimulationKeepsTheHostsReadOnly()
    {
        var scope = Render<BpmnEditorScope>(parameters => parameters
            .Add(p => p.Document, BpmnXmlReader.Read(Xml).Document)
            .Add(p => p.IsReadOnly, true));
        var session = scope.Instance.Session;

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Simulation));
        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Modeling));

        Assert.True(session.State.IsReadOnly);
        Assert.True(session.State.Configuration.IsReadOnly);
    }

    [Fact]
    public async Task SimulationRefusesEditsAndUndoAndKeepsTheHistory()
    {
        var document = BpmnXmlReader.Read(Xml).Document;
        var scope = Render<BpmnEditorScope>(parameters => parameters.Add(p => p.Document, document));
        var session = scope.Instance.Session;
        await scope.InvokeAsync(() => session.ApplyAsync(new UpdatePropertiesCommand("s", "name", "Renamed")));
        var edited = session.EditedDocument;
        Assert.True(session.CanUndo);

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Simulation));
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.InvokeAsync(() => session.ApplyAsync(new UpdatePropertiesCommand("s", "name", "Again"))));
        _ = await Record.ExceptionAsync(() => scope.InvokeAsync(session.UndoAsync));

        Assert.Same(edited, session.EditedDocument);
        Assert.Equal("Renamed", session.EditedDocument!.FindFlowNode("s")!.Name);

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Modeling));

        Assert.Same(edited, session.EditedDocument);
        Assert.True(session.CanUndo);
        await scope.InvokeAsync(session.UndoAsync);
        Assert.Equal("Start", session.EditedDocument!.FindFlowNode("s")!.Name);
    }

    [Fact]
    public async Task SwitchingModesNeverRaisesDocumentChanged()
    {
        var changes = 0;
        var scope = Render<BpmnEditorScope>(parameters => parameters
            .Add(p => p.Document, BpmnXmlReader.Read(Xml).Document)
            .Add(p => p.OnDocumentChanged, (Model.BpmnDocument _) => changes++));
        var session = scope.Instance.Session;

        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Simulation));
        await scope.InvokeAsync(() => session.SetModeAsync(BpmnEditorMode.Modeling));

        Assert.Equal(0, changes);
        Assert.False(session.State.IsDirty);
    }

    [Fact]
    public async Task RejectsAnUnknownMode()
    {
        var scope = Render<BpmnEditorScope>();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => scope.Instance.Session.SetModeAsync((BpmnEditorMode)42));
    }
}
