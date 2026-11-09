namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A text draft and the session state captured before editing began.</summary>
/// <param name="Session">The session in which the draft began.</param>
/// <param name="Guard">The source, revision, selection, and access state at draft start.</param>
/// <param name="Value">The submitted text, preserved exactly.</param>
/// <param name="IsStale">Whether the control detected a change of editor access or session state.</param>
public sealed record DmnEditorFieldChange(
    DmnEditorSession Session,
    DmnSessionGuard Guard,
    string? Value,
    bool IsStale = false);
