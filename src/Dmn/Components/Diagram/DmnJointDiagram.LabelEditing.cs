using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn;

public partial class DmnJointDiagram
{
    private (DmnLabelEditRequest Request, DmnSessionGuard Guard)? _labelEdit;

    internal async Task LabelEditRequestedAsync(DmnLabelEditRequest request, DmnSessionGuard guard)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(guard);
        if (_disposed
            || EffectiveReadOnly
            || !Session.IsCurrent(guard)
            || !request.IsValid
            || !TryGetElementReference(request.Key, (DmnDiagramElementKind)request.ElementKind, out _))
        {
            await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The label edit target no longer exists."));
            return;
        }

        _labelEdit = (request, guard);
        await InvokeAsync(StateHasChanged);
    }

    private async Task CommitLabelEditAsync(string text)
    {
        if (_labelEdit is not { } labelEdit)
        {
            return;
        }

        _labelEdit = null;
        if (!string.Equals(text, labelEdit.Request.Text, StringComparison.Ordinal) && !Session.State.IsDisposed)
        {
            // Re-renders between opening and committing advance the guard; the edit still belongs to the same document.
            var current = Session.CaptureGuard();
            if (current.SourceIdentity == labelEdit.Guard.SourceIdentity && current.Generation == labelEdit.Guard.Generation)
            {
                await EditAsync(new DmnCanvasEdit { Kind = "rename", Keys = [labelEdit.Request.Key], Text = text }, current);
            }
            else
            {
                await CompleteAsync(DmnEditResult.Reject("DMN_STALE_STATE", "The diagram changed while its label was being edited."));
            }
        }

        await FocusAsync();
    }

    private async Task CancelLabelEditAsync()
    {
        if (_labelEdit is null)
        {
            return;
        }

        _labelEdit = null;
        await FocusAsync();
    }
}
