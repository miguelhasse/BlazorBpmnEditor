using Bpmn.Demo.Shared.Dmn;

using Hasseware.AspNetCore.Components.Dmn.Hosting;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Hosting;

public sealed class DemoDmnDocumentHostTests
{
    [Fact]
    public async Task HostCopiesDocumentBytesAndEnforcesConditionalWrites()
    {
        var seed = new byte[] { 1, 2, 3 };
        var host = new DemoDmnDocumentHost("document", seed);
        seed[0] = 9;
        var original = await host.OpenAsync("document", TestContext.Current.CancellationToken);

        Assert.Equal(new byte[] { 1, 2, 3 }, original.Content!.Value.ToArray());
        var replacement = new byte[] { 4, 5 };
        var saved = await host.SaveAsync("document", replacement, original.Revision, TestContext.Current.CancellationToken);
        replacement[0] = 9;
        var stale = await host.SaveAsync("document", new byte[] { 6 }, original.Revision, TestContext.Current.CancellationToken);
        var current = await host.OpenAsync("document", TestContext.Current.CancellationToken);

        Assert.Equal(DmnDocumentSaveStatus.Saved, saved.Status);
        Assert.NotEqual(original.Revision, saved.Revision);
        Assert.Equal(DmnDocumentSaveStatus.Conflict, stale.Status);
        Assert.Equal(saved.Revision, stale.Revision);
        Assert.Equal(new byte[] { 4, 5 }, current.Content!.Value.ToArray());
    }

    [Fact]
    public async Task HostTreatsNullRevisionAsCreateOnly()
    {
        var host = new DemoDmnDocumentHost("existing", new byte[] { 1 });

        var conflict = await host.SaveAsync("existing", new byte[] { 2 }, null, TestContext.Current.CancellationToken);
        var created = await host.SaveAsync("new", new byte[] { 3 }, null, TestContext.Current.CancellationToken);
        var missing = await host.SaveAsync("absent", new byte[] { 4 }, "old", TestContext.Current.CancellationToken);

        Assert.Equal(DmnDocumentSaveStatus.Conflict, conflict.Status);
        Assert.Equal(DmnDocumentSaveStatus.Saved, created.Status);
        Assert.Equal(DmnDocumentSaveStatus.NotFound, missing.Status);
    }

    [Fact]
    public async Task ConcurrentWritesAtTheSameRevisionHaveOneWinner()
    {
        var host = new DemoDmnDocumentHost("document", new byte[] { 0 });
        var cancellationToken = TestContext.Current.CancellationToken;
        var original = await host.OpenAsync("document", cancellationToken);
        var writes = Enumerable.Range(1, 12).Select(value => Task.Run(async () =>
        {
            var result = await host.SaveAsync("document", new byte[] { (byte)value }, original.Revision, cancellationToken);
            return (Value: value, Result: result);
        }, cancellationToken));

        var results = await Task.WhenAll(writes);
        var winner = Assert.Single(results, item => item.Result.Status == DmnDocumentSaveStatus.Saved);
        var current = await host.OpenAsync("document", cancellationToken);

        Assert.All(results.Where(item => item.Value != winner.Value),
            item => Assert.Equal(DmnDocumentSaveStatus.Conflict, item.Result.Status));
        Assert.Equal(new byte[] { (byte)winner.Value }, current.Content!.Value.ToArray());
    }
}
