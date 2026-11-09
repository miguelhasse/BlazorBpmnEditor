using Hasseware.AspNetCore.Components.Bpmn.Configuration;

namespace Hasseware.AspNetCore.Components.Bpmn;

/// <summary>Contributes property editor defaults for one kit in one service provider.</summary>
/// <remarks>
/// Register implementations in dependency injection before creating editor sessions.
/// A session applies registrations whose <see cref="KitDefaults"/> is the same instance as
/// its kit defaults. Contributions are added to a fresh registry, without changing the kit or
/// the host's options. Use the registry's <c>UseDefaultEditor</c> or <c>UseDefaultFeelEditor</c>
/// methods for contributions. Explicit host editors and built-in kit defaults take precedence.
/// </remarks>
public interface IBpmnKitPropertyEditorRegistration
{
    /// <summary>The kit defaults instance identifying the targeted composition.</summary>
    public BpmnKitDefaults KitDefaults { get; }

    /// <summary>Adds default editors to this session's temporary kit registry.</summary>
    /// <param name="editors">The temporary registry, shared with other matching contributions.</param>
    public void RegisterDefaults(BpmnPropertyEditorRegistry editors);
}
