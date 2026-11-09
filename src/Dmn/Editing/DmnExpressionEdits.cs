using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnExpressionEdits
{
    public static DmnEditResult Replace(DmnDocument document, DmnExpression original, DmnExpression replacement)
    {
        for (var decisionIndex = 0; decisionIndex < document.DrgElements.Length; decisionIndex++)
        {
            if (document.DrgElements[decisionIndex] is not DmnDecision decision) continue;
            if (ReferenceEquals(decision.Logic, original))
            {
                return ReplaceDecision(document, decisionIndex, decision with { Logic = replacement });
            }

            if (decision.Logic is not DmnDecisionTable table) continue;
            for (var index = 0; index < table.Inputs.Length; index++)
            {
                var input = table.Inputs[index];
                if (ReferenceEquals(input.InputExpression, original))
                {
                    var updated = input with { InputExpression = (DmnLiteralExpression)replacement };
                    return ReplaceTable(document, decisionIndex, decision, table with { Inputs = table.Inputs.SetItem(index, updated) });
                }

                if (ReferenceEquals(input.InputValues, original))
                {
                    var updated = input with { InputValues = (DmnUnaryTests)replacement };
                    return ReplaceTable(document, decisionIndex, decision, table with { Inputs = table.Inputs.SetItem(index, updated) });
                }
            }

            for (var index = 0; index < table.Outputs.Length; index++)
            {
                var output = table.Outputs[index];
                if (ReferenceEquals(output.OutputValues, original))
                {
                    var updated = output with { OutputValues = (DmnUnaryTests)replacement };
                    return ReplaceTable(document, decisionIndex, decision, table with { Outputs = table.Outputs.SetItem(index, updated) });
                }

                if (ReferenceEquals(output.DefaultOutputEntry, original))
                {
                    var updated = output with { DefaultOutputEntry = (DmnLiteralExpression)replacement };
                    return ReplaceTable(document, decisionIndex, decision, table with { Outputs = table.Outputs.SetItem(index, updated) });
                }
            }

            for (var ruleIndex = 0; ruleIndex < table.Rules.Length; ruleIndex++)
            {
                var rule = table.Rules[ruleIndex];
                for (var entryIndex = 0; entryIndex < rule.InputEntries.Length; entryIndex++)
                {
                    if (!ReferenceEquals(rule.InputEntries[entryIndex], original)) continue;
                    var updated = rule with { InputEntries = rule.InputEntries.SetItem(entryIndex, (DmnUnaryTests)replacement) };
                    return ReplaceTable(document, decisionIndex, decision, table with { Rules = table.Rules.SetItem(ruleIndex, updated) });
                }

                for (var entryIndex = 0; entryIndex < rule.OutputEntries.Length; entryIndex++)
                {
                    if (!ReferenceEquals(rule.OutputEntries[entryIndex], original)) continue;
                    var updated = rule with { OutputEntries = rule.OutputEntries.SetItem(entryIndex, (DmnLiteralExpression)replacement) };
                    return ReplaceTable(document, decisionIndex, decision, table with { Rules = table.Rules.SetItem(ruleIndex, updated) });
                }
            }
        }

        return DmnDocumentEdits.NotFound();
    }

    private static DmnEditResult ReplaceTable(DmnDocument document, int index, DmnDecision decision, DmnDecisionTable table) =>
        ReplaceDecision(document, index, decision with { Logic = table });

    private static DmnEditResult ReplaceDecision(DmnDocument document, int index, DmnDecision decision) =>
        DmnEditResult.Success(document with { DrgElements = document.DrgElements.SetItem(index, decision) });
}
