using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Microsoft.AspNetCore.Components;

namespace Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Typed host-profile draft and guarded callback for a custom draft editor.</summary>
/// <param name="Draft">The adapter's current, unmodified draft.</param>
/// <param name="Request">The revocable BPMN context; check it after asynchronous work.</param>
/// <param name="OnChanged">Reports a replacement draft of the same profile.</param>
/// <param name="IsReadOnly">Whether the draft must not be changed.</param>
/// <param name="Decision">The currently staged source decision, or null for a manual binding.</param>
public sealed record FluentBpmnDecisionDraftContext(
    BpmnDecisionBinding Draft,
    BpmnDecisionRequest Request,
    EventCallback<BpmnDecisionBinding> OnChanged,
    bool IsReadOnly,
    BpmnDecisionReference? Decision = null);
