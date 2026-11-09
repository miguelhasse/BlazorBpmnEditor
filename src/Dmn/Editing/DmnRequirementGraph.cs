namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Checks cycles in a resolved DMN requirement graph.</summary>
public static class DmnRequirementGraph
{
    /// <summary>Tests whether adding a required-to-dependent edge would introduce a cycle.</summary>
    /// <param name="dependencies">The currently known information, knowledge, and service dependencies.</param>
    /// <param name="requiredHandle">The required element's stable handle.</param>
    /// <param name="dependentHandle">The dependent element's stable handle.</param>
    /// <returns>True when the proposed edge closes a cycle.</returns>
    /// <remarks>
    /// This checks the supplied graph only. Unresolved imports or omitted service membership
    /// must be reported separately rather than treated as proof that the full graph is acyclic.
    /// </remarks>
    public static bool WouldCreateCycle(
        IEnumerable<DmnRequirementDependency> dependencies,
        string requiredHandle,
        string dependentHandle)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentException.ThrowIfNullOrWhiteSpace(requiredHandle);
        ArgumentException.ThrowIfNullOrWhiteSpace(dependentHandle);
        if (string.Equals(requiredHandle, dependentHandle, StringComparison.Ordinal))
        {
            return true;
        }

        var dependentsByRequirement = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var dependency in dependencies)
        {
            if (dependency is null || string.IsNullOrWhiteSpace(dependency.RequiredHandle)
                || string.IsNullOrWhiteSpace(dependency.DependentHandle))
            {
                throw new ArgumentException("Every requirement edge must have two stable handles.", nameof(dependencies));
            }

            if (!dependentsByRequirement.TryGetValue(dependency.RequiredHandle, out var dependents))
            {
                dependents = [];
                dependentsByRequirement.Add(dependency.RequiredHandle, dependents);
            }

            dependents.Add(dependency.DependentHandle);
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { dependentHandle };
        var pending = new Queue<string>();
        pending.Enqueue(dependentHandle);
        while (pending.TryDequeue(out var current))
        {
            if (!dependentsByRequirement.TryGetValue(current, out var dependents))
            {
                continue;
            }

            foreach (var dependent in dependents)
            {
                if (string.Equals(dependent, requiredHandle, StringComparison.Ordinal))
                {
                    return true;
                }

                if (visited.Add(dependent))
                {
                    pending.Enqueue(dependent);
                }
            }
        }

        return false;
    }
}
