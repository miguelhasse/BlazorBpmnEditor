using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Pastes a closed immutable clipboard as one edit, with fresh identities and explicit geometry offsets.</summary>
/// <remarks>
/// Destination model namespace, language defaults and captured namespace bindings must match.
/// Missing coordinates remain missing; neither geometry nor service membership is inferred.
/// </remarks>
public sealed record DmnDiagramPasteCommand(
    DmnGraphClipboard Clipboard,
    DmnElementHandle Diagram,
    double OffsetX = 20,
    double OffsetY = 20) : IDmnEditCommand
{
    /// <inheritdoc />
    public DmnEditResult Apply(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(Clipboard);
        if (!double.IsFinite(OffsetX) || !double.IsFinite(OffsetY))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "Clipboard offsets must be finite.");
        }

        if (!DiagramCommandSupport.TryDiagram(document, Diagram, out var diagram, out var diagramIndex))
        {
            return DiagramCommandSupport.Missing();
        }

        var snapshot = Clipboard.Snapshot;
        if (snapshot.Definitions.Namespace != document.Definitions.Namespace
            || snapshot.Definitions.ExpressionLanguage != document.Definitions.ExpressionLanguage
            || snapshot.Definitions.TypeLanguage != document.Definitions.TypeLanguage
            || snapshot.Definitions.NamespaceDeclarations.Any(binding =>
                document.Definitions.NamespaceDeclarations.GetValueOrDefault(binding.Key) != binding.Value))
        {
            return DmnEditResult.Reject("DMN_DRD_CLIPBOARD_CONTEXT", "The destination must retain the captured model namespace, language defaults and namespace bindings.");
        }

        var export = DmnXmlWriter.Write(document);
        if (!export.Success) return DmnEditResult.Unsafe(export.Diagnostics);
        var usedIds = DiagramReferenceSafety.CountIds(export.Bytes!).Keys.ToHashSet(StringComparer.Ordinal);
        var identifiers = new Dictionary<string, string>(StringComparer.Ordinal);
        var nodes = DmnModelTraversal.SemanticNodes(snapshot).Skip(1).Concat(DmnModelTraversal.DiagramNodes(snapshot).Skip(2));
        foreach (var id in nodes.Select(DmnGraphClipboard.Identifier).OfType<string>())
        {
            string fresh;
            do
            {
                fresh = $"copy_{Guid.NewGuid():N}";
            }
            while (!usedIds.Add(fresh));
            identifiers.Add(id, fresh);
        }

        var clone = new DmnGraphCloneSupport(
            identifiers, snapshot.Definitions.Namespace!, OffsetX, OffsetY,
            id => DiagramCommandSupport.CreateReference(document, diagram, id));
        var drg = snapshot.DrgElements.Select(item => (DmnDrgElement)clone.Clone(item)).ToImmutableArray();
        var artifacts = snapshot.Artifacts.Select(item => (DmnArtifact)clone.Clone(item)).ToImmutableArray();
        var depictions = snapshot.DiagramInterchange!.Diagrams[0].Elements
            .Select(item => (DmnDiagramElement)clone.Clone(item)).ToImmutableArray();
        if (!depictions.All(DiagramCommandSupport.ValidDepiction))
        {
            return DmnEditResult.Reject("DMN_DRD_INVALID_GEOMETRY", "The offset would produce invalid or nonfinite diagram geometry.");
        }

        var candidate = document with
        {
            DrgElements = document.DrgElements.AddRange(drg),
            Artifacts = document.Artifacts.AddRange(artifacts),
        };
        candidate = DiagramCommandSupport.ReplaceDiagram(candidate, diagramIndex, diagram with { Elements = diagram.Elements.AddRange(depictions) });
        return DiagramCommandSupport.Commit(document, candidate, checkAddedIds: true);
    }
}
