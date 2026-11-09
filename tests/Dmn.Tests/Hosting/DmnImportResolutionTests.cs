using System.Text;

using Hasseware.AspNetCore.Components.Dmn.Hosting;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Hosting;

public sealed class DmnImportResolutionTests
{
    [Fact]
    public async Task ReadAsyncReturnsParsedDocumentOnlyAfterCheckingItsActualNamespace()
    {
        var resolver = ResolvedXml("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                         name="Imported" namespace="urn:model" />
            """);

        var result = await DmnImportResolution.ReadAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken);

        Assert.Equal(DmnImportReadStatus.Read, result.Status);
        Assert.Equal("urn:model", result.Import!.Document.Definitions.Namespace);
        Assert.Equal("host-id", result.Resolution.Document!.DocumentId);
    }

    [Fact]
    public async Task ReadAsyncRejectsActualNamespaceDifferentFromResolverDeclaration()
    {
        var resolver = ResolvedXml("""
            <definitions xmlns="https://www.omg.org/spec/DMN/20240513/MODEL/"
                         name="Imported" namespace="urn:other" />
            """);

        var result = await DmnImportResolution.ReadAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken);

        Assert.Equal(DmnImportReadStatus.NamespaceMismatch, result.Status);
        Assert.Null(result.Import);
        Assert.NotEmpty(result.Detail!);
    }

    [Theory]
    [InlineData("<definitions", DmnImportReadStatus.InvalidXml)]
    [InlineData("""<definitions xmlns="https://www.omg.org/spec/DMN/20191111/MODEL/" />""", DmnImportReadStatus.UnsupportedVersion)]
    public async Task ReadAsyncReportsInvalidOrUnsupportedImportedXml(string xml, DmnImportReadStatus expected)
    {
        var result = await DmnImportResolution.ReadAsync(new("urn:model"), ResolvedXml(xml), TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Status);
        Assert.Null(result.Import);
        Assert.NotEmpty(result.Detail!);
    }

    [Fact]
    public async Task ReadAsyncPreservesUnresolvedHostOutcome()
    {
        var resolver = new FakeResolver(new(DmnImportResolutionStatus.Forbidden, Detail: "Access denied"));

        var result = await DmnImportResolution.ReadAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken);

        Assert.Equal(DmnImportReadStatus.Unresolved, result.Status);
        Assert.Equal(DmnImportResolutionStatus.Forbidden, result.Resolution.Status);
        Assert.Equal("Access denied", result.Detail);
        Assert.Null(result.Import);
    }

    [Fact]
    public async Task ResolveAsyncWithoutResolverReportsNotConfigured()
    {
        var reference = new DmnImportReference("urn:model", "https://example.invalid/never-fetch.dmn");

        var result = await DmnImportResolution.ResolveAsync(reference, null, TestContext.Current.CancellationToken);

        Assert.Equal(DmnImportResolutionStatus.NotConfigured, result.Status);
        Assert.Null(result.Document);
    }

    [Fact]
    public async Task ResolveAsyncFoundCopiesBytesAndPreservesIdentifiers()
    {
        var bytes = new byte[] { 1, 2, 3 };
        var reference = new DmnImportReference("urn:model", "../literal-location.dmn", "urn:import-type", "alias");
        var resolver = new FakeResolver(new(DmnImportResolutionStatus.Found, new("host-id", "urn:model", bytes, "revision-1")));

        var result = await DmnImportResolution.ResolveAsync(reference, resolver, TestContext.Current.CancellationToken);
        bytes[0] = 9;

        Assert.Same(reference, resolver.Reference);
        Assert.Equal("host-id", result.Document!.DocumentId);
        Assert.Equal("revision-1", result.Document.Revision);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.Document.Content.ToArray());
    }

    [Theory]
    [InlineData(DmnImportResolutionStatus.NotFound)]
    [InlineData(DmnImportResolutionStatus.Ambiguous)]
    [InlineData(DmnImportResolutionStatus.Forbidden)]
    [InlineData(DmnImportResolutionStatus.Unavailable)]
    [InlineData(DmnImportResolutionStatus.Unsupported)]
    public async Task ResolveAsyncUnresolvedPreservesStatusAndDetail(DmnImportResolutionStatus status)
    {
        var resolver = new FakeResolver(new(status, Detail: "Host explanation"));

        var result = await DmnImportResolution.ResolveAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken);

        Assert.Equal(status, result.Status);
        Assert.Equal("Host explanation", result.Detail);
    }

    [Fact]
    public async Task ResolveAsyncMismatchedNamespaceRejectsHostResult()
    {
        var resolver = new FakeResolver(new(DmnImportResolutionStatus.Found, new("id", "urn:other", new byte[] { 1 })));

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await DmnImportResolution.ResolveAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsyncUnsuccessfulResultWithDocumentRejectsHostResult()
    {
        var resolver = new FakeResolver(new(DmnImportResolutionStatus.Forbidden, new("id", "urn:model", new byte[] { 1 })));

        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await DmnImportResolution.ResolveAsync(new("urn:model"), resolver, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResolveAsyncCancelledAfterResolutionRejectsLateResult()
    {
        using var cancellation = new CancellationTokenSource();
        var resolver = new FakeResolver(new(DmnImportResolutionStatus.NotFound)) { OnResolve = cancellation.Cancel };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await DmnImportResolution.ResolveAsync(new("urn:model"), resolver, cancellation.Token));
    }

    private static FakeResolver ResolvedXml(string xml) =>
        new(new(DmnImportResolutionStatus.Found, new("host-id", "urn:model", Encoding.UTF8.GetBytes(xml))));

    private sealed class FakeResolver(DmnImportResolutionResult result) : IDmnImportResolver
    {
        public DmnImportReference? Reference { get; private set; }
        public Action? OnResolve { get; init; }

        public ValueTask<DmnImportResolutionResult> ResolveAsync(
            DmnImportReference reference,
            CancellationToken cancellationToken = default)
        {
            Reference = reference;
            OnResolve?.Invoke();
            return ValueTask.FromResult(result);
        }
    }
}
