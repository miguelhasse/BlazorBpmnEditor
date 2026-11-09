using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal sealed class DmnGraphCloneSupport(
    IReadOnlyDictionary<string, string> identifiers,
    string modelNamespace,
    double offsetX = 0,
    double offsetY = 0,
    Func<string, DmnQualifiedName?>? createReference = null)
{
    internal DmnNode Clone(DmnNode node)
    {
        DmnNode clone = node switch
        {
            DmnDecision decision => decision with { Variable = Copy(decision.Variable), Logic = Copy(decision.Logic) },
            DmnInputData input => input with { Variable = Copy(input.Variable) },
            DmnBusinessKnowledgeModel { EncapsulatedLogic: null } knowledge => knowledge with { Variable = Copy(knowledge.Variable) },
            DmnKnowledgeSource source => source with { Owner = Copy(source.Owner) },
            DmnDecisionService service => service with
            {
                Variable = Copy(service.Variable),
                OutputDecisions = CopyAll(service.OutputDecisions),
                EncapsulatedDecisions = CopyAll(service.EncapsulatedDecisions),
                InputDecisions = CopyAll(service.InputDecisions),
                InputData = CopyAll(service.InputData),
            },
            DmnRequirement requirement => requirement with { Source = Copy(requirement.Source) },
            DmnAssociation association => association with { Source = Copy(association.Source), Target = Copy(association.Target) },
            DmnElementReference reference => reference with { Href = Reference(reference.Href) },
            DmnDecisionTable table => table with
            {
                Inputs = CopyAll(table.Inputs),
                Outputs = CopyAll(table.Outputs),
                Annotations = CopyAll(table.Annotations),
                Rules = CopyAll(table.Rules),
            },
            DmnInputClause input => input with { InputExpression = Copy(input.InputExpression), InputValues = Copy(input.InputValues) },
            DmnOutputClause output => output with { OutputValues = Copy(output.OutputValues), DefaultOutputEntry = Copy(output.DefaultOutputEntry) },
            DmnDecisionRule rule => rule with
            {
                InputEntries = CopyAll(rule.InputEntries),
                OutputEntries = CopyAll(rule.OutputEntries),
                AnnotationEntries = CopyAll(rule.AnnotationEntries),
            },
            DmnLiteralExpression { ImportedValues: null } literal => literal,
            DmnUnaryTests tests => tests,
            DmnInformationItem item => item,
            DmnAnnotationClause annotation => annotation,
            DmnRuleAnnotation annotation => annotation,
            DmnTextAnnotation annotation => annotation,
            DmnShape shape => shape with
            {
                Bounds = Copy(shape.Bounds),
                DividerLine = Copy(shape.DividerLine),
                DmnElementRef = Reference(shape.DmnElementRef),
                Label = Copy(shape.Label),
            },
            DmnEdge edge => edge with
            {
                DmnElementRef = Reference(edge.DmnElementRef),
                SourceElement = Reference(edge.SourceElement),
                TargetElement = Reference(edge.TargetElement),
                Waypoints = CopyAll(edge.Waypoints),
                Label = Copy(edge.Label),
            },
            DmnDiagramLabel label => label with { Id = Identifier(label.Id), Bounds = Copy(label.Bounds) },
            DmnDividerLine divider => divider with { Id = Identifier(divider.Id), Waypoints = CopyAll(divider.Waypoints) },
            DmnBounds bounds => bounds with { X = bounds.X + offsetX, Y = bounds.Y + offsetY },
            DmnPoint point => point with { X = point.X + offsetX, Y = point.Y + offsetY },
            _ => throw new InvalidOperationException("The graph contains unsupported or opaque content."),
        };
        if (clone is DmnDrgElement drg && node is DmnDrgElement original)
        {
            clone = drg with { Requirements = CopyAll(original.Requirements) };
        }

        clone = clone switch
        {
            DmnElement element => element with { Id = Identifier(element.Id) },
            DmnDiagramElement depiction => depiction with { Id = Identifier(depiction.Id) },
            _ => clone,
        };
        return clone with { Handle = DmnElementHandle.Create(), SourceIdentity = null, SourceHandle = null };
    }

    private T? Copy<T>(T? node) where T : DmnNode => node is null ? null : (T)Clone(node);

    private ImmutableArray<T> CopyAll<T>(ImmutableArray<T> nodes) where T : DmnNode =>
        nodes.Select(node => (T)Clone(node)).ToImmutableArray();

    private string? Identifier(string? id) => id is null ? null : identifiers[id];

    private string? Reference(string? href)
    {
        if (href is null) return null;
        if (href.Length < 2 || href[0] != '#' || !identifiers.TryGetValue(Uri.UnescapeDataString(href[1..]), out var id))
        {
            throw new InvalidOperationException("The graph contains a reference outside the selection.");
        }

        return $"#{id}";
    }

    private DmnQualifiedName? Reference(DmnQualifiedName? reference)
    {
        if (reference is null) return null;
        if (reference.NamespaceUri != modelNamespace || !identifiers.TryGetValue(reference.LocalName, out var id))
        {
            throw new InvalidOperationException("The graph contains a diagram reference outside the selection.");
        }

        if (createReference is not null)
        {
            return createReference(id) ?? throw new InvalidOperationException("The destination diagram cannot reference the copied element.");
        }

        var lexical = reference.LexicalValue.Trim();
        var colon = lexical.IndexOf(':');
        return new DmnQualifiedName(colon < 0 ? id : $"{lexical[..colon]}:{id}", modelNamespace);
    }
}
