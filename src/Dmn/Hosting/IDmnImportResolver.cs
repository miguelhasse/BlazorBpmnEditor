namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Resolves external imports using host-controlled identity and authorization.</summary>
/// <remarks>The editor does not fetch document-provided location URIs itself.</remarks>
public interface IDmnImportResolver
{
    /// <summary>Resolves an import or returns an explicit unresolved outcome.</summary>
    /// <param name="reference">The imported namespace and other document-provided identifiers.</param>
    /// <param name="cancellationToken">Cancels obsolete resolution work.</param>
    /// <returns>The imported document or an explicit failure status.</returns>
    public ValueTask<DmnImportResolutionResult> ResolveAsync(
        DmnImportReference reference,
        CancellationToken cancellationToken = default);
}
