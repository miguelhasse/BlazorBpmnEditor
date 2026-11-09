namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Whether one configured validation check completed.</summary>
public enum DmnValidationCheckStatus
{
    /// <summary>The check completed; its findings may still include errors.</summary>
    Completed,

    /// <summary>The check was not run.</summary>
    NotChecked,

    /// <summary>The check does not support this language or structure.</summary>
    Unsupported,

    /// <summary>The check could not complete because its provider failed.</summary>
    Failed,
}
