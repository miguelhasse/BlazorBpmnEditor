using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

public sealed class DmnEditorSessionTests
{
    [Fact]
    public void CompoundEditCommitsOneSnapshotAndUndoRedoKeepHandles()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(decision.Logic);
        using var session = new DmnEditorSession(document, "document", "host-1");
        var events = new List<DmnSessionChangeKind>();
        session.Changed += (_, args) => events.Add(args.Kind);
        var guard = session.CaptureGuard();

        var result = session.Execute(new DmnCompoundCommand(
        [
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Renamed"),
            new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.Text, "amount + 1"),
        ]), guard);

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(session.CanUndo);
        Assert.False(session.IsCurrent(guard));
        var edited = Assert.IsType<DmnDecision>(session.Document.DrgElements[0]);
        Assert.Equal("Renamed", edited.Name);
        Assert.Equal(decision.Handle, edited.Handle);
        Assert.Equal("amount + 1", Assert.IsType<DmnLiteralExpression>(edited.Logic).Text);
        Assert.True(session.Undo().IsSuccess);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
        Assert.True(session.CanRedo);
        Assert.True(session.Redo().IsSuccess);
        Assert.Equal(3, session.Revision);
        Assert.Equal([DmnSessionChangeKind.Edit, DmnSessionChangeKind.Undo, DmnSessionChangeKind.Redo], events);
    }

    [Fact]
    public void CompoundRefusalLeavesDocumentAndHistoryUnchanged()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        using var session = new DmnEditorSession(document, "source");
        var result = session.Execute(new DmnCompoundCommand(
        [
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Changed"),
            new DmnSetExpressionPropertyCommand(DmnElementHandle.Create(), DmnExpressionProperty.Text, "bad"),
        ]));

        Assert.False(result.IsSuccess);
        Assert.Equal("DMN_ELEMENT_NOT_FOUND", result.ErrorCode);
        Assert.Same(document, session.Document);
        Assert.Equal(0, session.Revision);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void GuardRejectsStaleSelectionReadOnlyResetAndHostRevision()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        using var session = new DmnEditorSession(document, "source", "host-1");
        var original = session.CaptureGuard();
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.False(session.IsCurrent(original));
        Assert.Equal("DMN_STALE_STATE", session.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Stale"), original).ErrorCode);

        var selectionGuard = session.CaptureGuard();
        session.SetReadOnly(true);
        Assert.False(session.IsCurrent(selectionGuard));
        Assert.Equal("DMN_READ_ONLY", session.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "No")).ErrorCode);
        Assert.Equal("DMN_READ_ONLY", session.Undo().ErrorCode);
        Assert.True(session.Select(null));
        session.SetReadOnly(false);

        var hostGuard = session.CaptureGuard();
        Assert.True(session.TrySetSourceRevision(hostGuard, "host-2"));
        Assert.False(session.TrySetSourceRevision(hostGuard, "host-3"));
        var resetGuard = session.CaptureGuard();
        session.Reset(document, "source", "host-2");
        Assert.False(session.IsCurrent(resetGuard));
        Assert.Null(session.Selection);
        Assert.False(session.CanUndo);
        Assert.False(session.CanRedo);
    }

    [Fact]
    public void GuardedResetClearsHistoryAndSelectionAndRaisesOneResetEvent()
    {
        var original = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(original.DrgElements[0]);
        var replacement = CreateDocument();
        using var session = new DmnEditorSession(original, "original", "host-1");
        Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "One")).IsSuccess);
        Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Two")).IsSuccess);
        Assert.True(session.Undo().IsSuccess);
        Assert.True(session.CanUndo);
        Assert.True(session.CanRedo);
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var guard = session.CaptureGuard();
        var before = session.State;
        var events = new List<DmnSessionChangedEventArgs>();
        session.Changed += (_, args) => events.Add(args);

        Assert.True(session.TryReset(guard, replacement, "replacement", "host-2"));

        Assert.Same(replacement, session.Document);
        Assert.Equal("replacement", session.SourceIdentity);
        Assert.Equal("host-2", session.SourceRevision);
        Assert.Equal(before.Revision + 1, session.Revision);
        Assert.Equal(before.StateVersion + 1, session.StateVersion);
        Assert.Null(session.Selection);
        Assert.False(session.CanUndo);
        Assert.False(session.CanRedo);
        Assert.False(session.IsCurrent(guard));
        var change = Assert.Single(events);
        Assert.Equal(DmnSessionChangeKind.Reset, change.Kind);
        Assert.Same(replacement, change.Document);
        Assert.Equal("replacement", change.SourceIdentity);
        Assert.Equal("host-2", change.SourceRevision);
        Assert.Null(change.Selection);
        Assert.False(change.CanUndo);
        Assert.False(change.CanRedo);
    }

    [Theory]
    [InlineData("generation")]
    [InlineData("local-edit")]
    [InlineData("selection")]
    [InlineData("read-only")]
    [InlineData("source-revision")]
    public void GuardedResetRejectsEveryStaleStateWithoutSideEffects(string scenario)
    {
        var original = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(original.DrgElements[0]);
        using var session = new DmnEditorSession(original, "original", "host-1");
        var guard = session.CaptureGuard();
        switch (scenario)
        {
            case "generation":
                session.Reset(original, "original", "host-1");
                guard = session.CaptureGuard() with { Generation = guard.Generation };
                break;
            case "local-edit":
                Assert.True(session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Edited")).IsSuccess);
                break;
            case "selection":
                Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
                Assert.True(session.Select(null));
                break;
            case "read-only":
                session.SetReadOnly(true);
                session.SetReadOnly(false);
                break;
            case "source-revision":
                Assert.True(session.TrySetSourceRevision(guard, "host-2"));
                Assert.True(session.TrySetSourceRevision(session.CaptureGuard(), "host-1"));
                break;
            default:
                throw new InvalidOperationException("Unknown test scenario.");
        }

        var before = session.State;
        var events = new List<DmnSessionChangedEventArgs>();
        session.Changed += (_, args) => events.Add(args);

        Assert.False(session.TryReset(guard, CreateDocument(), "replacement", "host-3"));
        Assert.Equal(before, session.State);
        Assert.Empty(events);
    }

    [Fact]
    public void GuardedResetAllowsCurrentReadOnlyInspectionAndPreservesAccess()
    {
        using var session = new DmnEditorSession(CreateDocument(), "original", isReadOnly: true);
        var replacement = CreateDocument();
        var guard = session.CaptureGuard();

        Assert.True(session.TryReset(guard, replacement, "replacement"));

        Assert.Same(replacement, session.Document);
        Assert.True(session.IsReadOnly);
        Assert.False(session.IsCurrent(guard));
    }

    [Fact]
    public void GuardedResetRejectsDisposedSessionWithoutMutation()
    {
        var original = CreateDocument();
        var session = new DmnEditorSession(original, "original", "host-1");
        var guard = session.CaptureGuard();
        session.Dispose();
        var before = session.State;

        Assert.False(session.TryReset(guard, CreateDocument(), "replacement", "host-2"));
        Assert.Equal(before, session.State);
        Assert.Same(original, session.Document);
    }

    [Fact]
    public void GuardedResetValidatesArgumentsWithoutMutation()
    {
        using var session = new DmnEditorSession(CreateDocument(), "original");
        var guard = session.CaptureGuard();
        var before = session.State;

        Assert.Throws<ArgumentNullException>(() => session.TryReset(null!, CreateDocument(), "replacement"));
        Assert.Throws<ArgumentNullException>(() => session.TryReset(guard, null!, "replacement"));
        Assert.Throws<ArgumentException>(() => session.TryReset(guard, CreateDocument(), " "));
        Assert.Throws<ArgumentException>(() => session.TryReset(guard, CreateDocument(), "replacement", " "));
        Assert.Equal(before, session.State);
    }

    [Fact]
    public async Task ConcurrentEditAndGuardedResetCannotOverwriteEachOther()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        for (var iteration = 0; iteration < 50; iteration++)
        {
            var original = CreateDocument();
            var decision = Assert.IsType<DmnDecision>(original.DrgElements[0]);
            var replacement = CreateDocument();
            using var session = new DmnEditorSession(original, "original");
            using var gate = new ManualResetEventSlim();
            var guard = session.CaptureGuard();
            var editTask = Task.Run(() =>
            {
                gate.Wait(cancellationToken);
                return session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Edited"));
            }, cancellationToken);
            var resetTask = Task.Run(() =>
            {
                gate.Wait(cancellationToken);
                return session.TryReset(guard, replacement, "replacement");
            }, cancellationToken);
            gate.Set();

            var edit = await editTask.WaitAsync(cancellationToken);
            var reset = await resetTask.WaitAsync(cancellationToken);
            Assert.NotEqual(edit.IsSuccess, reset);
            if (reset)
            {
                Assert.Same(replacement, session.Document);
                Assert.Equal("DMN_ELEMENT_NOT_FOUND", edit.ErrorCode);
            }
            else
            {
                Assert.Equal("Edited", Assert.IsType<DmnDecision>(session.Document.DrgElements[0]).Name);
                Assert.Equal("original", session.SourceIdentity);
            }
        }
    }

    [Fact]
    public void DisposedSessionRejectsEditsAndInvalidatesGuards()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var session = new DmnEditorSession(document, "source");
        var guard = session.CaptureGuard();
        session.Dispose();

        Assert.False(session.IsCurrent(guard));
        Assert.Equal("DMN_SESSION_DISPOSED", session.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "No")).ErrorCode);
        Assert.Throws<ObjectDisposedException>(() => session.CaptureGuard());
    }

    [Fact]
    public void GuardRejectsSelectionAndAccessChangesEvenWhenValuesReturn()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        using var session = new DmnEditorSession(document, "source");
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        var selectionGuard = session.CaptureGuard();

        Assert.True(session.Select(null));
        Assert.True(session.Select(new DmnEditorSelection(decision.Handle)));
        Assert.False(session.IsCurrent(selectionGuard));

        var accessGuard = session.CaptureGuard();
        session.SetReadOnly(true);
        session.SetReadOnly(false);
        Assert.False(session.IsCurrent(accessGuard));
        Assert.Equal("DMN_STALE_STATE", session.Execute(
            new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, "Stale"), accessGuard).ErrorCode);
    }

    [Fact]
    public void UnchangedEditDoesNotCreateHistory()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        using var session = new DmnEditorSession(document, "source");
        var result = session.Execute(new DmnSetDecisionPropertyCommand(decision.Handle, DmnDecisionProperty.Name, decision.Name));

        Assert.True(result.IsSuccess);
        Assert.False(result.IsChanged);
        Assert.False(session.CanUndo);
        Assert.Same(document, session.Document);
    }

    [Fact]
    public void ImportedValuesAndOpaqueLogicCannotBeEditedOrReplaced()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" name="D" namespace="urn:d">
              <decision name="Imported"><literalExpression><importedValues name="x" namespace="urn:external" importType="urn:test"><importedElement>x</importedElement></importedValues></literalExpression></decision>
              <decision name="Opaque"><context><contextEntry/></context></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var imported = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var literal = Assert.IsType<DmnLiteralExpression>(imported.Logic);
        var opaque = Assert.IsType<DmnDecision>(document.DrgElements[1]);
        using var session = new DmnEditorSession(document, "source");

        Assert.Equal("DMN_EXPRESSION_READ_ONLY", session.Execute(
            new DmnSetExpressionPropertyCommand(literal.Handle, DmnExpressionProperty.TypeRef, "number")).ErrorCode);
        Assert.Equal("DMN_LOGIC_READ_ONLY", session.Execute(
            new DmnSetDecisionLogicCommand(imported.Handle, DmnDecisionLogicKind.None, true)).ErrorCode);
        Assert.Equal("DMN_LOGIC_READ_ONLY", session.Execute(
            new DmnSetDecisionLogicCommand(opaque.Handle, DmnDecisionLogicKind.LiteralExpression, true)).ErrorCode);
        Assert.Same(document, session.Document);
        Assert.Equal(xml, System.Text.Encoding.UTF8.GetString(DmnXmlWriter.Write(session.Document).Bytes!));
    }

    [Fact]
    public void DeletingRuleWithHiddenVendorDataIsAtomicAndRefused()
    {
        const string xml = """
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/" xmlns:v="urn:vendor" name="D" namespace="urn:d">
              <decision name="D"><decisionTable><output/><rule><extensionElements><v:keep>yes</v:keep></extensionElements><outputEntry><text>1</text></outputEntry></rule></decisionTable></decision>
            </definitions>
            """;
        var document = DmnXmlReader.Read(xml).Document;
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var table = Assert.IsType<DmnDecisionTable>(decision.Logic);
        using var session = new DmnEditorSession(document, "source");
        var result = session.Execute(new DmnRemoveTableRuleCommand(table.Handle, table.Rules[0].Handle));

        Assert.False(result.IsSuccess);
        Assert.Equal("DMN_EDIT_UNSAFE", result.ErrorCode);
        Assert.NotEmpty(result.Diagnostics);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ExtensionCommandCannotModifyOrDiscardReadOnlyExpressions()
    {
        var imported = new DmnLiteralExpression
        {
            ImportedValues = new DmnOpaqueElement { NamespaceUri = "urn:dmn", LocalName = "importedValues", SourceXml = "<importedValues/>" },
        };
        var decision = new DmnDecision { Name = "Decision", Logic = imported };
        var document = new DmnDocument
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [decision],
        };
        using var session = new DmnEditorSession(document, "source");
        var changed = document with
        {
            DrgElements = document.DrgElements.SetItem(0, decision with { Logic = imported with { TypeRef = "number" } }),
        };
        var discarded = document with { DrgElements = [] };

        Assert.Equal("DMN_READ_ONLY_CONTENT", session.Execute(new ReplaceDocumentCommand(changed)).ErrorCode);
        Assert.Equal("DMN_READ_ONLY_CONTENT", session.Execute(new ReplaceDocumentCommand(discarded)).ErrorCode);
        Assert.Same(document, session.Document);
        Assert.False(session.CanUndo);
    }

    [Fact]
    public void ExtensionCommandCannotAuthorUnsupportedExpressions()
    {
        var document = CreateDocument();
        var decision = Assert.IsType<DmnDecision>(document.DrgElements[0]);
        var unsupported = new DmnOpaqueExpression { NamespaceUri = "urn:vendor", LocalName = "logic", SourceXml = "<logic/>" };
        var candidate = document with
        {
            DrgElements = document.DrgElements.SetItem(0, decision with { Logic = unsupported }),
        };
        using var session = new DmnEditorSession(document, "source");

        var result = session.Execute(new ReplaceDocumentCommand(candidate));

        Assert.Equal("DMN_READ_ONLY_CONTENT", result.ErrorCode);
        Assert.Same(document, session.Document);
    }

    private static DmnDocument CreateDocument() =>
        new()
        {
            Definitions = new DmnDefinitions { Name = "D", Namespace = "urn:d" },
            DrgElements = [new DmnDecision { Name = "Decision", Logic = new DmnLiteralExpression { Text = "amount" } }],
        };

    private sealed record ReplaceDocumentCommand(DmnDocument Replacement) : IDmnEditCommand
    {
        public DmnEditResult Apply(DmnDocument document) => DmnEditResult.Success(Replacement);
    }
}
