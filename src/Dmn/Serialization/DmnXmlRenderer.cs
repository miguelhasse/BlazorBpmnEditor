using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static class DmnXmlRenderer
{
    internal static string Render(DmnXmlNode node, XElement? parent)
    {
        var namespaces = NamespaceScope(parent);
        if (parent is null)
        {
            foreach (var (prefix, uri) in node.NamespaceDeclarations)
            {
                if (prefix == "xmlns" || (prefix == "xml" && uri != XNamespace.Xml.NamespaceName))
                {
                    throw new DmnProjectionException("A reserved XML namespace prefix cannot be rebound.", node.Handle);
                }

                if (prefix.Length > 0) XmlConvert.VerifyNCName(prefix);
                namespaces[prefix] = uri;
            }
        }

        AddQualifiedNameNamespaces(node, namespaces, parent is null);
        AddRequiredNamespaces(node, namespaces);
        var element = Build(node, namespaces, isRoot: true);

        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings
        {
            OmitXmlDeclaration = true,
            ConformanceLevel = ConformanceLevel.Fragment,
            NewLineHandling = NewLineHandling.Entitize,
        }))
        {
            element.WriteTo(writer);
        }

        return output.ToString();
    }

    private static void AddQualifiedNameNamespaces(DmnXmlNode node, Dictionary<string, string> namespaces, bool canonical)
    {
        var requested = new Dictionary<string, string>(StringComparer.Ordinal);
        var pending = new Stack<DmnXmlNode>();
        pending.Push(node);
        while (pending.TryPop(out var current))
        {
            foreach (var attribute in current.Attributes.Values)
            {
                if (attribute.QualifiedName is not { } name) continue;
                var lexical = name.LexicalValue.Trim();
                var colon = lexical.IndexOf(':');
                var prefix = colon < 0 ? string.Empty : lexical[..colon];
                var local = colon < 0 ? lexical : lexical[(colon + 1)..];
                try
                {
                    XmlConvert.VerifyNCName(local);
                    if (prefix.Length > 0) XmlConvert.VerifyNCName(prefix);
                }
                catch (XmlException)
                {
                    throw new DmnProjectionException("A diagram reference is not a valid QName.", current.Handle);
                }

                if (name.NamespaceUri is null
                    || (requested.TryGetValue(prefix, out var existing) && existing != name.NamespaceUri))
                {
                    throw new DmnProjectionException("Diagram references have incompatible namespace bindings.", current.Handle);
                }

                requested[prefix] = name.NamespaceUri;
            }

            foreach (var group in current.Groups)
            {
                foreach (var child in group.Children) pending.Push(child);
            }
        }

        foreach (var (prefix, uri) in requested)
        {
            if (namespaces.TryGetValue(prefix, out var existing) && existing != uri)
            {
                if (prefix.Length != 0 || canonical)
                {
                    throw new DmnProjectionException("A diagram QName prefix conflicts with its existing namespace binding.", node.Handle);
                }
            }

            namespaces[prefix] = uri;
        }
    }

    internal static void ValidateQualifiedName(DmnQualifiedName name, XElement? context, DmnElementHandle? handle)
    {
        ValidateQualifiedName(name, NamespaceScope(context), handle);
    }

    private static XElement Build(DmnXmlNode node, Dictionary<string, string> namespaces, bool isRoot)
    {
        if (node.Opaque is not null)
        {
            throw new DmnProjectionException("Read-only source content cannot be synthesized or copied to a new location.", node.Handle);
        }

        var result = new XElement(node.Name);
        foreach (var (name, attribute) in node.Attributes)
        {
            if (attribute.Value is null) continue;
            if (attribute.QualifiedName is not null) ValidateQualifiedName(attribute.QualifiedName, namespaces, node.Handle);
            result.Add(new XAttribute(name, attribute.Value));
        }

        if (isRoot)
        {
            foreach (var (prefix, uri) in namespaces)
            {
                if (prefix == "xml") continue;
                result.Add(new XAttribute(prefix.Length == 0 ? XName.Get("xmlns") : XNamespace.Xmlns + prefix, uri));
            }
        }

        if (node.IsText)
        {
            result.Add(new XText(node.Text ?? string.Empty));
        }

        foreach (var group in node.Groups)
        {
            foreach (var child in group.Children) result.Add(Build(child, namespaces, isRoot: false));
        }

        return result;
    }

    private static Dictionary<string, string> NamespaceScope(XElement? element)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [""] = element is null ? DmnNamespaces.Model : string.Empty,
            ["xml"] = XNamespace.Xml.NamespaceName,
        };
        if (element is null) return result;

        foreach (var ancestor in element.AncestorsAndSelf().Reverse())
        {
            foreach (var attribute in ancestor.Attributes().Where(static attribute => attribute.IsNamespaceDeclaration))
            {
                var prefix = attribute.Name.LocalName == "xmlns" ? string.Empty : attribute.Name.LocalName;
                result[prefix] = attribute.Value;
            }
        }

        return result;
    }

    private static void AddRequiredNamespaces(DmnXmlNode node, Dictionary<string, string> namespaces)
    {
        if (node.Name.NamespaceName.Length != 0 && !namespaces.ContainsValue(node.Name.NamespaceName))
        {
            var basePrefix = node.Name.NamespaceName switch
            {
                DmnNamespaces.Model => "dmn",
                DmnNamespaces.Diagram => "dmndi",
                DmnNamespaces.DiagramCommon => "dc",
                DmnNamespaces.DiagramInterchange => "di",
                _ => "ns",
            };
            var prefix = basePrefix;
            for (var index = 1; namespaces.ContainsKey(prefix); index++)
            {
                prefix = string.Concat(basePrefix, index.ToString(CultureInfo.InvariantCulture));
            }

            namespaces.Add(prefix, node.Name.NamespaceName);
        }

        foreach (var group in node.Groups)
        {
            foreach (var child in group.Children) AddRequiredNamespaces(child, namespaces);
        }
    }

    private static void ValidateQualifiedName(
        DmnQualifiedName name,
        Dictionary<string, string> namespaces,
        DmnElementHandle? handle)
    {
        var lexical = name.LexicalValue.Trim();
        var colon = lexical.IndexOf(':');
        var prefix = colon < 0 ? string.Empty : lexical[..colon];
        var local = colon < 0 ? lexical : lexical[(colon + 1)..];
        try
        {
            XmlConvert.VerifyNCName(local);
            if (prefix.Length != 0) XmlConvert.VerifyNCName(prefix);
        }
        catch (XmlException)
        {
            throw new DmnProjectionException("A diagram reference is not a valid QName.", handle);
        }

        if (name.NamespaceUri is null
            || !namespaces.TryGetValue(prefix, out var actual)
            || !string.Equals(name.NamespaceUri, actual, StringComparison.Ordinal))
        {
            throw new DmnProjectionException(
                "A diagram reference does not resolve to its declared namespace in the existing XML context.", handle);
        }
    }
}
