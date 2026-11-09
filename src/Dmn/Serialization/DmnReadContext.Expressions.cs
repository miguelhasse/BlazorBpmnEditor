using System.Collections.Immutable;
using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal sealed partial class DmnReadContext
{
    private static bool IsExpression(XElement element) =>
        element.Name.Namespace == Model
        && element.Name.LocalName is "literalExpression" or "decisionTable" or "context" or "invocation"
            or "functionDefinition" or "relation" or "list" or "conditional" or "filter"
            or "for" or "every" or "some" or "expression";

    private DmnExpression ReadExpression(XElement element) => element.Name.LocalName switch
    {
        "literalExpression" => ReadLiteral(element),
        "decisionTable" => ReadTable(element),
        _ => ReadOpaqueExpression(element),
    };

    private DmnOpaqueExpression ReadOpaqueExpression(XElement element)
    {
        var location = locations[element];
        var result = ReadElement(element, new DmnOpaqueExpression
        {
            TypeRef = Attribute(element, "typeRef"),
            NamespaceUri = element.Name.NamespaceName,
            LocalName = element.Name.LocalName,
            SourceXml = xml[location.Start..location.End],
        });
        _diagnostics.Add(new DmnInterchangeDiagnostic(
            "DMN_IMPORT_READONLY_LOGIC", DmnDiagnosticSeverity.Info,
            $"The {element.Name.LocalName} expression is preserved read-only.", result.Handle));
        return result;
    }

    private DmnLiteralExpression ReadLiteral(XElement element)
    {
        var result = ReadElement(element, new DmnLiteralExpression
        {
            TypeRef = Attribute(element, "typeRef"),
            ExpressionLanguage = Attribute(element, "expressionLanguage"),
        });
        var imported = element.Element(Model + "importedValues");
        if (imported is not null)
        {
            _diagnostics.Add(new DmnInterchangeDiagnostic(
                "DMN_IMPORT_READONLY_IMPORTED_VALUES", DmnDiagnosticSeverity.Info,
                "The imported-values alternative is preserved read-only, not treated as an empty text expression.",
                result.Handle));
        }

        return result with
        {
            Text = ReadText(element, result, Model + "text"),
            ImportedValues = imported is null ? null : ReadOpaque(imported),
        };
    }

    private DmnUnaryTests ReadUnaryTests(XElement element)
    {
        var result = ReadElement(element, new DmnUnaryTests
        {
            TypeRef = Attribute(element, "typeRef"),
            ExpressionLanguage = Attribute(element, "expressionLanguage"),
        });
        return result with { Text = ReadText(element, result, Model + "text") };
    }

    private DmnDecisionTable ReadTable(XElement element) => ReadElement(element, new DmnDecisionTable
    {
        TypeRef = Attribute(element, "typeRef"),
        HitPolicy = Attribute(element, "hitPolicy"),
        Aggregation = Attribute(element, "aggregation"),
        PreferredOrientation = Attribute(element, "preferredOrientation"),
        OutputLabel = Attribute(element, "outputLabel"),
        Inputs = element.Elements(Model + "input").Select(ReadInputClause).ToImmutableArray(),
        Outputs = element.Elements(Model + "output").Select(ReadOutputClause).ToImmutableArray(),
        Annotations = element.Elements(Model + "annotation").Select(ReadAnnotationClause).ToImmutableArray(),
        Rules = element.Elements(Model + "rule").Select(ReadRule).ToImmutableArray(),
    });

    private DmnInputClause ReadInputClause(XElement element) => ReadElement(element, new DmnInputClause
    {
        InputExpression = ReadOptional(element.Element(Model + "inputExpression"), ReadLiteral),
        InputValues = ReadOptional(element.Element(Model + "inputValues"), ReadUnaryTests),
    });

    private DmnOutputClause ReadOutputClause(XElement element) => ReadElement(element, new DmnOutputClause
    {
        Name = Attribute(element, "name"),
        TypeRef = Attribute(element, "typeRef"),
        OutputValues = ReadOptional(element.Element(Model + "outputValues"), ReadUnaryTests),
        DefaultOutputEntry = ReadOptional(element.Element(Model + "defaultOutputEntry"), ReadLiteral),
    });

    private DmnAnnotationClause ReadAnnotationClause(XElement element) =>
        Track(element, new DmnAnnotationClause { Name = Attribute(element, "name") });

    private DmnDecisionRule ReadRule(XElement element) => ReadElement(element, new DmnDecisionRule
    {
        InputEntries = element.Elements(Model + "inputEntry").Select(ReadUnaryTests).ToImmutableArray(),
        OutputEntries = element.Elements(Model + "outputEntry").Select(ReadLiteral).ToImmutableArray(),
        AnnotationEntries = element.Elements(Model + "annotationEntry").Select(ReadRuleAnnotation).ToImmutableArray(),
    });

    private DmnRuleAnnotation ReadRuleAnnotation(XElement element)
    {
        var result = Track(element, new DmnRuleAnnotation());
        return result with { Text = ReadText(element, result, Model + "text") };
    }
}
