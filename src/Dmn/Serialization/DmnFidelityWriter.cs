using System.Text;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed partial class DmnFidelityWriter(DmnSourceDocument source)
{
    private readonly List<DmnInterchangeDiagnostic> _diagnostics = [];
    private int _order;

    internal IReadOnlyList<DmnInterchangeDiagnostic> Diagnostics => _diagnostics;

    internal string Write(DmnXmlNode original, DmnXmlNode current)
    {
        var originalIndex = Index(original);
        var currentIndex = Index(current);
        if (original.Key != current.Key)
        {
            throw new DmnProjectionException("The retained source does not belong to these definitions.", current.Handle);
        }

        foreach (var (key, existing) in originalIndex)
        {
            if (currentIndex.TryGetValue(key, out var edited)
                && (existing.Parent != edited.Parent || existing.Group != edited.Group))
            {
                throw new DmnProjectionException("A source-backed element cannot be moved to another parent or kind.", edited.Node.Handle);
            }
        }

        var root = source.Elements[original.Key];
        var rewritten = Rewrite(original, current);
        return rewritten is null
            ? source.OriginalXml
            : source.OriginalXml[..root.Start] + rewritten + source.OriginalXml[root.End..];
    }

    /// <summary>Returns the rewritten element source, or null when the element's source is unchanged.</summary>
    private string? Rewrite(DmnXmlNode original, DmnXmlNode current)
    {
        if (original.SourceIdentity is not null && !ReferenceEquals(original.SourceIdentity, current.SourceIdentity))
        {
            throw new DmnProjectionException("A source-backed handle cannot be reused by an unrelated element.", current.Handle);
        }

        if (original.Name != current.Name || original.IsText != current.IsText)
        {
            throw new DmnProjectionException("Changing the XML kind of a retained element is unsafe; create a new element instead.", current.Handle);
        }

        if (original.NamespaceDeclarations.Count != current.NamespaceDeclarations.Count
            || original.NamespaceDeclarations.Any(entry =>
                !current.NamespaceDeclarations.TryGetValue(entry.Key, out var value)
                || !string.Equals(entry.Value, value, StringComparison.Ordinal)))
        {
            throw new DmnProjectionException("Fidelity export does not alter imported namespace declarations.", current.Handle);
        }

        var location = source.Elements[original.Key];
        if (original.Opaque is not null || current.Opaque is not null)
        {
            if (!Equals(original.Opaque, current.Opaque))
            {
                throw new DmnProjectionException("Read-only source content cannot be edited or replaced.", current.Handle);
            }

            return null;
        }

        var edits = new List<DmnTextEdit>();
        EditAttributes(original, current, location, edits);
        if (original.IsText)
        {
            return RewriteText(original, current, location, edits);
        }

        if (original.Groups.Count != current.Groups.Count)
        {
            throw new DmnProjectionException("The source-backed element structure is incompatible with its model.", current.Handle);
        }

        RefuseImportedValuesTextEdit(original, current);
        var additionsForEmptyElement = new StringBuilder();
        for (var index = 0; index < original.Groups.Count; index++)
        {
            var oldGroup = original.Groups[index];
            var newGroup = current.Groups[index];
            if (oldGroup.Name != newGroup.Name)
            {
                throw new DmnProjectionException("The source-backed element structure is incompatible with its model.", current.Handle);
            }

            RewriteGroup(original, current, index, location, oldGroup, newGroup, edits, additionsForEmptyElement);
        }

        if (location.IsEmpty && additionsForEmptyElement.Length > 0)
        {
            var opening = Apply(location.Start, location.OpeningEnd, edits);
            return opening[..^2] + ">" + additionsForEmptyElement + "</" + location.LexicalName + ">";
        }

        return edits.Count == 0 ? null : Apply(location.Start, location.End, edits);
    }

    private void EditAttributes(DmnXmlNode original, DmnXmlNode current, DmnSourceElement location, List<DmnTextEdit> edits)
    {
        if (!original.Attributes.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(current.Attributes.Keys))
        {
            throw new DmnProjectionException("The retained element's attribute model changed unexpectedly.", current.Handle);
        }

        foreach (var (name, previous) in original.Attributes)
        {
            var next = current.Attributes[name];
            if (previous == next) continue;
            if (next.QualifiedName is not null)
            {
                DmnXmlRenderer.ValidateQualifiedName(next.QualifiedName, location.Element, current.Handle);
            }

            var attribute = location.Attributes.FirstOrDefault(item => item.LexicalName == name);
            if (attribute is null)
            {
                if (next.Value is not null)
                {
                    var insert = location.OpeningEnd - (location.IsEmpty ? 2 : 1);
                    edits.Add(Edit(insert, insert, $" {name}=\"{EscapeAttribute(next.Value, '"')}\""));
                }
            }
            else if (next.Value is null)
            {
                edits.Add(Edit(attribute.Start, attribute.End, string.Empty));
            }
            else
            {
                edits.Add(Edit(attribute.ValueStart, attribute.ValueEnd, EscapeAttribute(next.Value, attribute.Quote)));
            }
        }
    }

    private string? RewriteText(DmnXmlNode original, DmnXmlNode current, DmnSourceElement location, List<DmnTextEdit> edits)
    {
        if (original.Text == current.Text) return edits.Count == 0 ? null : Apply(location.Start, location.End, edits);
        if (location.Element.Nodes().Any(static node => node is not XText))
        {
            throw new DmnProjectionException("Changing this text would remove preserved nested content or comments.", current.Handle);
        }

        if (location.Element.Nodes().Any(static node => node is XCData))
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_EXPORT_TEXT_NORMALIZED", DmnDiagnosticSeverity.Info,
                "The explicitly edited text was rewritten without its original CDATA delimiters.", current.Handle));
        }

        var value = EscapeText(current.Text ?? string.Empty);
        if (location.IsEmpty)
        {
            var opening = Apply(location.Start, location.OpeningEnd, edits);
            return opening[..^2] + ">" + value + "</" + location.LexicalName + ">";
        }

        edits.Add(Edit(location.OpeningEnd, location.ClosingStart, value));
        return Apply(location.Start, location.End, edits);
    }

    private static Dictionary<string, (DmnXmlNode Node, string? Parent, string? Group)> Index(DmnXmlNode root)
    {
        var result = new Dictionary<string, (DmnXmlNode, string?, string?)>(StringComparer.Ordinal);
        var pending = new Stack<(DmnXmlNode Node, string? Parent, string? Group)>();
        pending.Push((root, null, null));
        while (pending.TryPop(out var entry))
        {
            if (!result.TryAdd(entry.Node.Key, entry))
            {
                throw new DmnProjectionException("Transient handles must be unique within a document.", entry.Node.Handle);
            }

            foreach (var group in entry.Node.Groups)
            {
                foreach (var child in group.Children) pending.Push((child, entry.Node.Key, group.Name));
            }
        }

        return result;
    }

    private string Slice(DmnSourceElement element) => source.OriginalXml[element.Start..element.End];

    private DmnTextEdit Edit(int start, int end, string replacement) => new(start, end, replacement, _order++);

    private string Apply(int start, int end, List<DmnTextEdit> edits)
    {
        var output = new StringBuilder(end - start);
        var position = start;
        foreach (var edit in edits.OrderBy(static edit => edit.Start).ThenBy(static edit => edit.End).ThenBy(static edit => edit.Order))
        {
            if (edit.Start < position || edit.End > end)
            {
                throw new DmnProjectionException("Overlapping source edits cannot be exported safely.");
            }

            output.Append(source.OriginalXml, position, edit.Start - position);
            output.Append(edit.Replacement);
            position = edit.End;
        }

        output.Append(source.OriginalXml, position, end - position);
        return output.ToString();
    }

    private static string EscapeAttribute(string text, char quote) => Escape(text, quote, attribute: true);

    private static string EscapeText(string text) => Escape(text, '"', attribute: false);

    private static string Escape(string text, char quote, bool attribute)
    {
        var result = new StringBuilder(text.Length);
        foreach (var character in text)
        {
            result.Append(character switch
            {
                '&' => "&amp;",
                '<' => "&lt;",
                '>' when !attribute => "&gt;",
                '"' when attribute && quote == '"' => "&quot;",
                '\'' when attribute && quote == '\'' => "&apos;",
                '\r' => "&#xD;",
                '\n' when attribute => "&#xA;",
                '\t' when attribute => "&#x9;",
                _ => character.ToString(),
            });
        }

        return result.ToString();
    }
}
