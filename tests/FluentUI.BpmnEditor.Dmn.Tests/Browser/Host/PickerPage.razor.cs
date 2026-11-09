using Hasseware.AspNetCore.Components.Bpmn;
using Hasseware.AspNetCore.Components.Bpmn.Model;
using Hasseware.AspNetCore.Components.Bpmn.Model.Di;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions;
using Hasseware.AspNetCore.Components.Bpmn.Model.Extensions.Schema;
using Microsoft.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Browser.Host;

public partial class PickerPage : ComponentBase
{
    private BpmnDocument _document = default!;
    private BpmnEditorScope _scope = default!;
    private bool _isReadOnly;

    [SupplyParameterFromQuery(Name = "binding")]
    public string? InitialBinding { get; set; }

    protected override void OnInitialized()
    {
        var document = new BpmnDocumentBuilder()
            .Node("Task", BpmnFlowNodeType.BusinessRuleTask, new Bounds(20, 20, 100, 80)).Build();
        _document = InitialBinding is null ? document : document with
        {
            FlowNodes = document.FlowNodes.Select(node => node with
            {
                Extras = new BpmnElementExtras
                {
                    Extensions =
                    [
                        new BpmnExtensionElement(BpmnExtensionSchemas.ZeebeNamespace, "calledDecision",
                            new Dictionary<string, string> { ["bindingType"] = InitialBinding }, [], null),
                    ],
                },
            }).ToArray(),
        };
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await _scope.Session.SetSelectionAsync(["Task"]);
        }
    }

    private void ToggleReadOnly() => _isReadOnly = !_isReadOnly;
}
