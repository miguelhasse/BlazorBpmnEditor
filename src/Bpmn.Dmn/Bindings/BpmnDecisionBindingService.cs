using System.Diagnostics.CodeAnalysis;
using Hasseware.AspNetCore.Components.Bpmn.Editing;
using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Hasseware.AspNetCore.Components.Bpmn.Dmn;

/// <summary>Prepares and applies validated, atomic BPMN decision-binding edits.</summary>
public sealed class BpmnDecisionBindingService
{
    private readonly BpmnDecisionBindingRegistry _registry;

    /// <summary>Uses the explicitly registered adapters.</summary>
    public BpmnDecisionBindingService(BpmnDecisionBindingRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;
    }

    /// <summary>Prepares a full profile-specific draft against the supplied immutable document.</summary>
    public BpmnDecisionBindingPlan Prepare(BpmnDocument document, string elementId, BpmnDecisionBinding binding)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        ArgumentNullException.ThrowIfNull(binding);
        var adapter = _registry.Find(binding.ProfileId);
        if (adapter is null)
        {
            return Invalid(document, elementId, new("DMN-PROFILE", $"Decision profile '{binding.ProfileId}' is not registered."));
        }
        if (FindTask(document, elementId) is not { } task)
        {
            return Invalid(document, elementId, new("DMN-TASK", "The task is missing, ambiguous or is not a business rule task."));
        }

        var diagnostics = adapter.Validate(task, binding).ToArray();
        if (diagnostics.Any(diagnostic => diagnostic.Severity == BpmnDecisionDiagnosticSeverity.Error))
        {
            return new(document, elementId, BpmnDecisionBindingPlanStatus.Invalid, null, Array.AsReadOnly(diagnostics));
        }

        var commands = adapter.CreateCommands(task, binding).ToArray();
        if (commands.Any(command => command switch
        {
            SetForeignAttributeCommand attribute => attribute.ElementId != elementId,
            SetExtensionValueCommand extension => extension.ElementId != elementId,
            _ => true,
        }))
        {
            return Invalid(document, elementId, new("DMN-UNSAFE-COMMAND",
                "A decision adapter must produce only extension setters for the selected task."));
        }
        if (commands.Length == 0)
        {
            return new(document, elementId, BpmnDecisionBindingPlanStatus.NoChange, null, Array.AsReadOnly(diagnostics));
        }

        return new(document, elementId, BpmnDecisionBindingPlanStatus.Ready,
            new CompoundCommand(Array.AsReadOnly(commands), "Bind decision"), Array.AsReadOnly(diagnostics));
    }

    /// <summary>Prepares a selected source decision while retaining existing profile fields.</summary>
    /// <param name="document">The current BPMN snapshot.</param>
    /// <param name="elementId">The business rule task.</param>
    /// <param name="profileId">The explicitly selected profile.</param>
    /// <param name="decision">The host-selected source decision.</param>
    /// <param name="draft">Optional profile fields to apply alongside the decision; otherwise current fields are retained.</param>
    public BpmnDecisionBindingPlan PrepareSelection(
        BpmnDocument document,
        string elementId,
        string profileId,
        BpmnDecisionReference decision,
        BpmnDecisionBinding? draft = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(elementId);
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentNullException.ThrowIfNull(decision);
        var adapter = _registry.Find(profileId);
        if (adapter is null)
        {
            return Invalid(document, elementId, new("DMN-PROFILE", $"Decision profile '{profileId}' is not registered."));
        }
        if (FindTask(document, elementId) is not { } task)
        {
            return Invalid(document, elementId, new("DMN-TASK", "The task is missing, ambiguous or is not a business rule task."));
        }
        var current = draft ?? adapter.Read(task);
        if (!string.Equals(current.ProfileId, profileId, StringComparison.Ordinal))
        {
            return Invalid(document, elementId, new("DMN-PROFILE", "The draft belongs to another decision profile."));
        }
        var selected = adapter.WithDecision(current, decision);
        if (!string.Equals(selected.ProfileId, profileId, StringComparison.Ordinal) || selected.IsDynamicReference)
        {
            return Invalid(document, elementId, new("DMN-SELECTION",
                "The selected source decision cannot be represented as a static reference by this profile."));
        }
        return Prepare(document, elementId, selected);
    }

    /// <summary>Applies a complete draft only while its captured editor context remains current.</summary>
    public Task<BpmnDecisionEditResult> ApplyAsync(BpmnDecisionRequest request, BpmnDecisionBinding binding)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(binding);
        if (!request.IsCurrent) return Task.FromResult(new BpmnDecisionEditResult(BpmnDecisionEditStatus.Stale, []));
        if (request.Session.State.IsReadOnly) return Task.FromResult(new BpmnDecisionEditResult(BpmnDecisionEditStatus.ReadOnly, []));
        return ApplyPlanAsync(request, Prepare(request.Document, request.ElementId, binding));
    }

    /// <summary>Applies an already validated plan without invoking its adapter again.</summary>
    /// <remarks>
    /// The plan must address the same selected task and exact document captured by the current
    /// request. This checks editor context, not catalog authorization: hosts must authorize any
    /// selected source decision before applying its plan. Use the same request captured when
    /// authorization began, not a new capture after a source revision or selection changed.
    /// </remarks>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Prepared edits belong to the instance-oriented binding service API.")]
    public Task<BpmnDecisionEditResult> ApplyPreparedAsync(BpmnDecisionRequest request, BpmnDecisionBindingPlan plan)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(plan);
        return ApplyPlanAsync(request, plan);
    }

    /// <summary>Applies a selected decision and optional draft as one guarded undo step.</summary>
    public Task<BpmnDecisionEditResult> ApplySelectionAsync(
        BpmnDecisionRequest request,
        string profileId,
        BpmnDecisionReference decision,
        BpmnDecisionBinding? draft = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!request.IsCurrent) return Task.FromResult(new BpmnDecisionEditResult(BpmnDecisionEditStatus.Stale, []));
        if (request.Session.State.IsReadOnly) return Task.FromResult(new BpmnDecisionEditResult(BpmnDecisionEditStatus.ReadOnly, []));
        return ApplyPlanAsync(request, PrepareSelection(request.Document, request.ElementId, profileId, decision, draft));
    }

    private static async Task<BpmnDecisionEditResult> ApplyPlanAsync(BpmnDecisionRequest request, BpmnDecisionBindingPlan plan)
    {
        if (!request.IsCurrent || !ReferenceEquals(request.Document, plan.SourceDocument)
            || !string.Equals(request.ElementId, plan.ElementId, StringComparison.Ordinal))
        {
            return new(BpmnDecisionEditStatus.Stale, plan.Diagnostics);
        }
        if (request.Session.State.IsReadOnly) return new(BpmnDecisionEditStatus.ReadOnly, plan.Diagnostics);
        if (plan.Status == BpmnDecisionBindingPlanStatus.Invalid) return new(BpmnDecisionEditStatus.Invalid, plan.Diagnostics);
        if (plan.Status == BpmnDecisionBindingPlanStatus.NoChange) return new(BpmnDecisionEditStatus.NoChange, plan.Diagnostics);
        var result = await request.Session.ApplyAsync(plan.Command!).ConfigureAwait(true);
        return new(result.IsApplied ? BpmnDecisionEditStatus.Applied : BpmnDecisionEditStatus.Rejected, plan.Diagnostics, result);
    }

    private static BpmnFlowNode? FindTask(BpmnDocument document, string elementId)
    {
        var tasks = document.FlowNodes.Where(node => node.Id == elementId).Take(2).ToArray();
        return tasks.Length == 1 && tasks[0].Type == BpmnFlowNodeType.BusinessRuleTask
            && ReferenceEquals(document.Find(elementId), tasks[0]) ? tasks[0] : null;
    }

    private static BpmnDecisionBindingPlan Invalid(BpmnDocument document, string elementId, BpmnDecisionDiagnostic diagnostic) =>
        new(document, elementId, BpmnDecisionBindingPlanStatus.Invalid, null, [diagnostic]);
}
