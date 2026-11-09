using System.Text;
using Bpmn.Demo.Shared.Dmn;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Hosting;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Hosting;

public sealed class DemoDmnWorkspaceTests
{
    private const string Source = """
        <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                     id="definitions" namespace="urn:demo">
          <decision id="decision" name="Original">
            <literalExpression id="expression"><text>1</text></literalExpression>
          </decision>
        </definitions>
        """;

    [Fact]
    public async Task SaveUsesExpectedRevisionAndClearsDirtyState()
    {
        var host = Host();
        using var workspace = await OpenAsync(host);
        ChangeName(workspace, "Edited");

        var result = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        var saved = await DmnDocumentHosting.OpenAsync(host, "model", TestContext.Current.CancellationToken);

        Assert.Equal(DemoDmnSaveStatus.Saved, result.Status);
        Assert.False(workspace.IsDirty);
        Assert.Equal(saved.Revision, workspace.Session.SourceRevision);
        Assert.Equal("Edited", Decision(DmnXmlReader.Read(saved.Content!.Value).Document).Name);
    }

    [Fact]
    public async Task SaveConflictDoesNotOverwriteNewerHostRevision()
    {
        var host = Host();
        using var workspace = await OpenAsync(host);
        ChangeName(workspace, "Local");
        var originalRevision = workspace.Session.SourceRevision;
        var external = Encoding.UTF8.GetBytes(Source.Replace("Original", "External", StringComparison.Ordinal));
        var changed = await host.SaveAsync("model", external, originalRevision, TestContext.Current.CancellationToken);

        var result = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        var saved = await DmnDocumentHosting.OpenAsync(host, "model", TestContext.Current.CancellationToken);

        Assert.Equal(DmnDocumentSaveStatus.Saved, changed.Status);
        Assert.Equal(DemoDmnSaveStatus.Conflict, result.Status);
        Assert.Equal(originalRevision, workspace.Session.SourceRevision);
        Assert.True(workspace.IsDirty);
        Assert.Equal("External", Decision(DmnXmlReader.Read(saved.Content!.Value).Document).Name);
    }

    [Fact]
    public async Task SaveKeepsLaterEditsDirtyAndAdvancesTheirBaseRevision()
    {
        var host = Host();
        var delayed = new DelayedSaveHost(host);
        using var workspace = await OpenAsync(delayed);
        ChangeName(workspace, "First");
        var originalRevision = workspace.Session.SourceRevision;

        var pending = workspace.SaveAsync(TestContext.Current.CancellationToken);
        await delayed.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
        ChangeName(workspace, "Second");
        delayed.Release();
        var first = await pending;
        var saved = await DmnDocumentHosting.OpenAsync(host, "model", TestContext.Current.CancellationToken);

        Assert.Equal(DemoDmnSaveStatus.SavedEarlierSnapshot, first.Status);
        Assert.True(workspace.IsDirty);
        Assert.NotEqual(originalRevision, workspace.Session.SourceRevision);
        Assert.Equal(saved.Revision, workspace.Session.SourceRevision);
        Assert.Equal("First", Decision(DmnXmlReader.Read(saved.Content!.Value).Document).Name);
        Assert.Equal("Second", Decision(workspace.Session.Document).Name);

        var second = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DemoDmnSaveStatus.Saved, second.Status);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public async Task SaveAfterSourceResetReportsCommittedButDetached()
    {
        var host = Host();
        var delayed = new DelayedSaveHost(host);
        using var workspace = await OpenAsync(delayed);
        ChangeName(workspace, "Saved snapshot");
        var oldRevision = workspace.Session.SourceRevision;

        var pending = workspace.SaveAsync(TestContext.Current.CancellationToken);
        await delayed.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
        var replacement = DmnXmlReader.Read(Source).Document;
        workspace.Session.Reset(replacement, "model", oldRevision);
        delayed.Release();
        var result = await pending;

        Assert.Equal(DemoDmnSaveStatus.SavedDetached, result.Status);
        Assert.Same(replacement, workspace.Session.Document);
        Assert.Equal(oldRevision, workspace.Session.SourceRevision);
        var next = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        Assert.Equal(DemoDmnSaveStatus.Conflict, next.Status);
    }

    [Fact]
    public async Task ConcurrentSaveIsRefusedUntilTheFirstCompletes()
    {
        var delayed = new DelayedSaveHost(Host());
        using var workspace = await OpenAsync(delayed);
        ChangeName(workspace, "Edited");
        var first = workspace.SaveAsync(TestContext.Current.CancellationToken);
        await delayed.Started.Task.WaitAsync(TestContext.Current.CancellationToken);

        var second = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        delayed.Release();

        Assert.Equal(DemoDmnSaveStatus.Busy, second.Status);
        Assert.Equal(DemoDmnSaveStatus.Saved, (await first).Status);
    }

    [Fact]
    public async Task ReadOnlyCannotSaveOrReplaceDraft()
    {
        var host = Host();
        using var workspace = await OpenAsync(host);
        workspace.Session.SetReadOnly(true);
        var guard = workspace.Session.CaptureGuard();

        var result = await workspace.SaveAsync(TestContext.Current.CancellationToken);
        var replaced = workspace.ReplaceDraft(DmnXmlReader.Read(Source), guard);

        Assert.Equal(DemoDmnSaveStatus.ReadOnly, result.Status);
        Assert.False(replaced);
        Assert.False(workspace.IsDirty);
    }

    [Fact]
    public async Task ReloadDoesNotReplaceAnEditMadeWhileTheHostIsReading()
    {
        var host = new DelayedReadHost(Host());
        using var workspace = await OpenAsync(host);
        host.DelayNextRead();

        var pending = workspace.ReloadAsync(TestContext.Current.CancellationToken);
        await host.Started.Task.WaitAsync(TestContext.Current.CancellationToken);
        ChangeName(workspace, "Newer local edit");
        host.Release();
        var result = await pending;

        Assert.True(result.IsStale);
        Assert.Equal("Newer local edit", Decision(workspace.Session.Document).Name);
        Assert.True(workspace.IsDirty);
    }

    [Fact]
    public async Task ImportDoesNotReplaceAnEditMadeAfterTheOffer()
    {
        using var workspace = await OpenAsync(Host());
        var guard = workspace.Session.CaptureGuard();
        var imported = DmnXmlReader.Read(Source.Replace("Original", "Imported", StringComparison.Ordinal));
        ChangeName(workspace, "Newer local edit");

        var replaced = workspace.ReplaceDraft(imported, guard);

        Assert.False(replaced);
        Assert.Equal("Newer local edit", Decision(workspace.Session.Document).Name);
        Assert.True(workspace.IsDirty);
    }

    [Fact]
    public async Task ReloadUpdatesTheSavedSnapshotWithoutChangingReadOnlyAccess()
    {
        var host = Host();
        using var workspace = await OpenAsync(host);
        var external = Encoding.UTF8.GetBytes(Source.Replace("Original", "External", StringComparison.Ordinal));
        var changed = await host.SaveAsync("model", external, workspace.Session.SourceRevision, TestContext.Current.CancellationToken);
        workspace.Session.SetReadOnly(true);

        var result = await workspace.ReloadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(DmnDocumentReadStatus.Found, result.Status);
        Assert.False(result.IsStale);
        Assert.Equal("External", Decision(workspace.Session.Document).Name);
        Assert.Equal(changed.Revision, workspace.Session.SourceRevision);
        Assert.True(workspace.Session.IsReadOnly);
        Assert.False(workspace.IsDirty);
    }

    private static DemoDmnDocumentHost Host() => new("model", Encoding.UTF8.GetBytes(Source));

    private static async Task<DemoDmnWorkspace> OpenAsync(IDmnDocumentHost host)
    {
        var opened = await DmnDocumentHosting.OpenAsync(host, "model", TestContext.Current.CancellationToken);
        return new DemoDmnWorkspace(host, DmnXmlReader.Read(opened.Content!.Value).Document, "model", opened.Revision!);
    }

    private static DmnDecision Decision(DmnDocument document) => Assert.Single(document.DrgElements.OfType<DmnDecision>());

    private static void ChangeName(DemoDmnWorkspace workspace, string name)
    {
        var edit = workspace.Session.Execute(new DmnSetDecisionPropertyCommand(
            Decision(workspace.Session.Document).Handle, DmnDecisionProperty.Name, name));
        Assert.True(edit.IsSuccess, edit.Message);
    }

    private sealed class DelayedSaveHost(IDmnDocumentHost inner) : IDmnDocumentHost
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ValueTask<DmnDocumentReadResult> OpenAsync(string documentId, CancellationToken cancellationToken = default) =>
            inner.OpenAsync(documentId, cancellationToken);

        public async ValueTask<DmnDocumentSaveResult> SaveAsync(
            string documentId,
            ReadOnlyMemory<byte> content,
            string? expectedRevision,
            CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await _release.Task.WaitAsync(cancellationToken);
            return await inner.SaveAsync(documentId, content, expectedRevision, cancellationToken);
        }

        public void Release() => _release.TrySetResult();
    }

    private sealed class DelayedReadHost(IDmnDocumentHost inner) : IDmnDocumentHost
    {
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _delay;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<DmnDocumentReadResult> OpenAsync(string documentId, CancellationToken cancellationToken = default)
        {
            if (_delay)
            {
                Started.TrySetResult();
                await _release.Task.WaitAsync(cancellationToken);
            }

            return await inner.OpenAsync(documentId, cancellationToken);
        }

        public ValueTask<DmnDocumentSaveResult> SaveAsync(
            string documentId,
            ReadOnlyMemory<byte> content,
            string? expectedRevision,
            CancellationToken cancellationToken = default) =>
            inner.SaveAsync(documentId, content, expectedRevision, cancellationToken);

        public void DelayNextRead() => _delay = true;

        public void Release() => _release.TrySetResult();
    }
}
