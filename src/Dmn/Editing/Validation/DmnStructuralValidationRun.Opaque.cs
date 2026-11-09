using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private static OpaqueSourceIndex InspectOpaqueSource(DmnDocument document, IEnumerable<DmnNode> semanticNodes)
    {
        var knownIds = new Dictionary<string, List<DmnNode>>(StringComparer.Ordinal);
        var uncertainIds = new HashSet<string>(StringComparer.Ordinal);
        var hasUnknownIds = false;
        var hasUnmodeledContent = false;
        var source = document.Source;
        foreach (var node in semanticNodes)
        {
            var (xml, localName, namespaceUri, includeRoot) = node switch
            {
                DmnOpaqueElement opaque => (opaque.SourceXml, opaque.LocalName, opaque.NamespaceUri, true),
                DmnOpaqueExpression opaque => (opaque.SourceXml, opaque.LocalName, opaque.NamespaceUri, false),
                _ => (null, null, null, false),
            };
            if (xml is null)
            {
                continue;
            }

            if (source is null || !ReferenceEquals(node.SourceIdentity, source.Identity)
                || node.SourceHandle != node.Handle
                || !source.Elements.TryGetValue(node.Handle.ToString(), out var sourceElement)
                || sourceElement.Element.Name.LocalName != localName
                || sourceElement.Element.Name.NamespaceName != namespaceUri
                || !string.Equals(source.GetOriginalElementXml(node.Handle), xml, StringComparison.Ordinal))
            {
                hasUnknownIds = true;
                continue;
            }

            var elements = includeRoot ? sourceElement.Element.DescendantsAndSelf() : sourceElement.Element.Descendants();
            foreach (var element in elements)
            {
                var id = (string?)element.Attribute("id");
                if (!string.IsNullOrEmpty(id))
                {
                    if (!knownIds.TryGetValue(id, out var owners))
                    {
                        owners = [];
                        knownIds.Add(id, owners);
                    }

                    owners.Add(node);
                }
            }
        }

        if (source is not null)
        {
            var tracked = source.Elements.Values.Select(static element => element.Element).ToHashSet();
            foreach (var element in source.Parsed.Descendants().Where(element => !tracked.Contains(element)))
            {
                hasUnmodeledContent = true;
                if ((string?)element.Attribute("id") is { Length: > 0 } id)
                {
                    uncertainIds.Add(id);
                }
            }
        }

        return new OpaqueSourceIndex(knownIds, uncertainIds, hasUnknownIds, hasUnmodeledContent);
    }

    private sealed record OpaqueSourceIndex(
        Dictionary<string, List<DmnNode>> KnownIds,
        HashSet<string> UncertainIds,
        bool HasUnknownIds,
        bool HasUnmodeledContent);
}
