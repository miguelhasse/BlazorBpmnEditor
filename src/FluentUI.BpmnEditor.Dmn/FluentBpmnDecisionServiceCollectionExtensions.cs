using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Registers the optional Fluent decision property editor.</summary>
public static class FluentBpmnDecisionServiceCollectionExtensions
{
    /// <summary>
    /// Installs the keyed Fluent kit default without replacing a host editor or changing the standard kit.
    /// Call during service registration, before creating editor sessions.
    /// </summary>
    public static IServiceCollection AddFluentBpmnDecisionIntegration(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddLocalization();
        var registration = new FluentBpmnDecisionRegistration();
        services.TryAddSingleton(registration);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBpmnKitPropertyEditorRegistration>(registration));

        return services;
    }
}

internal sealed class FluentBpmnDecisionRegistration : IBpmnKitPropertyEditorRegistration
{
    public BpmnKitDefaults KitDefaults => FluentBpmnDefaults.Kit;

    public void RegisterDefaults(BpmnPropertyEditorRegistry editors) =>
        editors.UseDefaultEditor<FluentBpmnDecisionPicker>(BpmnDecisionPropertyGroupBuilder.PickerEditorKey);
}
