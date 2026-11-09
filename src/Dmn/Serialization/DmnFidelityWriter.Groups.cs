using System.Text;
using System.Xml.Linq;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed partial class DmnFidelityWriter
{
    private void RewriteGroup(
        DmnXmlNode parent,
        DmnXmlNode currentParent,
        int groupIndex,
        DmnSourceElement parentLocation,
        DmnXmlGroup original,
        DmnXmlGroup current,
        List<DmnTextEdit> edits,
        StringBuilder additionsForEmptyElement)
    {
        var originalKeys = original.Children.Select(static child => child.Key).ToArray();
        var currentKeys = current.Children.Select(static child => child.Key).ToArray();
        var oldByKey = original.Children.ToDictionary(static child => child.Key, StringComparer.Ordinal);

        if (originalKeys.SequenceEqual(currentKeys, StringComparer.Ordinal))
        {
            for (var index = 0; index < original.Children.Count; index++)
            {
                var previous = original.Children[index];
                if (Rewrite(previous, current.Children[index]) is { } rewritten)
                {
                    var location = source.Elements[previous.Key];
                    edits.Add(Edit(location.Start, location.End, rewritten));
                }
            }

            return;
        }

        var retained = currentKeys.ToHashSet(StringComparer.Ordinal);
        foreach (var removed in original.Children.Where(child => !retained.Contains(child.Key)))
        {
            if (!CanDelete(removed))
            {
                throw new DmnProjectionException(
                    "Deleting this element would discard read-only, vendor, or otherwise unrepresented source content.",
                    removed.Handle);
            }
        }

        var locations = original.Children.Select(child => source.Elements[child.Key]).ToArray();
        for (var index = 1; index < locations.Length; index++)
        {
            var gap = source.OriginalXml[locations[index - 1].End..locations[index].Start];
            if (!string.IsNullOrWhiteSpace(gap))
            {
                throw new DmnProjectionException(
                    "Reordering or changing this collection would move preserved content between its elements.",
                    currentParent.Handle);
            }
        }

        var rendered = current.Children.Select(child =>
            oldByKey.TryGetValue(child.Key, out var previous)
                ? Rewrite(previous, child) ?? Slice(source.Elements[previous.Key])
                : DmnXmlRenderer.Render(child, parentLocation.Element)).ToArray();

        if (locations.Length == 0)
        {
            var addition = string.Concat(rendered);
            if (parentLocation.IsEmpty)
            {
                additionsForEmptyElement.Append(addition);
            }
            else if (addition.Length > 0)
            {
                var position = FindInsertion(parent, groupIndex, parentLocation);
                edits.Add(Edit(position, position, addition));
            }

            return;
        }

        var separator = locations.Length > 1
            ? source.OriginalXml[locations[0].End..locations[1].Start]
            : string.Empty;
        for (var index = 0; index < locations.Length; index++)
        {
            var replacement = index < rendered.Length ? rendered[index] : string.Empty;
            if (index == locations.Length - 1 && rendered.Length > locations.Length)
            {
                replacement += string.Concat(rendered.Skip(locations.Length).Select(item => separator + item));
            }

            edits.Add(Edit(locations[index].Start, locations[index].End, replacement));
        }
    }

    private int FindInsertion(DmnXmlNode parent, int groupIndex, DmnSourceElement location)
    {
        var insertion = location.ClosingStart;
        for (var index = groupIndex + 1; index < parent.Groups.Count; index++)
        {
            var candidates = parent.Groups[index].Children
                .Select(child => source.Elements[child.Key].Start)
                .ToArray();
            if (candidates.Length > 0) insertion = Math.Min(insertion, candidates.Min());
        }

        foreach (var child in location.Element.Elements())
        {
            var rank = UnmodeledChildRank(parent, child);
            if (rank > groupIndex)
            {
                insertion = Math.Min(insertion, source.Locations[child].Start);
            }
        }

        return insertion;
    }

    private static double UnmodeledChildRank(DmnXmlNode parent, XElement child)
    {
        if (child.Name == XName.Get("extensionElements", DmnNamespaces.Model))
        {
            var description = parent.Groups.FindIndex(static group => group.Name == "description");
            if (description >= 0) return description + 0.5;
        }

        if (parent.Name == XName.Get("decision", DmnNamespaces.Model)
            && child.Name.NamespaceName == DmnNamespaces.Model
            && child.Name.LocalName is "supportedObjective" or "impactedPerformanceIndicator" or "decisionMaker"
                or "decisionOwner" or "usingProcess" or "usingTask")
        {
            var logic = parent.Groups.FindIndex(static group => group.Name == "logic");
            if (logic >= 0) return logic - 0.5;
        }

        return -1;
    }
    private bool CanDelete(DmnXmlNode node)
    {
        if (node.Opaque is not null) return false;
        var location = source.Elements[node.Key];
        foreach (var attribute in location.Element.Attributes())
        {
            if (attribute.IsNamespaceDeclaration) continue;
            if (attribute.Name.Namespace != XNamespace.None || !node.Attributes.ContainsKey(attribute.Name.LocalName)) return false;
        }

        var children = new Dictionary<XElement, DmnXmlNode>(ReferenceEqualityComparer.Instance);
        foreach (var represented in node.Groups.SelectMany(static group => group.Children))
        {
            children.Add(source.Elements[represented.Key].Element, represented);
        }
        foreach (var child in location.Element.Nodes())
        {
            if (child is XElement element)
            {
                if (!children.TryGetValue(element, out var represented) || !CanDelete(represented)) return false;
            }
            else if (child is XText text)
            {
                if (!node.IsText && !string.IsNullOrWhiteSpace(text.Value)) return false;
            }
            else
            {
                return false;
            }
        }

        return true;
    }

    private static void RefuseImportedValuesTextEdit(DmnXmlNode original, DmnXmlNode current)
    {
        var oldImported = original.Groups.FirstOrDefault(static group => group.Name == "importedValues");
        var newImported = current.Groups.FirstOrDefault(static group => group.Name == "importedValues");
        if (oldImported is null || newImported is null || (oldImported.Children.Count == 0 && newImported.Children.Count == 0)) return;

        var oldText = original.Groups.First(static group => group.Name == "text").Children.FirstOrDefault()?.Text;
        var newText = current.Groups.First(static group => group.Name == "text").Children.FirstOrDefault()?.Text;
        if (!string.Equals(oldText, newText, StringComparison.Ordinal))
        {
            throw new DmnProjectionException("Imported-values expressions are read-only and cannot be replaced with text.", current.Handle);
        }
    }
}
