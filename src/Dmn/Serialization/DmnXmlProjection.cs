using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static partial class DmnXmlProjection
{
    private static readonly XNamespace Model = DmnNamespaces.Model;
    private static readonly XNamespace Diagram = DmnNamespaces.Diagram;
    private static readonly XNamespace DiagramInterchange = DmnNamespaces.DiagramInterchange;
    private static readonly XNamespace DiagramCommon = DmnNamespaces.DiagramCommon;
    private static readonly ConditionalWeakTable<DmnSourceDocument, DmnXmlNode> OriginalProjections = new();

    /// <summary>
    /// Projects the imported model once per source; every fidelity export compares against it and
    /// projection trees are never mutated after creation.
    /// </summary>
    internal static DmnXmlNode Original(DmnSourceDocument source) =>
        OriginalProjections.GetValue(source, static item => Create(item.OriginalModel));

    internal static DmnXmlNode Create(DmnDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (document.Definitions is null) throw new DmnProjectionException("Definitions are required.");
        var definitions = document.Definitions;
        var root = Named(definitions, Model + "definitions")
            .Attribute("namespace", definitions.Namespace)
            .Attribute("expressionLanguage", definitions.ExpressionLanguage)
            .Attribute("typeLanguage", definitions.TypeLanguage)
            .Attribute("exporter", definitions.Exporter)
            .Attribute("exporterVersion", definitions.ExporterVersion);
        root.NamespaceDeclarations = definitions.NamespaceDeclarations
            ?? throw new DmnProjectionException("Namespace declarations cannot be null.", definitions.Handle);

        var preserved = Items(document.PreservedElements, definitions.Handle).ToArray();
        return root
            .Group("extension", preserved.Where(item => IsRootOpaque(item, "extension")).Select(Opaque))
            .Group("imports", Items(document.Imports, definitions.Handle).Select(Import))
            .Group("items", preserved.Where(item => IsRootOpaque(item, "items")).Select(Opaque))
            .Group("drg", Items(document.DrgElements, definitions.Handle).Select(Drg))
            .Group("artifacts", Items(document.Artifacts, definitions.Handle).Select(Artifact))
            .Group("preservedArtifacts", preserved.Where(item => IsRootOpaque(item, "preservedArtifacts")).Select(Opaque))
            .Group("collections", preserved.Where(item => IsRootOpaque(item, "collections")).Select(Opaque))
            .Group("businessContext", preserved.Where(item => IsRootOpaque(item, "businessContext")).Select(Opaque))
            .Group("other", preserved.Where(item => IsRootOpaque(item, "other")).Select(Opaque))
            .Group("dmndi", Optional(document.DiagramInterchange, Interchange));
    }

    private static bool IsRootOpaque(DmnOpaqueElement element, string group)
    {
        var actual = element.NamespaceUri == DmnNamespaces.Model ? element.LocalName switch
        {
            "extensionElements" => "extension",
            "itemDefinition" => "items",
            "group" => "preservedArtifacts",
            "elementCollection" => "collections",
            "performanceIndicator" or "organizationUnit" => "businessContext",
            _ => "other",
        } : "other";
        return actual == group;
    }

    private static DmnXmlNode Import(DmnImport item) => Named(item, Model + "import")
        .Attribute("namespace", item.Namespace)
        .Attribute("locationURI", item.LocationUri)
        .Attribute("importType", item.ImportType);

    private static DmnXmlNode Drg(DmnDrgElement item) => item switch
    {
        DmnDecision decision => Decision(decision),
        DmnInputData input => WithRequirements(Named(input, Model + "inputData")
            .Group("variable", Optional(input.Variable, InformationItem)), input),
        DmnBusinessKnowledgeModel knowledge => WithRequirements(Named(knowledge, Model + "businessKnowledgeModel")
            .Group("variable", Optional(knowledge.Variable, InformationItem))
            .Group("encapsulatedLogic", Optional(knowledge.EncapsulatedLogic, Opaque)), knowledge),
        DmnKnowledgeSource source => KnowledgeSource(source),
        DmnDecisionService service => DecisionService(service),
        _ => throw new DmnProjectionException("An unknown DRG model type cannot be exported.", item.Handle),
    };

    private static DmnXmlNode Decision(DmnDecision item) => WithRequirements(Named(item, Model + "decision")
        .Group("question", Scalar(item, Model + "question", item.Question))
        .Group("allowedAnswers", Scalar(item, Model + "allowedAnswers", item.AllowedAnswers))
        .Group("variable", Optional(item.Variable, InformationItem)), item)
        .Group("logic", Optional(item.Logic, Expression));

    private static DmnXmlNode KnowledgeSource(DmnKnowledgeSource item) => WithRequirements(
        Named(item, Model + "knowledgeSource").Attribute("locationURI", item.LocationUri), item)
        .Group("type", Scalar(item, Model + "type", item.Type))
        .Group("owner", Optional(item.Owner, reference => Reference(reference, Model + "owner")));

    private static DmnXmlNode DecisionService(DmnDecisionService item) => WithRequirements(
        Named(item, Model + "decisionService")
            .Group("variable", Optional(item.Variable, InformationItem)), item)
        .Group("outputDecision", Items(item.OutputDecisions, item.Handle).Select(reference => Reference(reference, Model + "outputDecision")))
        .Group("encapsulatedDecision", Items(item.EncapsulatedDecisions, item.Handle).Select(reference => Reference(reference, Model + "encapsulatedDecision")))
        .Group("inputDecision", Items(item.InputDecisions, item.Handle).Select(reference => Reference(reference, Model + "inputDecision")))
        .Group("inputData", Items(item.InputData, item.Handle).Select(reference => Reference(reference, Model + "inputData")));

    private static DmnXmlNode WithRequirements(DmnXmlNode node, DmnDrgElement item)
    {
        var requirements = Items(item.Requirements, item.Handle).ToArray();
        if (requirements.Any(requirement => !Enum.IsDefined(requirement.Kind)))
        {
            throw new DmnProjectionException("Unknown requirement kind.", item.Handle);
        }

        return node
            .Group("informationRequirements", requirements.Where(requirement => requirement.Kind == DmnRequirementKind.Information).Select(Requirement))
            .Group("knowledgeRequirements", requirements.Where(requirement => requirement.Kind == DmnRequirementKind.Knowledge).Select(Requirement))
            .Group("authorityRequirements", requirements.Where(requirement => requirement.Kind == DmnRequirementKind.Authority).Select(Requirement));
    }

    private static DmnXmlNode Requirement(DmnRequirement item)
    {
        if (item.Source is null && item.SourceKind != DmnRequirementSourceKind.Decision)
        {
            throw new DmnProjectionException("A requirement source kind cannot be persisted without a source reference.", item.Handle);
        }

        var name = item.Kind switch
        {
            DmnRequirementKind.Information => "informationRequirement",
            DmnRequirementKind.Knowledge => "knowledgeRequirement",
            DmnRequirementKind.Authority => "authorityRequirement",
            _ => throw new DmnProjectionException("Unknown requirement kind.", item.Handle),
        };
        var referenceName = item.SourceKind switch
        {
            DmnRequirementSourceKind.Decision => "requiredDecision",
            DmnRequirementSourceKind.Input => "requiredInput",
            DmnRequirementSourceKind.Knowledge => "requiredKnowledge",
            DmnRequirementSourceKind.Authority => "requiredAuthority",
            _ => throw new DmnProjectionException("Unknown requirement source kind.", item.Handle),
        };
        return Element(item, Model + name)
            .Group("source", Optional(item.Source, reference => Reference(reference, Model + referenceName)));
    }

    private static DmnXmlNode Artifact(DmnArtifact item) => item switch
    {
        DmnAssociation association => Element(association, Model + "association")
            .Attribute("associationDirection", association.AssociationDirection)
            .Group("source", Optional(association.Source, reference => Reference(reference, Model + "sourceRef")))
            .Group("target", Optional(association.Target, reference => Reference(reference, Model + "targetRef"))),
        DmnTextAnnotation annotation => Element(annotation, Model + "textAnnotation")
            .Attribute("textFormat", annotation.TextFormat)
            .Group("text", Scalar(annotation, Model + "text", annotation.Text)),
        _ => throw new DmnProjectionException("An unknown artifact model type cannot be exported.", item.Handle),
    };

    private static DmnXmlNode InformationItem(DmnInformationItem item) =>
        Named(item, Model + "variable").Attribute("typeRef", item.TypeRef);

    private static DmnXmlNode Reference(DmnElementReference reference, XName name) =>
        Node(reference, name).Attribute("href", reference.Href);

    private static DmnXmlNode Opaque(DmnOpaqueElement item)
    {
        ValidateSourceHandle(item);
        return new DmnXmlNode(item.Handle.ToString(), XName.Get(item.LocalName, item.NamespaceUri), item.Handle)
        {
            Opaque = item,
            SourceIdentity = item.SourceIdentity,
        };
    }

    private static DmnXmlNode Named(DmnNamedElement item, XName name) => Element(item, name).Attribute("name", item.Name);

    private static DmnXmlNode Element(DmnElement item, XName name) =>
        Node(item, name)
            .Attribute("id", item.Id)
            .Attribute("label", item.Label)
            .Group("description", Scalar(item, Model + "description", item.Description));

    private static DmnXmlNode Node(DmnNode item, XName name)
    {
        if (item.Handle.Value == Guid.Empty) throw new DmnProjectionException("A transient handle cannot be empty.", item.Handle);
        ValidateSourceHandle(item);
        return new DmnXmlNode(item.Handle.ToString(), name, item.Handle) { SourceIdentity = item.SourceIdentity };
    }

    private static void ValidateSourceHandle(DmnNode item)
    {
        if (item.SourceIdentity is not null && item.SourceHandle != item.Handle)
        {
            throw new DmnProjectionException("A source-backed element cannot be copied or assigned a different transient handle.", item.Handle);
        }
    }

    private static IEnumerable<DmnXmlNode> Scalar(DmnNode owner, XName name, string? value)
    {
        if (value is not null)
        {
            yield return new DmnXmlNode(DmnReadContext.ScalarKey(owner.Handle, name), name, owner.Handle)
            {
                IsText = true,
                Text = value,
                SourceIdentity = owner.SourceIdentity,
            };
        }
    }

    private static IEnumerable<DmnXmlNode> Optional<T>(T? value, Func<T, DmnXmlNode> convert) where T : class =>
        value is null ? [] : [convert(value)];

    private static ImmutableArray<T> Items<T>(ImmutableArray<T> items, DmnElementHandle handle)
    {
        if (items.IsDefault) throw new DmnProjectionException("An immutable collection was left uninitialized.", handle);
        if (items.Any(static item => item is null)) throw new DmnProjectionException("A model collection contains null.", handle);
        return items;
    }

    private static string? Number(double? value, DmnElementHandle handle)
    {
        if (value is null) return null;
        if (!double.IsFinite(value.Value)) throw new DmnProjectionException("Non-finite diagram coordinates cannot be exported.", handle);
        return XmlConvert.ToString(value.Value);
    }

    private static string? Boolean(bool? value) => value is null ? null : XmlConvert.ToString(value.Value);
}
