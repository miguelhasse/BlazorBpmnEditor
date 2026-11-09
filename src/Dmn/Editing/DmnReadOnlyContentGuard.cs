using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn.Editing;

internal static class DmnReadOnlyContentGuard
{
    public static bool Preserved(DmnDocument original, DmnDocument candidate)
    {
        var protectedNodes = DmnModelTraversal.NodesWithParents(original).Where(static item => IsReadOnly(item.Node)).ToArray();
        var candidateSnapshot = DmnModelTraversal.NodesWithParents(candidate).ToArray();
        if (candidateSnapshot.Count(static item => IsReadOnly(item.Node)) != protectedNodes.Length) return false;
        var candidateNodes = candidateSnapshot.ToLookup(static item => item.Node.Handle);
        foreach (var originalItem in protectedNodes)
        {
            var matches = candidateNodes[originalItem.Node.Handle].ToArray();
            if (matches.Length != 1 || originalItem.Parent != matches[0].Parent || !Equals(originalItem.Node, matches[0].Node))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsReadOnly(DmnNode node) =>
        node is DmnOpaqueElement or DmnOpaqueExpression or DmnLiteralExpression { ImportedValues: not null };
}
