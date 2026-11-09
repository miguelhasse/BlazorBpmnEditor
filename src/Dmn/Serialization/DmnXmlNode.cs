using System.Collections.Immutable;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed class DmnXmlNode(string key, XName name, DmnElementHandle? handle)
{
    internal string Key { get; } = key;
    internal XName Name { get; } = name;
    internal DmnElementHandle? Handle { get; } = handle;
    internal object? SourceIdentity { get; init; }
    internal Dictionary<string, DmnXmlAttribute> Attributes { get; } = new(StringComparer.Ordinal);
    internal List<DmnXmlGroup> Groups { get; } = [];
    internal bool IsText { get; init; }
    internal string? Text { get; init; }
    internal object? Opaque { get; init; }
    internal ImmutableDictionary<string, string> NamespaceDeclarations { get; set; } =
        ImmutableDictionary<string, string>.Empty.WithComparers(StringComparer.Ordinal);

    internal DmnXmlNode Attribute(string name, string? value)
    {
        Attributes.Add(name, new DmnXmlAttribute(value, null));
        return this;
    }

    internal DmnXmlNode QualifiedAttribute(string name, DmnQualifiedName? value)
    {
        Attributes.Add(name, new DmnXmlAttribute(value?.LexicalValue, value));
        return this;
    }

    internal DmnXmlNode Group(string name, IEnumerable<DmnXmlNode> children)
    {
        Groups.Add(new DmnXmlGroup(name, children.ToList()));
        return this;
    }
}
