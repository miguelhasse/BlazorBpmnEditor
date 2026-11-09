using System.Collections.Immutable;
using System.Xml;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed partial class DmnReadContext(string xml, IReadOnlyDictionary<XElement, DmnSourceElement> locations)
{
    private static readonly XNamespace Model = DmnNamespaces.Model;
    private static readonly XNamespace Diagram = DmnNamespaces.Diagram;
    private static readonly XNamespace DiagramInterchange = DmnNamespaces.DiagramInterchange;
    private static readonly XNamespace DiagramCommon = DmnNamespaces.DiagramCommon;
    private readonly object _sourceIdentity = new();
    private readonly Dictionary<string, DmnSourceElement> _elements = new(StringComparer.Ordinal);
    private readonly List<DmnInterchangeDiagnostic> _diagnostics = [];

    internal IReadOnlyDictionary<string, DmnSourceElement> Elements => _elements;

    internal IReadOnlyList<DmnInterchangeDiagnostic> Diagnostics => _diagnostics;

    internal object SourceIdentity => _sourceIdentity;

    internal DmnDocument Read(XElement root)
    {
        var definitions = ReadNamed(root, new DmnDefinitions
        {
            Namespace = Attribute(root, "namespace"),
            ExpressionLanguage = Attribute(root, "expressionLanguage"),
            TypeLanguage = Attribute(root, "typeLanguage"),
            Exporter = Attribute(root, "exporter"),
            ExporterVersion = Attribute(root, "exporterVersion"),
            NamespaceDeclarations = root.Attributes()
                .Where(static attribute => attribute.IsNamespaceDeclaration)
                .ToImmutableDictionary(
                    static attribute => attribute.Name.LocalName == "xmlns" ? string.Empty : attribute.Name.LocalName,
                    static attribute => attribute.Value,
                    StringComparer.Ordinal),
        });

        var imports = root.Elements(Model + "import").Select(ReadImport).ToImmutableArray();
        var graph = root.Elements().Select(ReadDrgElement).Where(static item => item is not null).Cast<DmnDrgElement>().ToImmutableArray();
        var artifacts = root.Elements().Select(ReadArtifact).Where(static item => item is not null).Cast<DmnArtifact>().ToImmutableArray();
        var interchangeElement = root.Element(Diagram + "DMNDI");
        var interchange = interchangeElement is null ? null : ReadInterchange(interchangeElement);
        var handled = new HashSet<XElement>(
            _elements.Values.Select(static element => element.Element),
            ReferenceEqualityComparer.Instance);
        var preserved = root.Elements().Where(element => !handled.Contains(element)).Select(ReadOpaque).ToImmutableArray();

        foreach (var group in preserved.Where(static item => item.NamespaceUri == DmnNamespaces.Model && item.LocalName == "group"))
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_GROUP_UNSUPPORTED", DmnDiagnosticSeverity.Warning,
                "DMN groups are not supported; the group is preserved unchanged on export but cannot be edited, and its diagram shape is shown as unknown content.",
                group.Handle));
        }

        foreach (var import in imports)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_UNRESOLVED", DmnDiagnosticSeverity.Info,
                "Import resolution is host-provided; the location was not accessed.", import.Handle));
        }

        if (interchange is null || interchange.Diagrams.IsEmpty)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_NO_LAYOUT", DmnDiagnosticSeverity.Info,
                "No DMNDI diagram is present; no layout was generated."));
        }

        return new DmnDocument
        {
            Definitions = definitions,
            Imports = imports,
            DrgElements = graph,
            Artifacts = artifacts,
            PreservedElements = preserved,
            DiagramInterchange = interchange,
        };
    }

    private DmnImport ReadImport(XElement element) => ReadNamed(element, new DmnImport
    {
        Namespace = Attribute(element, "namespace"),
        LocationUri = Attribute(element, "locationURI"),
        ImportType = Attribute(element, "importType"),
    });

    private DmnDrgElement? ReadDrgElement(XElement element)
    {
        if (element.Name.Namespace != Model) return null;
        return element.Name.LocalName switch
        {
            "decision" => ReadDecision(element),
            "inputData" => ReadInput(element),
            "businessKnowledgeModel" => ReadBusinessKnowledgeModel(element),
            "knowledgeSource" => ReadKnowledgeSource(element),
            "decisionService" => ReadDecisionService(element),
            _ => null,
        };
    }

    private DmnDecision ReadDecision(XElement element)
    {
        var result = ReadNamed(element, new DmnDecision());
        var expression = element.Elements().FirstOrDefault(IsExpression)
            ?? element.Elements().FirstOrDefault(IsUnknownDecisionContent);
        return result with
        {
            Question = ReadText(element, result, Model + "question"),
            AllowedAnswers = ReadText(element, result, Model + "allowedAnswers"),
            Variable = ReadOptional(element.Element(Model + "variable"), ReadInformationItem),
            Requirements = ReadRequirements(element),
            Logic = expression is null ? null : IsExpression(expression) ? ReadExpression(expression) : ReadOpaqueExpression(expression),
        };
    }

    private DmnInputData ReadInput(XElement element)
    {
        var result = ReadNamed(element, new DmnInputData());
        return result with
        {
            Variable = ReadOptional(element.Element(Model + "variable"), ReadInformationItem),
            Requirements = ReadRequirements(element),
        };
    }

    private static bool IsUnknownDecisionContent(XElement child)
    {
        if (child.Name.Namespace != Model) return true;
        return child.Name.LocalName is not ("description" or "extensionElements" or "question" or "allowedAnswers"
            or "variable" or "informationRequirement" or "knowledgeRequirement" or "authorityRequirement"
            or "supportedObjective" or "impactedPerformanceIndicator" or "decisionMaker" or "decisionOwner"
            or "usingProcess" or "usingTask");
    }

    private DmnBusinessKnowledgeModel ReadBusinessKnowledgeModel(XElement element)
    {
        var result = ReadNamed(element, new DmnBusinessKnowledgeModel());
        var logic = element.Element(Model + "encapsulatedLogic");
        if (logic is not null)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_READONLY_LOGIC", DmnDiagnosticSeverity.Info,
                "Encapsulated business-knowledge logic is preserved read-only.", result.Handle));
        }

        return result with
        {
            Variable = ReadOptional(element.Element(Model + "variable"), ReadInformationItem),
            Requirements = ReadRequirements(element),
            EncapsulatedLogic = logic is null ? null : ReadOpaque(logic),
        };
    }

    private DmnKnowledgeSource ReadKnowledgeSource(XElement element)
    {
        var result = ReadNamed(element, new DmnKnowledgeSource { LocationUri = Attribute(element, "locationURI") });
        return result with
        {
            Type = ReadText(element, result, Model + "type"),
            Owner = ReadOptional(element.Element(Model + "owner"), ReadReference),
            Requirements = ReadRequirements(element),
        };
    }

    private DmnDecisionService ReadDecisionService(XElement element)
    {
        var result = ReadNamed(element, new DmnDecisionService());
        return result with
        {
            Variable = ReadOptional(element.Element(Model + "variable"), ReadInformationItem),
            Requirements = ReadRequirements(element),
            OutputDecisions = ReadReferences(element, "outputDecision"),
            EncapsulatedDecisions = ReadReferences(element, "encapsulatedDecision"),
            InputDecisions = ReadReferences(element, "inputDecision"),
            InputData = ReadReferences(element, "inputData"),
        };
    }

    private ImmutableArray<DmnRequirement> ReadRequirements(XElement element) =>
        element.Elements()
            .Where(child => child.Name == Model + "informationRequirement"
                || child.Name == Model + "knowledgeRequirement"
                || child.Name == Model + "authorityRequirement")
            .Select(ReadRequirement)
            .ToImmutableArray();

    private DmnRequirement ReadRequirement(XElement element)
    {
        var kind = element.Name.LocalName switch
        {
            "knowledgeRequirement" => DmnRequirementKind.Knowledge,
            "authorityRequirement" => DmnRequirementKind.Authority,
            _ => DmnRequirementKind.Information,
        };
        var target = element.Elements().FirstOrDefault(child => child.Name == Model + "requiredDecision"
            || child.Name == Model + "requiredInput"
            || child.Name == Model + "requiredKnowledge"
            || child.Name == Model + "requiredAuthority");
        var sourceKind = target?.Name.LocalName switch
        {
            "requiredInput" => DmnRequirementSourceKind.Input,
            "requiredKnowledge" => DmnRequirementSourceKind.Knowledge,
            "requiredAuthority" => DmnRequirementSourceKind.Authority,
            _ => DmnRequirementSourceKind.Decision,
        };
        return ReadElement(element, new DmnRequirement
        {
            Kind = kind,
            SourceKind = sourceKind,
            Source = ReadOptional(target, ReadReference),
        });
    }

    private DmnArtifact? ReadArtifact(XElement element)
    {
        if (element.Name.Namespace != Model) return null;
        return element.Name.LocalName switch
        {
            "association" => ReadElement(element, new DmnAssociation
            {
                AssociationDirection = Attribute(element, "associationDirection"),
                Source = ReadOptional(element.Element(Model + "sourceRef"), ReadReference),
                Target = ReadOptional(element.Element(Model + "targetRef"), ReadReference),
            }),
            "textAnnotation" => ReadTextAnnotation(element),
            _ => null,
        };
    }

    private DmnTextAnnotation ReadTextAnnotation(XElement element)
    {
        var result = ReadElement(element, new DmnTextAnnotation { TextFormat = Attribute(element, "textFormat") });
        return result with { Text = ReadText(element, result, Model + "text") };
    }

    private DmnInformationItem ReadInformationItem(XElement element) =>
        ReadNamed(element, new DmnInformationItem { TypeRef = Attribute(element, "typeRef") });

    private DmnElementReference ReadReference(XElement element) =>
        Track(element, new DmnElementReference { Href = Attribute(element, "href") });

    private ImmutableArray<DmnElementReference> ReadReferences(XElement parent, string name) =>
        parent.Elements(Model + name).Select(ReadReference).ToImmutableArray();

    private DmnOpaqueElement ReadOpaque(XElement element)
    {
        var location = locations[element];
        return Track(element, new DmnOpaqueElement
        {
            NamespaceUri = element.Name.NamespaceName,
            LocalName = element.Name.LocalName,
            SourceXml = xml[location.Start..location.End],
        });
    }

    private T ReadNamed<T>(XElement element, T value) where T : DmnNamedElement =>
        ReadElement(element, value with { Name = Attribute(element, "name") });

    private T ReadElement<T>(XElement element, T value) where T : DmnElement
    {
        var result = value with
        {
            Id = Attribute(element, "id"),
            Label = Attribute(element, "label"),
            Description = ReadText(element, value, Model + "description"),
        };
        return Track(element, result);
    }

    private T Track<T>(XElement element, T value) where T : DmnNode
    {
        _elements.Add(value.Handle.ToString(), locations[element]);
        return value with { SourceIdentity = _sourceIdentity, SourceHandle = value.Handle };
    }

    private string? ReadText(XElement parent, DmnNode owner, XName name)
    {
        var element = parent.Element(name);
        if (element is null) return null;
        _elements.Add(ScalarKey(owner.Handle, name), locations[element]);
        return element.Value;
    }

    internal static string ScalarKey(DmnElementHandle handle, XName name) => $"{handle}/{name}";

    private static string? Attribute(XElement element, string name) => (string?)element.Attribute(name);

    private static T? ReadOptional<T>(XElement? element, Func<XElement, T> read) where T : class =>
        element is null ? null : read(element);
}
