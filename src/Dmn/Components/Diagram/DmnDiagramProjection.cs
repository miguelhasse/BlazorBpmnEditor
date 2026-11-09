using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A document projection and the identities needed to handle view interactions.</summary>
/// <param name="View">The immutable view for the active diagram.</param>
/// <param name="DiagramHandle">The active DMNDI diagram, or null when none was selected.</param>
/// <param name="Targets">Every presentation key mapped to its source identities.</param>
/// <param name="Diagnostics">Information about unresolved references and incomplete geometry.</param>
public sealed record DmnDiagramProjection(
    DmnDiagramView View,
    DmnElementHandle? DiagramHandle,
    ImmutableDictionary<string, DmnDiagramProjectionTarget> Targets,
    ImmutableArray<DmnDiagramProjectionDiagnostic> Diagnostics);
