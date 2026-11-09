using System.Xml;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Validation;

internal sealed partial class DmnStructuralValidationRun
{
    private void CheckStructure(CancellationToken cancellationToken)
    {
        var unsupported = false;
        foreach (var context in _contexts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var definitions = context.Document.Definitions;
            if (string.IsNullOrWhiteSpace(definitions.Name))
            {
                Add("DMN_DEFINITIONS_NAME_MISSING", DmnDiagnosticSeverity.Error, "Definitions must have a name.", definitions, "name");
            }

            if (string.IsNullOrWhiteSpace(definitions.Namespace))
            {
                Add("DMN_DEFINITIONS_NAMESPACE_MISSING", DmnDiagnosticSeverity.Error, "Definitions must have a model namespace.", definitions, "namespace");
            }

            var nodes = context.SemanticNodes.Concat(context.DiagramNodes).ToArray();
            foreach (var group in nodes.Where(node => !string.IsNullOrEmpty(GetId(node)))
                .GroupBy(node => GetId(node)!, StringComparer.Ordinal))
            {
                if (group.Count() > 1)
                {
                    Add("DMN_ID_DUPLICATE", DmnDiagnosticSeverity.Error, $"The XML id '{group.Key}' is not unique.", group.First(), "id");
                    _graphComplete = false;
                }

                try
                {
                    XmlConvert.VerifyNCName(group.Key);
                }
                catch (XmlException)
                {
                    Add("DMN_ID_INVALID", DmnDiagnosticSeverity.Error, $"The XML id '{group.Key}' is not a valid XML name.", group.First(), "id");
                }
            }

            foreach (var (id, owners) in context.OpaqueSource.KnownIds)
            {
                if (owners.Count > 1 || nodes.Any(node => string.Equals(GetId(node), id, StringComparison.Ordinal)))
                {
                    Add("DMN_ID_DUPLICATE", DmnDiagnosticSeverity.Error, $"The XML id '{id}' is not unique.", owners[0], "id");
                    _graphComplete = false;
                }

                try
                {
                    XmlConvert.VerifyNCName(id);
                }
                catch (XmlException)
                {
                    Add("DMN_ID_INVALID", DmnDiagnosticSeverity.Error, $"The XML id '{id}' is not a valid XML name.", owners[0], "id");
                }
            }

            foreach (var duplicate in nodes.GroupBy(static node => node.Handle).Where(static group => group.Count() > 1))
            {
                Add("DMN_HANDLE_DUPLICATE", DmnDiagnosticSeverity.Error, "Transient element handles must be unique within a document.", duplicate.First());
                _graphComplete = false;
            }

            foreach (var drg in context.Document.DrgElements)
            {
                if (string.IsNullOrWhiteSpace(drg.Name))
                {
                    Add("DMN_ELEMENT_NAME_MISSING", DmnDiagnosticSeverity.Error, "A decision requirements element must have a name.", drg, "name");
                }

                if (string.IsNullOrWhiteSpace(drg.Id))
                {
                    Add("DMN_ELEMENT_ID_MISSING", DmnDiagnosticSeverity.Warning, "This element has no XML id and cannot be referenced by id.", drg, "id");
                }

                if (drg is DmnDecision { Logic: null } decision)
                {
                    _draftComplete = false;
                    Add("DMN_DECISION_LOGIC_MISSING", DmnDiagnosticSeverity.Warning, "The decision has no authored logic.", decision, "logic");
                }

                if (drg is DmnDecisionService service)
                {
                    if (service.OutputDecisions.IsEmpty)
                    {
                        Add("DMN_SERVICE_OUTPUT_MISSING", DmnDiagnosticSeverity.Error, "A decision service requires at least one output decision.", service, "outputDecision");
                    }

                    if (service.EncapsulatedDecisions.IsEmpty && service.InputDecisions.IsEmpty)
                    {
                        Add("DMN_SERVICE_INPUT_MISSING", DmnDiagnosticSeverity.Error, "A decision service requires an encapsulated or input decision.", service, "inputDecision");
                    }
                }
            }

            foreach (var table in context.SemanticNodes.OfType<DmnDecisionTable>()) CheckTable(table);
            unsupported |= context.SemanticNodes.Any(static node => node is DmnOpaqueElement or DmnOpaqueExpression)
                || context.DiagramNodes.Any(static node => node is DmnOpaqueElement)
                || context.OpaqueSource.HasUnmodeledContent;
        }

        _checks.Add(new DmnValidationCheck("structure", DmnValidationCheckStatus.Completed));
        _checks.Add(new DmnValidationCheck(
            "draft",
            _draftComplete ? DmnValidationCheckStatus.Completed : DmnValidationCheckStatus.NotChecked,
            Detail: _draftComplete ? null : "One or more decisions do not yet have authored logic."));
        _checks.Add(new DmnValidationCheck(
            "unsupported-structures",
            unsupported ? DmnValidationCheckStatus.Unsupported : DmnValidationCheckStatus.Completed,
            Detail: unsupported ? "Some preserved DMN structures are read-only and not fully checked." : null));
        if (unsupported)
        {
            Add("DMN_STRUCTURE_READ_ONLY", DmnDiagnosticSeverity.Warning, "Some preserved structures are read-only and were not fully validated.");
        }
    }

    private void CheckTable(DmnDecisionTable table)
    {
        if (table.Outputs.IsEmpty)
        {
            Add("DMN_TABLE_OUTPUT_MISSING", DmnDiagnosticSeverity.Error, "A decision table requires at least one output clause.", table, "output");
        }

        foreach (var input in table.Inputs)
        {
            if (input.InputExpression is null)
            {
                Add("DMN_TABLE_INPUT_EXPRESSION_MISSING", DmnDiagnosticSeverity.Error, "An input clause requires an input expression.", input, "inputExpression");
            }
        }

        foreach (var rule in table.Rules)
        {
            if (rule.InputEntries.Length != table.Inputs.Length
                || rule.OutputEntries.Length != table.Outputs.Length
                || rule.AnnotationEntries.Length != table.Annotations.Length)
            {
                Add("DMN_TABLE_DIMENSIONS", DmnDiagnosticSeverity.Error, "A rule must have one input, output, and annotation entry per corresponding clause.", rule, "entries");
            }
        }

        if (table.HitPolicy is not null and not "UNIQUE" and not "FIRST" and not "PRIORITY" and not "ANY"
            and not "COLLECT" and not "RULE ORDER" and not "OUTPUT ORDER")
        {
            Add("DMN_HIT_POLICY_INVALID", DmnDiagnosticSeverity.Error, "The table has an unsupported hit policy.", table, "hitPolicy");
        }

        if (table.Aggregation is not null and not "SUM" and not "COUNT" and not "MIN" and not "MAX")
        {
            Add("DMN_AGGREGATION_INVALID", DmnDiagnosticSeverity.Error, "The table has an unsupported collect aggregation.", table, "aggregation");
        }

        if (table.Aggregation is not null && table.HitPolicy != "COLLECT")
        {
            Add("DMN_AGGREGATION_POLICY", DmnDiagnosticSeverity.Error, "An aggregation is permitted only with COLLECT.", table, "aggregation");
        }

        if (table.Aggregation is not null && table.Outputs.Length != 1)
        {
            Add("DMN_AGGREGATION_OUTPUTS", DmnDiagnosticSeverity.Error, "A collect aggregation requires exactly one output column.", table, "aggregation");
        }

        if (table.PreferredOrientation is not null and not "Rule-as-Row" and not "Rule-as-Column" and not "CrossTable")
        {
            Add("DMN_ORIENTATION_INVALID", DmnDiagnosticSeverity.Error, "The table has an unsupported orientation.", table, "preferredOrientation");
        }
    }
}
