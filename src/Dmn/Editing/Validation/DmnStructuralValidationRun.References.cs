using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private void CheckReferencesAndDiagram(CancellationToken cancellationToken)
    {
        _referencesComplete &= _importsComplete;
        var dependencies = new List<DmnRequirementDependency>();
        foreach (var context in _contexts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var owner in context.Document.DrgElements)
            {
                foreach (var requirement in owner.Requirements)
                {
                    var source = ResolveReference(context, requirement.Source, requirement, "source");
                    if (source is null) continue;
                    CheckRequirement(requirement, source, owner);
                    if (requirement.Kind is DmnRequirementKind.Information or DmnRequirementKind.Knowledge)
                    {
                        AddDependency(dependencies, source, owner, requirement);
                    }
                }

                if (owner is DmnDecisionService service)
                {
                    CheckServiceReferences(context, service, dependencies);
                }

                if (owner is DmnKnowledgeSource { Owner: { } sourceOwner } knowledge)
                {
                    _ = ResolveReference(context, sourceOwner, knowledge, "owner");
                }
            }

            foreach (var association in context.Document.Artifacts.OfType<DmnAssociation>())
            {
                var source = ResolveReference(context, association.Source, association, "sourceRef");
                var target = ResolveReference(context, association.Target, association, "targetRef");
                if (source is null || target is null) continue;
                var check = DmnRelationshipRules.Check(
                    DmnRelationshipKind.Association,
                    Endpoint(source),
                    Endpoint(target));
                if (!check.IsAllowed)
                {
                    Add(check.Code ?? "DMN_ASSOCIATION_ENDPOINT", DmnDiagnosticSeverity.Error,
                        check.Reason ?? "The association endpoints are not permitted.", association);
                }
            }

            CheckDiagram(context);
        }

        _checks.Add(new DmnValidationCheck(
            "references",
            _referencesComplete ? DmnValidationCheckStatus.Completed : DmnValidationCheckStatus.NotChecked,
            Detail: _referencesComplete ? null : "Some references or imports could not be resolved."));
        _checks.Add(new DmnValidationCheck(
            "requirement-cycles",
            _graphComplete ? DmnValidationCheckStatus.Completed : DmnValidationCheckStatus.NotChecked,
            Detail: _graphComplete ? null : "The complete dependency graph could not be resolved."));
        _checks.Add(new DmnValidationCheck(
            "diagram-references",
            _diagramComplete ? DmnValidationCheckStatus.Completed : DmnValidationCheckStatus.NotChecked,
            Detail: _diagramComplete ? null : "Some diagram references could not be resolved."));
    }

    private void CheckRequirement(DmnRequirement requirement, DmnElement source, DmnDrgElement owner)
    {
        var kind = requirement.Kind switch
        {
            DmnRequirementKind.Information => DmnRelationshipKind.InformationRequirement,
            DmnRequirementKind.Knowledge => DmnRelationshipKind.KnowledgeRequirement,
            DmnRequirementKind.Authority => DmnRelationshipKind.AuthorityRequirement,
            _ => DmnRelationshipKind.Unknown,
        };
        var check = DmnRelationshipRules.Check(kind, Endpoint(source), Endpoint(owner));
        if (!check.IsAllowed)
        {
            Add(check.Code ?? "DMN_REQUIREMENT_ENDPOINT", DmnDiagnosticSeverity.Error,
                check.Reason ?? "The requirement endpoints are not permitted.", requirement);
            _graphComplete = false;
            return;
        }

        var actualReference = requirement.SourceKind switch
        {
            DmnRequirementSourceKind.Decision => "requiredDecision",
            DmnRequirementSourceKind.Input => "requiredInput",
            DmnRequirementSourceKind.Knowledge => "requiredKnowledge",
            DmnRequirementSourceKind.Authority => "requiredAuthority",
            _ => null,
        };
        if (!string.Equals(actualReference, check.RequiredReferenceElement, StringComparison.Ordinal))
        {
            Add("DMN_REQUIREMENT_REFERENCE_KIND", DmnDiagnosticSeverity.Error,
                "The requirement child does not match the referenced endpoint.", requirement, "source");
            _graphComplete = false;
        }
    }

    private void CheckServiceReferences(
        DocumentContext context,
        DmnDecisionService service,
        List<DmnRequirementDependency> dependencies)
    {
        foreach (var (references, property, expectedType) in new[]
        {
            (service.OutputDecisions, "outputDecision", typeof(DmnDecision)),
            (service.EncapsulatedDecisions, "encapsulatedDecision", typeof(DmnDecision)),
            (service.InputDecisions, "inputDecision", typeof(DmnDecision)),
            (service.InputData, "inputData", typeof(DmnInputData)),
        })
        {
            var seen = new HashSet<DmnElementHandle>();
            foreach (var reference in references)
            {
                var resolved = ResolveReference(context, reference, service, property);
                if (resolved is null) continue;
                if (!expectedType.IsInstanceOfType(resolved))
                {
                    Add("DMN_SERVICE_REFERENCE_KIND", DmnDiagnosticSeverity.Error,
                        $"A {property} reference points to the wrong element kind.", reference, "href");
                    _graphComplete = false;
                    continue;
                }

                if (!seen.Add(resolved.Handle))
                {
                    Add("DMN_SERVICE_REFERENCE_DUPLICATE", DmnDiagnosticSeverity.Error,
                        $"The same {property} is listed more than once.", reference, "href");
                }

                AddDependency(dependencies, resolved, service, reference);
            }
        }
    }

    private void AddDependency(
        List<DmnRequirementDependency> dependencies,
        DmnElement required,
        DmnDrgElement dependent,
        DmnNode source)
    {
        var edge = new DmnRequirementDependency(required.Handle.ToString(), dependent.Handle.ToString());
        if (DmnRequirementGraph.WouldCreateCycle(dependencies, edge.RequiredHandle, edge.DependentHandle))
        {
            Add("DMN_REQUIREMENT_CYCLE", DmnDiagnosticSeverity.Error, "The information, knowledge, or decision-service dependencies contain a cycle.", source);
        }

        dependencies.Add(edge);
    }

    private DmnElement? ResolveReference(
        DocumentContext context,
        DmnElementReference? reference,
        DmnNode owner,
        string property)
    {
        var href = reference?.Href;
        if (string.IsNullOrWhiteSpace(href))
        {
            Add("DMN_REFERENCE_MISSING", DmnDiagnosticSeverity.Error, "The required reference has no href.", reference ?? owner, property);
            _referencesComplete = false;
            _graphComplete = false;
            return null;
        }

        var separator = href.LastIndexOf('#');
        if (separator < 0 || separator == href.Length - 1)
        {
            Add("DMN_REFERENCE_INVALID", DmnDiagnosticSeverity.Error, "The reference must identify a document element with a fragment.", reference, "href");
            _referencesComplete = false;
            _graphComplete = false;
            return null;
        }

        var identifier = href[..separator];
        var fragment = Uri.UnescapeDataString(href[(separator + 1)..]);
        var source = reference ?? owner;
        var referencedContext = ContextForHref(context, identifier, source);
        return referencedContext is null ? null : FindElement(referencedContext, fragment, source, "href");
    }

    private DocumentContext? ContextForHref(DocumentContext context, string identifier, DmnNode source)
    {
        if (identifier.Length == 0 || string.Equals(identifier, context.Document.Definitions.Namespace, StringComparison.Ordinal))
        {
            return context;
        }

        var matches = context.Document.Imports.Where(import =>
            string.Equals(import.Namespace, identifier, StringComparison.Ordinal)
            || string.Equals(import.LocationUri, identifier, StringComparison.Ordinal)).ToArray();
        return FindImportContext(context, matches, source, "href");
    }

    private DocumentContext? FindImportContext(
        DocumentContext owner,
        DmnImport[] matches,
        DmnNode source,
        string property,
        bool forDiagram = false)
    {
        if (matches.Length == 0)
        {
            Add("DMN_REFERENCE_IMPORT_MISSING", DmnDiagnosticSeverity.Error,
                "The referenced external document is not declared as an import.", source, property);
            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        if (matches.Length > 1)
        {
            Add("DMN_REFERENCE_AMBIGUOUS", DmnDiagnosticSeverity.Error,
                "The external reference matches more than one import.", source, property);
            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        if (!ReferenceEquals(owner.Document, _document)
            || !_importBindings.TryGetValue(matches[0].Handle, out var context)
            || context is null)
        {
            Add("DMN_REFERENCE_UNRESOLVED", DmnDiagnosticSeverity.Warning,
                "The referenced import has not been resolved.", source, property);
            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        return context;
    }

    private DmnElement? FindElement(DocumentContext context, string id, DmnNode source, string property, bool forDiagram = false)
    {
        context.ElementsById.TryGetValue(id, out var matches);
        context.OpaqueSource.KnownIds.TryGetValue(id, out var opaqueMatches);
        var typedCount = matches?.Length ?? 0;
        var opaqueCount = opaqueMatches?.Count ?? 0;
        if (typedCount > 1 || (typedCount > 0 && opaqueCount > 0) || opaqueCount > 1)
        {
            Add("DMN_REFERENCE_AMBIGUOUS", DmnDiagnosticSeverity.Error,
                $"The referenced id '{id}' is ambiguous.", source, property);
            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        if (opaqueCount > 0 || context.OpaqueSource.HasUnknownIds || context.OpaqueSource.UncertainIds.Contains(id))
        {
            Add("DMN_REFERENCE_TARGET_UNCHECKED", DmnDiagnosticSeverity.Warning,
                $"The reference '{id}' may target preserved content that is not modeled.", source, property);
            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        if (typedCount == 0)
        {
            if (context.SemanticNodes.Any(static node => node is DmnOpaqueElement or DmnOpaqueExpression))
            {
                Add("DMN_REFERENCE_TARGET_UNCHECKED", DmnDiagnosticSeverity.Warning,
                    $"The reference '{id}' may target preserved content that is not modeled.", source, property);
            }
            else
            {
                Add("DMN_REFERENCE_TARGET_MISSING", DmnDiagnosticSeverity.Error,
                    $"The referenced element '{id}' does not exist in the resolved document.", source, property);
            }

            MarkReferenceIncomplete(forDiagram);
            return null;
        }

        return matches![0];
    }

    private void MarkReferenceIncomplete(bool forDiagram)
    {
        if (forDiagram)
        {
            _diagramComplete = false;
        }
        else
        {
            _referencesComplete = false;
            _graphComplete = false;
        }
    }

    private static DmnRelationshipEndpointKind Endpoint(DmnElement element) => element switch
    {
        DmnDecision => DmnRelationshipEndpointKind.Decision,
        DmnInputData => DmnRelationshipEndpointKind.InputData,
        DmnBusinessKnowledgeModel => DmnRelationshipEndpointKind.BusinessKnowledgeModel,
        DmnKnowledgeSource => DmnRelationshipEndpointKind.KnowledgeSource,
        DmnDecisionService => DmnRelationshipEndpointKind.DecisionService,
        DmnTextAnnotation => DmnRelationshipEndpointKind.TextAnnotation,
        _ => DmnRelationshipEndpointKind.OtherDmnElement,
    };
}
