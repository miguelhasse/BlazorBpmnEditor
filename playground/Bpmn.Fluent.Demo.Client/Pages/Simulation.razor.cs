using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Serialization;
using Microsoft.AspNetCore.Components;

namespace Bpmn.Fluent.Demo.Client.Pages;

/// <summary>
/// Simulates a diagram in the editor: the simulation panel sits in the editor's panel slot, shows
/// the property panel while modeling, and the controls and inspector once Simulation mode is on.
/// </summary>
public sealed partial class Simulation : ComponentBase
{
    private BpmnDocument? _document;
    private string _selectedSample = SampleFiles[0];
    private string _status = string.Empty;

    private static IReadOnlyList<string> SampleFiles { get; } =
    [
        "simulation-walkthrough.bpmn",
        "order-process.bpmn",
        "nested-subprocesses.bpmn",
        "leave-request.bpmn",
    ];

    [Inject]
    private HttpClient Http { get; init; } = default!;

    protected override Task OnInitializedAsync() => LoadSampleAsync(_selectedSample);

    private async Task LoadSampleAsync(string sample)
    {
        if (string.IsNullOrEmpty(sample)) return;
        _selectedSample = sample;
        try
        {
            var xml = await Http.GetStringAsync(new Uri($"samples/{sample}", UriKind.Relative)).ConfigureAwait(true);
            _document = BpmnXmlReader.Read(xml).Document;
            _status = string.Empty;
        }
        catch (HttpRequestException exception)
        {
            _status = exception.Message;
        }
    }
}
