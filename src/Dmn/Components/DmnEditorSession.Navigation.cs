using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;

namespace Hasseware.AspNetCore.Components.Dmn;

public sealed partial class DmnEditorSession
{
    private DmnElementHandle? _drilledElement;

    /// <summary>The decision whose logic replaces the DRD view, or null while the DRD is shown.</summary>
    /// <remarks>Navigation is view state: it never changes the document, its revision, or captured guards.</remarks>
    public DmnElementHandle? DrilledElement { get { lock (_sync) return _drilledElement; } }

    /// <summary>The decision whose logic is open, resolved against the current document.</summary>
    public DmnDecision? DrilledDecision
    {
        get
        {
            lock (_sync) return _drilledElement is { } handle ? FindDecision(_document, handle) : null;
        }
    }

    /// <summary>Drills into a decision's logic, including in read-only mode where it remains inspectable.</summary>
    /// <param name="decision">The handle of a decision that occurs exactly once in the document.</param>
    /// <returns>False when the handle is missing, ambiguous, or not a decision; otherwise true.</returns>
    public bool OpenLogic(DmnElementHandle decision)
    {
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            ThrowIfDisposed();
            if (FindDecision(_document, decision) is null) return false;
            if (_drilledElement == decision) return true;
            _drilledElement = decision;
            _armedTool = null;
            changed = Change(DmnSessionChangeKind.Navigation);
        }

        Changed?.Invoke(this, changed);
        return true;
    }

    /// <summary>Returns from decision logic to the DRD.</summary>
    public void CloseLogic()
    {
        DmnSessionChangedEventArgs changed;
        lock (_sync)
        {
            if (_disposed || _drilledElement is null) return;
            _drilledElement = null;
            changed = Change(DmnSessionChangeKind.Navigation);
        }

        Changed?.Invoke(this, changed);
    }

    private void ClearMissingDrillDown()
    {
        if (_drilledElement is { } handle && FindDecision(_document, handle) is null) _drilledElement = null;
    }

    private static DmnDecision? FindDecision(DmnDocument document, DmnElementHandle handle)
    {
        var matches = DmnModelTraversal.SemanticNodes(document).Where(node => node.Handle == handle).Take(2).ToArray();
        return matches.Length == 1 ? matches[0] as DmnDecision : null;
    }
}
