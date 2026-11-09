using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DiagramReferenceSafety
{
    private static readonly HashSet<string> NonReferenceAttributes = new(StringComparer.Ordinal)
    {
        "id", "name", "label", "namespace", "expressionLanguage", "typeLanguage", "exporter",
        "exporterVersion", "typeRef", "textFormat", "locationURI", "importType", "hitPolicy",
        "aggregation", "preferredOrientation", "outputLabel", "associationDirection", "documentation",
        "resolution", "x", "y", "width", "height", "isCollapsed", "isListedInputData",
        "useAlternativeInputDataShape",
    };

    private static readonly HashSet<string> ModeledElements = new(StringComparer.Ordinal)
    {
        "definitions", "import", "decision", "inputData", "businessKnowledgeModel", "knowledgeSource",
        "decisionService", "informationRequirement", "knowledgeRequirement", "authorityRequirement",
        "requiredDecision", "requiredInput", "requiredKnowledge", "requiredAuthority", "outputDecision",
        "encapsulatedDecision", "inputDecision", "variable", "association", "sourceRef", "targetRef",
        "textAnnotation", "description", "question", "allowedAnswers", "type", "owner",
        "literalExpression", "decisionTable", "input", "inputExpression", "inputValues", "output",
        "outputValues", "defaultOutputEntry", "annotation", "rule", "inputEntry", "outputEntry",
        "annotationEntry", "text", "DMNDI", "DMNDiagram", "DMNShape", "DMNEdge", "DMNLabel",
        "DMNDecisionServiceDividerLine", "Size", "Bounds", "waypoint", "Text",
    };

    internal static (string Code, string Message)? Check(byte[] original, byte[] candidate, bool checkRemovedReferences)
    {
        var before = Read(original);
        var after = Read(candidate);
        var oldIds = IdCounts(before);
        var newIds = IdCounts(after);
        foreach (var (id, count) in newIds)
        {
            if (count > oldIds.GetValueOrDefault(id) && !DiagramCommandSupport.IsValidId(id))
            {
                return ("DMN_DRD_INVALID_ID", $"The new XML id '{id}' is not a valid XML NCName.");
            }

            if (count > 1 && count > oldIds.GetValueOrDefault(id))
            {
                return ("DMN_DRD_DUPLICATE_ID", $"The edit would introduce a duplicate XML id '{id}'.");
            }

            if (count > oldIds.GetValueOrDefault(id) && oldIds.GetValueOrDefault(id) == 0 && HasReference(before, id))
            {
                return ("DMN_DRD_EXISTING_REFERENCE", $"Preserved XML may already reference the new id '{id}'.");
            }
        }

        if (!checkRemovedReferences) return null;
        var removed = oldIds.Where(item => item.Value > newIds.GetValueOrDefault(item.Key))
            .Select(static item => item.Key)
            .ToArray();
        foreach (var id in removed)
        {
            if (oldIds[id] > 1)
            {
                return ("DMN_DRD_AMBIGUOUS_ID", $"The removed XML id '{id}' is not unique.");
            }
        }

        foreach (var id in removed)
        {
            if (HasReference(after, id))
            {
                return ("DMN_DRD_REFERENCED", $"The removed id '{id}' may still be referenced by preserved XML.");
            }
        }

        return null;
    }

    internal static bool HasSingleId(byte[] xml, string id) => CountIds(xml).GetValueOrDefault(id) == 1;

    internal static Dictionary<string, int> CountIds(byte[] xml) => IdCounts(Read(xml));

    internal static bool HasReference(byte[] xml, string id) => HasReference(Read(xml), id);

    private static XDocument Read(byte[] xml)
    {
        using var stream = new MemoryStream(xml, writable: false);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = DmnXmlReader.MaximumBytes,
        });
        return XDocument.Load(reader, LoadOptions.PreserveWhitespace);
    }

    private static Dictionary<string, int> IdCounts(XDocument document)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var attribute in document.Descendants().Attributes()
            .Where(static item => !item.IsNamespaceDeclaration && item.Name.LocalName == "id"))
        {
            result[attribute.Value] = result.GetValueOrDefault(attribute.Value) + 1;
        }

        return result;
    }

    private static bool HasReference(XDocument document, string id)
    {
        foreach (var element in document.Descendants())
        {
            var modeled = IsModeled(element);
            foreach (var attribute in element.Attributes())
            {
                if (attribute.IsNamespaceDeclaration || attribute.Name == XName.Get("id")) continue;
                if (modeled && attribute.Name.Namespace == XNamespace.None && NonReferenceAttributes.Contains(attribute.Name.LocalName)) continue;
                if (ContainsToken(attribute.Value, id, requireMarker: false)
                    || ContainsToken(Uri.UnescapeDataString(attribute.Value), id, requireMarker: false))
                {
                    return true;
                }
            }

            foreach (var text in element.Nodes().OfType<XText>())
            {
                if (ContainsToken(text.Value, id, requireMarker: modeled)
                    || ContainsToken(Uri.UnescapeDataString(text.Value), id, requireMarker: modeled))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsModeled(XElement element) =>
        ModeledElements.Contains(element.Name.LocalName)
        && element.Name.NamespaceName is DmnNamespaces.Model or DmnNamespaces.Diagram
            or DmnNamespaces.DiagramInterchange or DmnNamespaces.DiagramCommon;

    private static bool ContainsToken(string value, string id, bool requireMarker)
    {
        if (id.Length == 0) return false;
        var start = 0;
        while (start < value.Length)
        {
            var index = value.IndexOf(id, start, StringComparison.Ordinal);
            if (index < 0) return false;
            var before = index == 0 ? '\0' : value[index - 1];
            var end = index + id.Length;
            var after = end == value.Length ? '\0' : value[end];
            if (!NameCharacter(before) && !NameCharacter(after)
                && (!requireMarker || before is '#' or ':')) return true;
            start = index + 1;
        }

        return false;
    }

    private static bool NameCharacter(char value) =>
        char.IsLetterOrDigit(value) || value is '_' or '-' or '.';
}
