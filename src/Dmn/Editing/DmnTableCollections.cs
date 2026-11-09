using System.Collections.Immutable;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnTableCollections
{
    public static ImmutableArray<T> Move<T>(ImmutableArray<T> items, int from, int to)
    {
        if (from == to) return items;
        var item = items[from];
        return items.RemoveAt(from).Insert(to, item);
    }

    public static int IndexOf<T>(ImmutableArray<T> items, DmnElementHandle handle)
        where T : DmnNode
    {
        for (var index = 0; index < items.Length; index++)
        {
            if (items[index].Handle == handle) return index;
        }

        return -1;
    }

    public static DmnNodeChange<DmnDecisionTable> Dimensions() =>
        DmnNodeChange<DmnDecisionTable>.Reject(
            "DMN_TABLE_DIMENSIONS",
            "Column operations require every existing rule to have exactly one cell per clause.");

    public static DmnNodeChange<DmnDecisionTable> Index() =>
        DmnNodeChange<DmnDecisionTable>.Reject("DMN_TABLE_INDEX", "The requested table position is out of range.");

    public static DmnNodeChange<DmnDecisionTable> Missing() =>
        DmnNodeChange<DmnDecisionTable>.Reject("DMN_ELEMENT_NOT_FOUND", "The requested table element does not exist.");

    public static DmnNodeChange<DmnDecisionTable> ReadOnly() =>
        DmnNodeChange<DmnDecisionTable>.Reject("DMN_EXPRESSION_READ_ONLY", "An imported expression cannot be discarded.");

    public static DmnNodeChange<DmnDecisionTable> AggregationOutputs() =>
        DmnNodeChange<DmnDecisionTable>.Reject("DMN_AGGREGATION_OUTPUTS", "A collect aggregation requires exactly one output column.");
}
