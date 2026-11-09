using Hasseware.AspNetCore.Components.Dmn.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Registration helpers for the standard HTML DMN editor.</summary>
public static class DmnEditorServiceCollectionExtensions
{
    /// <summary>Registers localization and standard part defaults without creating or owning an editing session.</summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddDmnEditor(this IServiceCollection services) => AddDmnEditor(services, null);

    /// <summary>Registers localization and standard part defaults without creating or owning an editing session.</summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Optional host component configuration, which takes precedence over kit defaults.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddDmnEditor(this IServiceCollection services, Action<DmnOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLocalization();
        services.AddOptions<DmnOptions>().Configure(DmnStandardDefaults.Register);
        if (configure is not null) services.Configure(configure);
        return services;
    }
}
