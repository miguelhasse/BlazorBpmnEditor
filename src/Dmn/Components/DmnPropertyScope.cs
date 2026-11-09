using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A typed property-edit context bound to one source, selection, and revision.</summary>
public sealed class DmnPropertyScope
{
    /// <summary>Captures an existing semantic target and the session state that owns it.</summary>
    public DmnPropertyScope(DmnEditorSession session, DmnElementHandle element)
    {
        ArgumentNullException.ThrowIfNull(session);
        var guard = session.CaptureGuard();
        if (DmnModelTraversal.SemanticNodes(session.Document).Count(node => node.Handle == element) != 1)
        {
            throw new ArgumentException("The property target must be an unambiguous semantic node in the session.", nameof(element));
        }

        if (!session.IsCurrent(guard))
        {
            throw new InvalidOperationException("The editing session changed while the property scope was captured.");
        }

        Session = session;
        Element = element;
        Guard = guard;
    }

    /// <summary>The owning typed editor session.</summary>
    public DmnEditorSession Session { get; }

    /// <summary>The source-addressable semantic property target.</summary>
    public DmnElementHandle Element { get; }

    /// <summary>The state captured when this property context was created.</summary>
    public DmnSessionGuard Guard { get; }

    /// <summary>Whether this scope still belongs to the current session state.</summary>
    public bool IsCurrent => Session.IsCurrent(Guard);

    /// <summary>Commits an edit only while the captured source and selection remain current.</summary>
    public DmnEditResult Execute(IDmnEditCommand command) => Session.Execute(command, Guard);
}
