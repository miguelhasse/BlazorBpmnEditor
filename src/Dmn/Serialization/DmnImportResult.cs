using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

/// <summary>A successfully parsed document and import notices.</summary>
/// <param name="Document">The immutable model and its retained source.</param>
/// <param name="Diagnostics">Import diagnostics.</param>
public sealed record DmnImportResult(DmnDocument Document, ImmutableArray<DmnInterchangeDiagnostic> Diagnostics);
