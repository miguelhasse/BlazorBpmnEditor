using System.Collections.Immutable;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>A complete export, or diagnostics explaining why it was refused.</summary>
public sealed class DmnExportResult
{
    private readonly byte[]? _bytes;

    internal DmnExportResult(byte[]? bytes, ImmutableArray<DmnInterchangeDiagnostic> diagnostics)
    {
        _bytes = bytes is null ? null : (byte[])bytes.Clone();
        Diagnostics = diagnostics;
    }

    /// <summary>True only when complete output is available.</summary>
    public bool Success => _bytes is not null;

    /// <summary>A copy of the complete output bytes, or null when export was refused.</summary>
    public byte[]? Bytes => _bytes is null ? null : (byte[])_bytes.Clone();

    /// <summary>The output without a defensive copy, for internal readers that never mutate it.</summary>
    internal byte[]? SharedBytes => _bytes;

    /// <summary>Loss, refusal, and normalization notices.</summary>
    public ImmutableArray<DmnInterchangeDiagnostic> Diagnostics { get; }
}
