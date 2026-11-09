using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Microsoft.AspNetCore.Components;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>
/// Shared selected-element semantic fields and guarded edits, without an element outline.
/// A UI kit supplies the markup.
/// </summary>
/// <remarks>
/// Every field is a <see cref="DmnPropertyField"/> whose command is applied through the
/// <see cref="DmnEditorContext"/> against the session state the draft began from, so a draft that
/// outlives an edit, undo or reset is refused rather than written to the wrong element. An id is
/// assigned explicitly; Core refuses invalid, duplicate or reference-changing ids and never renames an
/// existing one.
/// </remarks>
public abstract class DmnPropertyFormBase : DmnEditorComponentBase
{
    private static readonly string[] AssociationDirections = ["None", "One", "Both"];

    /// <summary>Notifies the host immediately before a form edit executes.</summary>
    [Parameter]
    public EventCallback EditStarted { get; set; }

    /// <summary>Accessible name of the form or panel; a localized default when not set.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Receives outcomes of edits made by this form after the editor has reported them.</summary>
    [Parameter]
    public EventCallback<DmnEditResult> EditCompleted { get; set; }

    /// <summary>Extra content appended after the built-in properties.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The accessible name in force.</summary>
    protected string EffectiveAriaLabel => string.IsNullOrWhiteSpace(AriaLabel) ? Text("Properties.Label") : AriaLabel;

    /// <summary>The current document.</summary>
    protected DmnDocument Document => State.Document;

    /// <summary>The selected element, or null when the document itself is selected.</summary>
    protected DmnElement? Selected => Context.SelectedElement;

    /// <summary>The selected decision, when the selection is one.</summary>
    protected DmnDecision? SelectedDecision => Selected as DmnDecision;

    /// <summary>The heading of the selection.</summary>
    protected string Heading => Selected is { } element ? ElementName(element) : Text("Properties.Document");

    /// <summary>The editable and read-only properties of the selection.</summary>
    protected IReadOnlyList<DmnPropertyField> Fields =>
        (Selected is { } element ? ElementFields(element) : DefinitionFields()).ToArray();

    /// <summary>
    /// Preserved source the editor cannot change, such as a model's encapsulated logic or the
    /// document's unsupported top-level content.
    /// </summary>
    protected string? PreservedSource => Selected switch
    {
        DmnBusinessKnowledgeModel { EncapsulatedLogic: { } logic } => logic.SourceXml,
        null when !Document.PreservedElements.IsDefaultOrEmpty =>
            string.Join(Environment.NewLine, Document.PreservedElements.Select(element => element.SourceXml)),
        _ => null,
    };

    /// <summary>Whether a decision's logic can be replaced by another kind.</summary>
    /// <param name="decision">The decision.</param>
    /// <returns>True for a decision table or editable literal expression.</returns>
    protected static bool CanReplaceLogic(DmnDecision decision)
    {
        ArgumentNullException.ThrowIfNull(decision);
        return decision.Logic is DmnDecisionTable or DmnLiteralExpression { ImportedValues: null };
    }

    /// <summary>The localized display name of an element, with its kind.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The display name.</returns>
    protected string ElementName(DmnElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var name = element switch
        {
            DmnNamedElement named => named.Name,
            DmnTextAnnotation annotation => annotation.Text,
            DmnRequirement requirement => requirement.Source?.Href,
            _ => null,
        };
        var kind = KindName(element);
        return string.IsNullOrWhiteSpace(name)
            ? element.Id is { Length: > 0 } id ? $"{kind}: {id}" : Text("Properties.Unnamed", kind)
            : $"{kind}: {name}";
    }

    /// <summary>The localized kind of an element, such as <c>Decision</c>.</summary>
    /// <param name="element">The element.</param>
    /// <returns>The localized kind.</returns>
    protected string KindName(DmnElement element) => Text(element switch
    {
        DmnDecision => "Diagram.Decision",
        DmnInputData => "Diagram.InputData",
        DmnBusinessKnowledgeModel => "Diagram.BusinessKnowledgeModel",
        DmnKnowledgeSource => "Diagram.KnowledgeSource",
        DmnDecisionService => "Diagram.DecisionService",
        DmnTextAnnotation => "Diagram.TextAnnotation",
        DmnRequirement { Kind: DmnRequirementKind.Information } => "Diagram.InformationRequirement",
        DmnRequirement { Kind: DmnRequirementKind.Knowledge } => "Diagram.KnowledgeRequirement",
        DmnRequirement => "Diagram.AuthorityRequirement",
        DmnAssociation => "Diagram.Association",
        _ => "Diagram.UnknownShape",
    });

    /// <summary>Applies a field value against the state its draft began from.</summary>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value; null removes an optional value.</param>
    /// <param name="guard">The session state the draft began from.</param>
    /// <returns>The edit outcome.</returns>
    /// <param name="isStale">Whether the field saw the editor change while the draft was open.</param>
    protected async Task<DmnEditResult> ApplyAsync(DmnPropertyField field, string? value, DmnSessionGuard? guard, bool isStale = false)
    {
        await EditStarted.InvokeAsync();
        var result = await Context.ApplyFieldAsync(field, value, guard, isStale);
        await EditCompleted.InvokeAsync(result);
        return result;
    }

    /// <summary>Records the outcome of an edit a field applied itself.</summary>
    /// <param name="result">The outcome.</param>
    /// <returns>A task that completes once a refusal has been reported.</returns>
    protected async Task ReportAsync(DmnEditResult result)
    {
        await Context.ReportAsync(result);
        await EditCompleted.InvokeAsync(result);
    }

    /// <summary>Adds logic to the selected decision and opens it.</summary>
    /// <param name="kind">The logic to add.</param>
    /// <returns>A task that completes once the logic is open.</returns>
    protected async Task AddLogicAsync(DmnDecisionLogicKind kind)
    {
        if (SelectedDecision is not { } decision) return;
        var handle = decision.Handle;
        await EditStarted.InvokeAsync();
        var result = await Context.ExecuteAsync(new DmnSetDecisionLogicCommand(handle, kind, false));
        await EditCompleted.InvokeAsync(result);
        if (result.IsSuccess) await Context.OpenLogicAsync(handle);
    }

    /// <summary>Replaces the selected decision's logic with another kind.</summary>
    /// <param name="kind">The logic to create.</param>
    /// <returns>A task that completes once the outcome has been reported.</returns>
    protected async Task ReplaceLogicAsync(DmnDecisionLogicKind kind)
    {
        if (SelectedDecision is not { } decision) return;
        await EditStarted.InvokeAsync();
        var result = await Context.ExecuteAsync(new DmnSetDecisionLogicCommand(decision.Handle, kind, true));
        await EditCompleted.InvokeAsync(result);
    }

    /// <summary>Opens the selected decision's logic in place of the DRD.</summary>
    /// <returns>A task that completes once the logic is shown.</returns>
    protected Task OpenLogicAsync() =>
        SelectedDecision is { } decision ? Context.OpenLogicAsync(decision.Handle) : Task.CompletedTask;

    private IEnumerable<DmnPropertyField> DefinitionFields()
    {
        var definitions = Document.Definitions;
        yield return Fact(definitions.Handle, "Id", Text("Properties.Id"), definitions.Id);
        yield return Fact(definitions.Handle, "Namespace", Text("Properties.Namespace"), definitions.Namespace);
        yield return DefinitionField(DmnDefinitionsProperty.Name, Text("Properties.Name"), definitions.Name);
        yield return DefinitionField(DmnDefinitionsProperty.Label, Text("Properties.LabelField"), definitions.Label);
        yield return DefinitionField(DmnDefinitionsProperty.Description, Text("Properties.Description"), definitions.Description, true);
        yield return DefinitionField(DmnDefinitionsProperty.ExpressionLanguage, Text("Properties.ExpressionLanguage"), definitions.ExpressionLanguage);
        yield return DefinitionField(DmnDefinitionsProperty.TypeLanguage, Text("Properties.TypeLanguage"), definitions.TypeLanguage);
        foreach (var item in Document.Imports)
        {
            yield return Fact(item.Handle, "Import", Text("Properties.Imports"),
                string.Join(" · ", new[] { item.Name, item.Namespace, item.ImportType, item.LocationUri }.Where(value => !string.IsNullOrEmpty(value))));
        }

        DmnPropertyField DefinitionField(DmnDefinitionsProperty property, string label, string? value, bool multiline = false) =>
            new(Key(definitions.Handle, property.ToString()), label, value,
                updated => new DmnSetDefinitionsPropertyCommand(property, updated), Multiline: multiline);
    }

    private IEnumerable<DmnPropertyField> ElementFields(DmnElement element)
    {
        yield return new DmnPropertyField(Key(element.Handle, "Id"), Text("Properties.Id"), element.Id,
            updated => new DmnDiagramAssignElementIdCommand(element.Handle, updated ?? string.Empty), CanClear: false);

        switch (element)
        {
            case DmnDecision decision:
                yield return DecisionField(DmnDecisionProperty.Name, "Properties.Name", decision.Name);
                yield return DecisionField(DmnDecisionProperty.Label, "Properties.LabelField", decision.Label);
                yield return DecisionField(DmnDecisionProperty.Description, "Properties.Description", decision.Description, true);
                yield return DecisionField(DmnDecisionProperty.Question, "Properties.Question", decision.Question, true);
                yield return DecisionField(DmnDecisionProperty.AllowedAnswers, "Properties.AllowedAnswers", decision.AllowedAnswers, true);
                yield return DecisionField(DmnDecisionProperty.VariableName, "Properties.VariableName", decision.Variable?.Name);
                yield return DecisionField(DmnDecisionProperty.VariableType, "Properties.VariableType", decision.Variable?.TypeRef);
                yield break;
            case DmnInputData input:
                yield return InputField(DmnInputDataProperty.Name, "Properties.Name", input.Name);
                yield return InputField(DmnInputDataProperty.Label, "Properties.LabelField", input.Label);
                yield return InputField(DmnInputDataProperty.Description, "Properties.Description", input.Description, true);
                yield return InputField(DmnInputDataProperty.VariableName, "Properties.VariableName", input.Variable?.Name);
                yield return InputField(DmnInputDataProperty.VariableType, "Properties.VariableType", input.Variable?.TypeRef);
                yield break;
            case DmnRequirement requirement:
                yield return Fact(element.Handle, "Kind", Text("Properties.RelationshipType"), KindName(element));
                break;
        }

        if (element is DmnBusinessKnowledgeModel or DmnKnowledgeSource or DmnDecisionService)
        {
            yield return DiagramField(DiagramElementProperty.Name, "Properties.Name", ((DmnNamedElement)element).Name, canClear: false);
        }

        if (element is DmnTextAnnotation annotation)
        {
            yield return DiagramField(DiagramElementProperty.AnnotationText, "Properties.AnnotationText", annotation.Text, true);
            yield return DiagramField(DiagramElementProperty.AnnotationFormat, "Properties.AnnotationFormat", annotation.TextFormat);
        }

        yield return DiagramField(DiagramElementProperty.Label, "Properties.LabelField", element.Label);
        yield return DiagramField(DiagramElementProperty.Description, "Properties.Description", element.Description, true);
        var variable = element switch
        {
            DmnBusinessKnowledgeModel model => model.Variable,
            DmnDecisionService service => service.Variable,
            _ => null,
        };
        if (element is DmnBusinessKnowledgeModel or DmnDecisionService)
        {
            yield return DiagramField(DiagramElementProperty.VariableName, "Properties.VariableName", variable?.Name);
            yield return DiagramField(DiagramElementProperty.VariableType, "Properties.VariableType", variable?.TypeRef);
        }

        if (element is DmnKnowledgeSource source)
        {
            yield return DiagramField(DiagramElementProperty.KnowledgeSourceType, "Properties.SourceType", source.Type);
            yield return DiagramField(DiagramElementProperty.KnowledgeSourceLocation, "Properties.SourceLocation", source.LocationUri);
            yield return Fact(element.Handle, "Owner", Text("Properties.SourceOwner"), source.Owner?.Href) with
            {
                ReadOnlyReason = Text("Properties.PreservedReference"),
            };
        }
        else if (element is DmnAssociation association)
        {
            yield return DiagramField(DiagramElementProperty.AssociationDirection, "Properties.AssociationDirection", association.AssociationDirection) with
            {
                Options = AssociationDirections
                    .Select(value => new DmnPropertyOption(value, Text($"Properties.Direction.{value}"))).ToArray(),
            };
        }

        if (element is DmnRequirement or DmnAssociation)
        {
            foreach (var field in EndpointFields(element)) yield return field;
        }

        if (element is DmnDecisionService selectedService)
        {
            foreach (var field in MembershipFields(selectedService)) yield return field;
        }

        DmnPropertyField DecisionField(DmnDecisionProperty property, string label, string? value, bool multiline = false) =>
            new(Key(element.Handle, property.ToString()), Text(label), value,
                updated => new DmnSetDecisionPropertyCommand(element.Handle, property, updated), Multiline: multiline);

        DmnPropertyField InputField(DmnInputDataProperty property, string label, string? value, bool multiline = false) =>
            new(Key(element.Handle, property.ToString()), Text(label), value,
                updated => new DmnSetInputDataPropertyCommand(element.Handle, property, updated), Multiline: multiline);

        DmnPropertyField DiagramField(DiagramElementProperty property, string label, string? value, bool multiline = false, bool canClear = true) =>
            new(Key(element.Handle, property.ToString()), Text(label), value,
                updated => new DmnDiagramSetElementPropertyCommand(element.Handle, property, updated),
                CanClear: canClear, Multiline: multiline);
    }

    private static DmnPropertyField Fact(DmnElementHandle handle, string property, string label, string? value) =>
        new(Key(handle, property), label, value, null, CanClear: false);

    private IEnumerable<DmnPropertyField> EndpointFields(DmnElement relationship)
    {
        var (source, target) = DiagramCommandSupport.RelationshipEndpoints(Document, relationship);
        var sourceReference = relationship switch
        {
            DmnRequirement requirement => requirement.Source?.Href,
            DmnAssociation association => association.Source?.Href,
            _ => null,
        };
        var targetReference = relationship is DmnAssociation item ? item.Target?.Href : target?.Id is { } id ? $"#{id}" : null;
        var diagram = Context.Projection?.DiagramHandle is { } diagramHandle
            ? Document.DiagramInterchange?.Diagrams.FirstOrDefault(item => item.Handle == diagramHandle)
            : null;
        var edges = diagram?.Elements.OfType<DmnEdge>()
            .Where(item => DiagramCommandSupport.RefersTo(item.DmnElementRef, relationship.Id, Document.Definitions.Namespace))
            .ToArray() ?? [];
        var edge = Session.Selection?.DiagramElement is { } depiction
            ? edges.FirstOrDefault(item => item.Handle == depiction)
            : edges.Length == 1 ? edges[0] : null;
        var kind = relationship switch
        {
            DmnRequirement { Kind: DmnRequirementKind.Information } => DmnRelationshipKind.InformationRequirement,
            DmnRequirement { Kind: DmnRequirementKind.Knowledge } => DmnRelationshipKind.KnowledgeRequirement,
            DmnRequirement => DmnRelationshipKind.AuthorityRequirement,
            _ => DmnRelationshipKind.Association,
        };
        yield return EndpointField(true, sourceReference);
        yield return EndpointField(false, targetReference);

        DmnPropertyField EndpointField(bool isSource, string? href)
        {
            var property = isSource ? "Source" : "Target";
            var fact = Fact(relationship.Handle, property, Text($"Properties.{property}"), href);
            if (source is null || target is null || diagram is null || edge is null)
            {
                return fact with { ReadOnlyReason = Text("Properties.EndpointUnavailable") };
            }

            if (!isSource && relationship is DmnRequirement { SourceIdentity: not null })
            {
                return fact with { ReadOnlyReason = Text("Properties.PreservedEndpoint") };
            }

            var candidates = Document.DrgElements.Cast<DmnElement>().Concat(Document.Artifacts)
                .Where(candidate => DiagramCommandSupport.IsValidId(candidate.Id)
                    && DmnRelationshipRules.Check(kind,
                        DiagramCommandSupport.EndpointKind(isSource ? candidate : source),
                        DiagramCommandSupport.EndpointKind(isSource ? target : candidate)).IsAllowed
                    && (!isSource || relationship is not DmnRequirement { Source.SourceIdentity: not null } requirement
                        || SourceKind(candidate) == requirement.SourceKind))
                .ToArray();
            return fact with
            {
                Value = (isSource ? source : target).Handle.ToString(),
                Options = candidates.Select(candidate => new DmnPropertyOption(candidate.Handle.ToString(),
                    $"{ElementName(candidate)} (#{candidate.Id})")).ToArray(),
                Command = value => new DmnDiagramReconnectCommand(diagram.Handle, edge.Handle,
                    isSource ? Resolve(value) : source.Handle, isSource ? target.Handle : Resolve(value)),
            };
        }

        DmnElementHandle Resolve(string? value) =>
            DmnEditorContext.Elements(Document).FirstOrDefault(candidate => candidate.Handle.ToString() == value)?.Handle ?? default;
    }

    private IEnumerable<DmnPropertyField> MembershipFields(DmnDecisionService service)
    {
        foreach (var kind in Enum.GetValues<DiagramServiceMembershipKind>())
        {
            var references = kind switch
            {
                DiagramServiceMembershipKind.OutputDecision => service.OutputDecisions,
                DiagramServiceMembershipKind.EncapsulatedDecision => service.EncapsulatedDecisions,
                DiagramServiceMembershipKind.InputDecision => service.InputDecisions,
                _ => service.InputData,
            };
            var label = Text($"Properties.Membership.{kind}");
            foreach (var reference in references)
            {
                if (DiagramCommandSupport.ResolveReference(Document, reference) is not { } member
                    || (kind == DiagramServiceMembershipKind.InputData ? member is not DmnInputData : member is not DmnDecision))
                {
                    yield return Fact(service.Handle, $"{kind}:{reference.Handle}", label, reference.Href) with
                    {
                        ReadOnlyReason = Text("Properties.UnresolvedMembership"),
                    };
                }
            }

            foreach (var member in Document.DrgElements.Where(item =>
                kind == DiagramServiceMembershipKind.InputData ? item is DmnInputData : item is DmnDecision))
            {
                if (!DiagramCommandSupport.IsValidId(member.Id)) continue;
                var included = references.Any(reference => DiagramCommandSupport.ReferencesId(reference, member.Id!));
                yield return new DmnPropertyField(Key(service.Handle, $"{kind}:{member.Handle}"),
                    Text("Properties.MembershipMember", label, ElementName(member)), included ? "true" : "false",
                    value => new DmnDiagramSetServiceMembershipCommand(service.Handle, member.Handle, kind, value == "true"),
                    CanClear: false)
                {
                    Options =
                    [
                        new("false", Text("Properties.NotIncluded")),
                        new("true", Text("Properties.Included")),
                    ],
                };
            }
        }
    }

    private static DmnRequirementSourceKind SourceKind(DmnElement element) => element switch
    {
        DmnDecision => DmnRequirementSourceKind.Decision,
        DmnInputData => DmnRequirementSourceKind.Input,
        DmnKnowledgeSource => DmnRequirementSourceKind.Authority,
        _ => DmnRequirementSourceKind.Knowledge,
    };

    private static string Key(DmnElementHandle handle, string property) => $"{handle}:{property}";
}

