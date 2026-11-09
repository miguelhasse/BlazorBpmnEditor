using Microsoft.AspNetCore.Components;

namespace Bpmn.Fluent.Demo.Client.Pages;

public partial class CompatibilityEntry
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    private Task ChangedAsync(string? value) => SubmitAsync(value);
}
