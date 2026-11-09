using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Hosting;

/// <summary>Coordinates optional, host-controlled resolution of DMN imports.</summary>
public static class DmnImportResolution
{
    /// <summary>Resolves and securely reads an import only when its actual model namespace matches.</summary>
    /// <param name="reference">The identifiers declared by the importing document.</param>
    /// <param name="resolver">A host-owned resolver, or null when external imports are unavailable.</param>
    /// <param name="cancellationToken">Cancels obsolete resolution work.</param>
    /// <returns>The host outcome and a verified model, or an explicit content failure.</returns>
    /// <remarks>Successful reading does not imply semantic, schema, or expression validity.</remarks>
    public static async ValueTask<DmnImportReadResult> ReadAsync(
        DmnImportReference reference,
        IDmnImportResolver? resolver,
        CancellationToken cancellationToken = default)
    {
        var resolution = await ResolveAsync(reference, resolver, cancellationToken).ConfigureAwait(false);
        if (resolution.Status != DmnImportResolutionStatus.Found)
        {
            return new DmnImportReadResult(DmnImportReadStatus.Unresolved, resolution, Detail: resolution.Detail);
        }

        DmnImportResult import;
        try
        {
            import = DmnXmlReader.Read(resolution.Document!.Content);
        }
        catch (DmnUnsupportedVersionException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new DmnImportReadResult(DmnImportReadStatus.UnsupportedVersion, resolution, Detail: exception.Message);
        }
        catch (DmnXmlException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new DmnImportReadResult(DmnImportReadStatus.InvalidXml, resolution, Detail: exception.Message);
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (!string.Equals(import.Document.Definitions.Namespace, reference.NamespaceUri, StringComparison.Ordinal))
        {
            return new DmnImportReadResult(
                DmnImportReadStatus.NamespaceMismatch,
                resolution,
                Detail: "The imported document's definitions namespace does not match the requested import namespace.");
        }

        return new DmnImportReadResult(DmnImportReadStatus.Read, resolution, import);
    }

    /// <summary>Resolves an import, or reports that no resolver is configured.</summary>
    /// <param name="reference">The import identifiers as supplied by the document.</param>
    /// <param name="resolver">A host-owned resolver, or null when external imports are unavailable.</param>
    /// <param name="cancellationToken">Cancels obsolete resolution work.</param>
    /// <returns>A validated outcome and a snapshot of any returned bytes.</returns>
    public static async ValueTask<DmnImportResolutionResult> ResolveAsync(
        DmnImportReference reference,
        IDmnImportResolver? resolver,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference.NamespaceUri);
        cancellationToken.ThrowIfCancellationRequested();
        if (resolver is null)
        {
            return new DmnImportResolutionResult(DmnImportResolutionStatus.NotConfigured);
        }

        var result = await resolver.ResolveAsync(reference, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (result is null || !Enum.IsDefined(result.Status))
        {
            throw new InvalidOperationException("The DMN import resolver returned an invalid result.");
        }

        if (result.Status != DmnImportResolutionStatus.Found)
        {
            if (result.Document is not null)
            {
                throw new InvalidOperationException("The DMN import resolver returned a document for an unsuccessful resolution.");
            }

            return result;
        }

        if (result.Document is not { } document
            || string.IsNullOrWhiteSpace(document.DocumentId)
            || !string.Equals(document.NamespaceUri, reference.NamespaceUri, StringComparison.Ordinal)
            || document.Content.IsEmpty
            || document.Revision is not null && string.IsNullOrWhiteSpace(document.Revision))
        {
            throw new InvalidOperationException("The DMN import resolver returned an invalid or mismatched document.");
        }

        return result with { Document = document with { Content = document.Content.ToArray() } };
    }
}
