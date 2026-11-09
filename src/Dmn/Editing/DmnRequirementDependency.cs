namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>One required-to-dependent edge in a resolved DMN requirement graph.</summary>
/// <param name="RequiredHandle">The stable handle of the required element.</param>
/// <param name="DependentHandle">The stable handle of the element that depends on it.</param>
/// <remarks>
/// Include information and knowledge requirements, and decision-service output/encapsulated
/// decision dependencies. Authority requirements and associations are not part of this graph.
/// </remarks>
public sealed record DmnRequirementDependency(string RequiredHandle, string DependentHandle);
