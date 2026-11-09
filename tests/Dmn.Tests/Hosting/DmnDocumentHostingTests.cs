using Hasseware.AspNetCore.Components.Dmn.Hosting;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Hosting;

public sealed class DmnDocumentHostingTests
{
    [Fact]
    public async Task OpenAsyncFoundDocumentCopiesHostBuffer()
    {
        byte[] bytes = [1, 2, 3];
        var host = new FakeHost { ReadResult = new(DmnDocumentReadStatus.Found, bytes, "revision-1") };

        var result = await DmnDocumentHosting.OpenAsync(host, "opaque-id", TestContext.Current.CancellationToken);
        bytes[0] = 9;

        Assert.Equal(DmnDocumentReadStatus.Found, result.Status);
        Assert.Equal("revision-1", result.Revision);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.Content!.Value.ToArray());
    }

    [Theory]
    [InlineData(DmnDocumentReadStatus.NotFound)]
    [InlineData(DmnDocumentReadStatus.Forbidden)]
    [InlineData(DmnDocumentReadStatus.Unavailable)]
    public async Task OpenAsyncExplicitFailurePreservesStatus(DmnDocumentReadStatus status)
    {
        var host = new FakeHost { ReadResult = new(status, Detail: "Not available.") };

        var result = await DmnDocumentHosting.OpenAsync(host, "opaque-id", TestContext.Current.CancellationToken);

        Assert.Equal(status, result.Status);
        Assert.Equal("Not available.", result.Detail);
        Assert.Null(result.Content);
    }

    [Fact]
    public async Task OpenAsyncFoundWithoutRevisionRejectsHostResult()
    {
        var host = new FakeHost { ReadResult = new(DmnDocumentReadStatus.Found, new byte[] { 1 }) };

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnDocumentHosting.OpenAsync(host, "opaque-id", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveAsyncExistingDocumentForwardsExpectedRevision()
    {
        var host = new FakeHost { SaveResult = new(DmnDocumentSaveStatus.Conflict, "revision-2") };

        var result = await DmnDocumentHosting.SaveAsync(host, "opaque-id", new byte[] { 1 }, "revision-1", TestContext.Current.CancellationToken);

        Assert.Equal("opaque-id", host.SavedDocumentId);
        Assert.Equal("revision-1", host.ExpectedRevision);
        Assert.Equal(DmnDocumentSaveStatus.Conflict, result.Status);
        Assert.Equal("revision-2", result.Revision);
    }

    [Fact]
    public async Task SaveAsyncNewDocumentUsesCreateOnlyCondition()
    {
        var host = new FakeHost { SaveResult = new(DmnDocumentSaveStatus.Saved, "revision-1") };

        var result = await DmnDocumentHosting.SaveAsync(host, "new-id", new byte[] { 1 }, null, TestContext.Current.CancellationToken);

        Assert.Null(host.ExpectedRevision);
        Assert.Equal(DmnDocumentSaveStatus.Saved, result.Status);
        Assert.Equal("revision-1", result.Revision);
    }

    [Fact]
    public async Task SaveAsyncMutableCallerBufferSendsSnapshotToHost()
    {
        byte[] bytes = [1, 2, 3];
        var host = new FakeHost { SaveResult = new(DmnDocumentSaveStatus.Saved, "revision-1") };

        await DmnDocumentHosting.SaveAsync(host, "opaque-id", bytes, null, TestContext.Current.CancellationToken);
        bytes[0] = 9;

        Assert.Equal(new byte[] { 1, 2, 3 }, host.SavedContent.ToArray());
    }

    [Fact]
    public async Task SaveAsyncSuccessWithoutRevisionRejectsHostResult()
    {
        var host = new FakeHost { SaveResult = new(DmnDocumentSaveStatus.Saved) };

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await DmnDocumentHosting.SaveAsync(host, "opaque-id", new byte[] { 1 }, null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SaveAsyncCancellationAfterHostSavedReturnsConfirmedSuccess()
    {
        using var cancellation = new CancellationTokenSource();
        var host = new FakeHost
        {
            SaveResult = new(DmnDocumentSaveStatus.Saved, "revision-1"),
            OnSave = cancellation.Cancel,
        };

        var result = await DmnDocumentHosting.SaveAsync(host, "opaque-id", new byte[] { 1 }, null, cancellation.Token);

        Assert.Equal(DmnDocumentSaveStatus.Saved, result.Status);
    }

    [Fact]
    public async Task SaveAsyncStaleRevisionDoesNotOverwriteNewerContent()
    {
        var host = new RevisionHost();
        var token = TestContext.Current.CancellationToken;
        var updated = await DmnDocumentHosting.SaveAsync(host, "decision", new byte[] { 2 }, "revision-1", token);

        var stale = await DmnDocumentHosting.SaveAsync(host, "decision", new byte[] { 3 }, "revision-1", token);
        var stored = await DmnDocumentHosting.OpenAsync(host, "decision", token);

        Assert.Equal(DmnDocumentSaveStatus.Saved, updated.Status);
        Assert.Equal(DmnDocumentSaveStatus.Conflict, stale.Status);
        Assert.Equal(updated.Revision, stale.Revision);
        Assert.Equal(new byte[] { 2 }, stored.Content!.Value.ToArray());
    }

    private sealed class FakeHost : IDmnDocumentHost
    {
        public DmnDocumentReadResult ReadResult { get; init; } = new(DmnDocumentReadStatus.NotFound);
        public DmnDocumentSaveResult SaveResult { get; init; } = new(DmnDocumentSaveStatus.Unavailable);
        public Action? OnSave { get; init; }
        public string? SavedDocumentId { get; private set; }
        public string? ExpectedRevision { get; private set; }
        public ReadOnlyMemory<byte> SavedContent { get; private set; }

        public ValueTask<DmnDocumentReadResult> OpenAsync(
            string documentId,
            CancellationToken cancellationToken = default) => ValueTask.FromResult(ReadResult);

        public ValueTask<DmnDocumentSaveResult> SaveAsync(
            string documentId,
            ReadOnlyMemory<byte> content,
            string? expectedRevision,
            CancellationToken cancellationToken = default)
        {
            SavedDocumentId = documentId;
            SavedContent = content;
            ExpectedRevision = expectedRevision;
            OnSave?.Invoke();
            return ValueTask.FromResult(SaveResult);
        }
    }

    private sealed class RevisionHost : IDmnDocumentHost
    {
        private readonly object _gate = new();
        private byte[] _content = [1];
        private string _revision = "revision-1";

        public ValueTask<DmnDocumentReadResult> OpenAsync(string documentId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                return ValueTask.FromResult(new DmnDocumentReadResult(DmnDocumentReadStatus.Found, _content, _revision));
            }
        }

        public ValueTask<DmnDocumentSaveResult> SaveAsync(
            string documentId,
            ReadOnlyMemory<byte> content,
            string? expectedRevision,
            CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                if (expectedRevision != _revision)
                {
                    return ValueTask.FromResult(new DmnDocumentSaveResult(DmnDocumentSaveStatus.Conflict, _revision));
                }

                _content = content.ToArray();
                _revision = "revision-2";
                return ValueTask.FromResult(new DmnDocumentSaveResult(DmnDocumentSaveStatus.Saved, _revision));
            }
        }
    }
}
