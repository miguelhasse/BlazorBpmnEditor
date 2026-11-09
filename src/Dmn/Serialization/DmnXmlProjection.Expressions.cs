using System.Xml.Linq;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Serialization;

internal static partial class DmnXmlProjection
{
    private static DmnXmlNode Expression(DmnExpression item) => item switch
    {
        DmnLiteralExpression literal => Literal(literal, Model + "literalExpression"),
        DmnDecisionTable table => Table(table),
        DmnOpaqueExpression opaque => OpaqueExpression(opaque),
        _ => throw new DmnProjectionException("An unknown expression model type cannot be exported.", item.Handle),
    };

    private static DmnXmlNode OpaqueExpression(DmnOpaqueExpression item)
    {
        ValidateSourceHandle(item);
        return new DmnXmlNode(item.Handle.ToString(), XName.Get(item.LocalName, item.NamespaceUri), item.Handle)
        {
            Opaque = item,
            SourceIdentity = item.SourceIdentity,
        };
    }

    private static DmnXmlNode Literal(DmnLiteralExpression item, XName name) =>
        Element(item, name)
            .Attribute("typeRef", item.TypeRef)
            .Attribute("expressionLanguage", item.ExpressionLanguage)
            .Group("text", Scalar(item, Model + "text", item.Text))
            .Group("importedValues", Optional(item.ImportedValues, Opaque));

    private static DmnXmlNode UnaryTests(DmnUnaryTests item, XName name) =>
        Element(item, name)
            .Attribute("typeRef", item.TypeRef)
            .Attribute("expressionLanguage", item.ExpressionLanguage)
            .Group("text", Scalar(item, Model + "text", item.Text));

    private static DmnXmlNode Table(DmnDecisionTable item) =>
        Element(item, Model + "decisionTable")
            .Attribute("typeRef", item.TypeRef)
            .Attribute("hitPolicy", item.HitPolicy)
            .Attribute("aggregation", item.Aggregation)
            .Attribute("preferredOrientation", item.PreferredOrientation)
            .Attribute("outputLabel", item.OutputLabel)
            .Group("inputs", Items(item.Inputs, item.Handle).Select(InputClause))
            .Group("outputs", Items(item.Outputs, item.Handle).Select(OutputClause))
            .Group("annotations", Items(item.Annotations, item.Handle).Select(AnnotationClause))
            .Group("rules", Items(item.Rules, item.Handle).Select(Rule));

    private static DmnXmlNode InputClause(DmnInputClause item) =>
        Element(item, Model + "input")
            .Group("inputExpression", Optional(item.InputExpression, expression => Literal(expression, Model + "inputExpression")))
            .Group("inputValues", Optional(item.InputValues, tests => UnaryTests(tests, Model + "inputValues")));

    private static DmnXmlNode OutputClause(DmnOutputClause item) =>
        Element(item, Model + "output")
            .Attribute("name", item.Name)
            .Attribute("typeRef", item.TypeRef)
            .Group("outputValues", Optional(item.OutputValues, tests => UnaryTests(tests, Model + "outputValues")))
            .Group("defaultOutputEntry", Optional(item.DefaultOutputEntry, expression => Literal(expression, Model + "defaultOutputEntry")));

    private static DmnXmlNode AnnotationClause(DmnAnnotationClause item) =>
        Node(item, Model + "annotation").Attribute("name", item.Name);

    private static DmnXmlNode Rule(DmnDecisionRule item) =>
        Element(item, Model + "rule")
            .Group("inputEntries", Items(item.InputEntries, item.Handle).Select(tests => UnaryTests(tests, Model + "inputEntry")))
            .Group("outputEntries", Items(item.OutputEntries, item.Handle).Select(expression => Literal(expression, Model + "outputEntry")))
            .Group("annotationEntries", Items(item.AnnotationEntries, item.Handle).Select(RuleAnnotation));

    private static DmnXmlNode RuleAnnotation(DmnRuleAnnotation item) =>
        Node(item, Model + "annotationEntry").Group("text", Scalar(item, Model + "text", item.Text));
}
