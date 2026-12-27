using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hasseware.AspNetCore.Components.Bpmn.Simulation;

/// <summary>Registration helpers for the editor simulation integration.</summary>
public static class BpmnSimulationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the application's simulation options. Optional: simulation components use
    /// <see cref="BpmnSimulationOptions.Default"/> when nothing is registered.
    /// </summary>
    /// <remarks>
    /// Only options are registered. Controllers and engine sessions are created per editor by the
    /// component that shows the controls, never resolved from the container, so no simulation
    /// state is ever shared between editors, users or circuits.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The options; <see langword="null"/> registers the defaults.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddBpmnSimulation(this IServiceCollection services, BpmnSimulationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLocalization();
        services.TryAddSingleton(options ?? BpmnSimulationOptions.Default);
        return services;
    }
}
