namespace Hasseware.AspNetCore.Components.Dmn.Validation;

/// <summary>Whether a particular expression was checked by a compatible validator.</summary>
public enum DmnExpressionValidationStatus
{
    /// <summary>No validation was performed.</summary>
    NotChecked,

    /// <summary>The validator accepted the expression in its advertised profile.</summary>
    Valid,

    /// <summary>The validator found at least one syntax error.</summary>
    Invalid,

    /// <summary>The validator does not support this language or expression kind.</summary>
    Unsupported,
}
