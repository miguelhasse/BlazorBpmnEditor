using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bpmn.Demo.Shared;

/// <summary>Registers kit-neutral playground configuration.</summary>
public static class DemoServiceCollectionExtensions
{
    /// <summary>Adds sample extension schemas and the shared embedded element templates.</summary>
    public static IServiceCollection AddDemoBpmnConfiguration(this IServiceCollection services)
    {
        services.Configure<BpmnOptions>(options =>
        {
            options.Extensions.AddZeebe().AddCamunda7();
            options.Extensions.AlwaysOfferRegisteredSchemas = false;
            options.Templates.Engines["camunda"] = "8.6.0";
            var assembly = typeof(DemoServiceCollectionExtensions).Assembly;
            foreach (var resource in assembly.GetManifestResourceNames().Where(name =>
                name.Contains(".templates.", StringComparison.Ordinal)
                && name.EndsWith(".json", StringComparison.Ordinal)))
            {
                using var stream = assembly.GetManifestResourceStream(resource)
                    ?? throw new InvalidOperationException($"Missing embedded demo template: {resource}");
                options.Templates.AddTemplates(stream);
            }
        });
        return services;
    }
}
