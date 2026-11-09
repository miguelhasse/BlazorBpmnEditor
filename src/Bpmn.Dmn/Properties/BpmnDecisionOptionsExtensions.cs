using Hasseware.AspNetCore.Components.Bpmn.Configuration;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Opt-in registration of a selected decision profile's property group.</summary>
public static class BpmnDecisionOptionsExtensions
{
    /// <summary>Adds the selected profile, schema group and read-only fallback picker to BPMN options.</summary>
    /// <remarks>
    /// Configure one profile per option set. A native kit can replace the keyed picker and use
    /// <see cref="BpmnDecisionBindingService"/> for guarded writes; the fallback does not mutate BPMN.
    /// Custom adapters without a schema require the host to register at least one descriptor first.
    /// </remarks>
    public static BpmnOptions UseDecisionProfile(this BpmnOptions options, IBpmnDecisionBindingAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(adapter);
        if (options.Extensions.GroupBuilders.OfType<BpmnDecisionPropertyGroupBuilder>().Any())
        {
            throw new InvalidOperationException("A decision property profile is already selected for these BPMN options.");
        }
        if (adapter.ExtensionSchema is { } schema)
        {
            options.Extensions.AddSchema(schema);
        }
        if (options.Extensions.Registry.Schemas.Count == 0)
        {
            throw new InvalidOperationException("The property group requires a registered extension schema.");
        }

        for (var index = 0; index < options.Extensions.GroupBuilders.Count; index++)
        {
            if (options.Extensions.GroupBuilders[index] is BpmnSchemaPropertiesProvider schemaBuilder)
            {
                options.Extensions.GroupBuilders[index] = new BpmnDecisionSchemaGroupBuilder(schemaBuilder, adapter);
            }
        }
        options.Extensions.GroupBuilders.Add(new BpmnDecisionPropertyGroupBuilder(adapter));
        options.Properties.Providers.Add(new BpmnDecisionPropertiesProvider());
        options.Properties.Editors.UseDefaultEditor<BpmnReadOnlyEntry>(BpmnDecisionPropertyGroupBuilder.PickerEditorKey);
        return options;
    }
}
