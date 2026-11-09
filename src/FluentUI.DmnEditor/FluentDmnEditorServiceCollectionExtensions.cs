using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.FluentUI.AspNetCore.Components.Dmn;

/// <summary>Registers services used by the Fluent DMN editor.</summary>
public static class FluentDmnEditorServiceCollectionExtensions
{
    /// <summary>Registers localization and Fluent part defaults without changing the host's Fluent UI services.</summary>
    /// <param name="services">The host service collection.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddFluentDmnEditor(this IServiceCollection services) => AddFluentDmnEditor(services, null);

    /// <summary>
    /// Registers localization and Fluent part defaults without changing the host's Fluent UI service configuration.
    /// </summary>
    /// <param name="services">The host service collection.</param>
    /// <param name="configure">Optional host component configuration, which takes precedence over kit defaults.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddFluentDmnEditor(this IServiceCollection services, Action<DmnOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLocalization();
        services.AddOptions<DmnOptions>().Configure(FluentDmnDefaults.Register);
        if (configure is not null) services.Configure(configure);
        return services;
    }
}
