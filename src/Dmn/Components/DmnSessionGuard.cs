namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>A captured source, revision, selection, and access state for guarded work.</summary>
/// <param name="SourceIdentity">Host-owned document identity.</param>
/// <param name="Generation">Changes on every reset, even when the host identity is unchanged.</param>
/// <param name="Revision">Monotonic session revision, independent of the host revision.</param>
/// <param name="Selection">Selection at capture time.</param>
/// <param name="IsReadOnly">Access mode at capture time.</param>
/// <param name="SourceRevision">Opaque host revision at capture time.</param>
/// <param name="StateVersion">Monotonic session-state version, including selection and access changes.</param>
public sealed record DmnSessionGuard(
    string SourceIdentity,
    Guid Generation,
    long Revision,
    DmnEditorSelection? Selection,
    bool IsReadOnly,
    string? SourceRevision,
    long StateVersion = 0);
