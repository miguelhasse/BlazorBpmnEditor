using Hasseware.AspNetCore.Components.Bpmn.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Opt-in registration of the standard HTML BPMN decision controls.</summary>
public static class BpmnEditorDmnServiceCollectionExtensions
{
    /// <summary>
    /// Adds the standard BPMN editor and its kit-specific decision picker. Configure the profile
    /// separately with <see cref="BpmnDecisionOptionsExtensions.UseDecisionProfile"/>.
    /// </summary>
    /// <param name="services">The host service collection.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddBpmnEditorDmn(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddBpmnEditor();
        var registration = new BpmnStandardDecisionUiRegistration();
        services.TryAddSingleton(registration);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IBpmnKitPropertyEditorRegistration>(registration));

        return services;
    }
}

internal sealed class BpmnStandardDecisionUiRegistration : IBpmnKitPropertyEditorRegistration
{
    public BpmnKitDefaults KitDefaults => BpmnStandardDefaults.Kit;

    public void RegisterDefaults(BpmnPropertyEditorRegistry editors) =>
        editors.UseDefaultEditor<BpmnDecisionPicker>(BpmnDecisionPropertyGroupBuilder.PickerEditorKey);
}
