using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnTableSafety
{
    public static bool HasConsistentDimensions(DmnDecisionTable table) =>
        table.Rules.All(rule => rule.InputEntries.Length == table.Inputs.Length
            && rule.OutputEntries.Length == table.Outputs.Length
            && rule.AnnotationEntries.Length == table.Annotations.Length);

    public static bool ContainsImportedValues(DmnDecisionTable table) =>
        table.Inputs.Any(input => input.InputExpression?.ImportedValues is not null)
        || table.Outputs.Any(output => output.DefaultOutputEntry?.ImportedValues is not null)
        || table.Rules.Any(rule => rule.OutputEntries.Any(expression => expression.ImportedValues is not null));
}
