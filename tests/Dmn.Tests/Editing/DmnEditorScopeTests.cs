using Bunit;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnEditorScopeTests : BunitContext
{
    [Fact]
    public async Task LoadDiagnosticsRemainVisibleAfterOperationsAndRefreshOnReset()
    {
        var decision = new DmnDecision { Id = "decision" };
        var document = DiagramTestData.WithDiagram(DiagramTestData.Empty(decision),
            new DmnShape
            {
                DmnElementRef = DiagramTestData.Reference("decision"),
                Bounds = new DmnBounds { X = 0, Y = 0, Width = 90, Height = 40 },
            });
        using var session = new DmnEditorSession(document, "source", isReadOnly: true);
        var scope = Render<DmnEditorScope>(parameters => parameters
            .Add(component => component.Session, session)
            .AddChildContent<ScopeProbe>());
        var context = scope.FindComponent<ScopeProbe>().Instance.Context!;
        Assert.Contains(context.OperationDiagnostics, item => item.Code == "DMN_DRD_SIZE_NORMALIZED");

        await scope.InvokeAsync(() => context.ReportAsync(DmnEditResult.Reject("TEST_REFUSAL", "Refused")));

        Assert.Contains(context.OperationDiagnostics, item => item.Code == "DMN_DRD_SIZE_NORMALIZED");
        session.Reset(session.Document, "normalized");
        scope.WaitForAssertion(() =>
        {
            Assert.Empty(context.OperationDiagnostics);
            Assert.Null(context.OperationError);
        });
        Assert.True(context.IsReadOnly);
    }

    [Fact]
    public void ScopeCascadesSessionAndUpdatesImmutableState()
    {
        var decision = new DmnDecision { Id = "decision", Name = "Before", Logic = new DmnLiteralExpression { Text = "1" } };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision],
        };
        using var session = new DmnEditorSession(document, "source");
        var scope = Render<DmnEditorScope>(parameters => parameters
            .Add(component => component.Session, session)
            .AddChildContent<ScopeProbe>());
        var probe = scope.FindComponent<ScopeProbe>();
        var before = probe.Instance.State!;

        var result = session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "After"));

        Assert.True(result.IsSuccess);
        scope.WaitForAssertion(() => Assert.Equal(1, probe.Instance.State!.Revision));
        Assert.Same(session, probe.Instance.Session);
        Assert.Equal("Before", Assert.IsType<DmnDecision>(before.Document.DrgElements[0]).Name);
        Assert.Equal("After", Assert.IsType<DmnDecision>(probe.Instance.State!.Document.DrgElements[0]).Name);
        Assert.True(probe.Instance.State.CanUndo);
    }

    [Fact]
    public void PropertyScopeRequiresExistingTargetAndRejectsStaleDraft()
    {
        var decision = new DmnDecision { Id = "decision", Name = "Before", Logic = new DmnLiteralExpression { Text = "1" } };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision],
        };
        using var session = new DmnEditorSession(document, "source");
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var scope = new DmnPropertyScope(session, decision.Handle);

        Assert.Throws<ArgumentException>(() => new DmnPropertyScope(session, DmnElementHandle.Create()));
        Assert.True(session.Select(null));
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.False(scope.IsCurrent);
        var result = scope.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Stale"));
        Assert.Equal("DMN_STALE_STATE", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    public sealed class ScopeProbe : ComponentBase
    {
        [CascadingParameter]
        public DmnEditorContext? Context { get; set; }

        [CascadingParameter]
        public DmnEditorSession? Session { get; set; }

        [CascadingParameter]
        public DmnEditorState? State { get; set; }
    }
}
