namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Editable input, output, or annotation clause metadata.</summary>
public enum DmnTableColumnProperty
{
    /// <summary>Input or output label.</summary>
    Label,

    /// <summary>Input or output description.</summary>
    Description,

    /// <summary>Output or annotation name.</summary>
    Name,

    /// <summary>Output type reference.</summary>
    TypeRef,

    /// <summary>Input expression text.</summary>
    InputExpressionText,

    /// <summary>Input expression type reference.</summary>
    InputExpressionTypeRef,

    /// <summary>Input expression language.</summary>
    InputExpressionLanguage,

    /// <summary>Allowed input or output values; null removes the optional value set.</summary>
    AllowedValuesText,

    /// <summary>Allowed-values type reference.</summary>
    AllowedValuesTypeRef,

    /// <summary>Allowed-values language.</summary>
    AllowedValuesLanguage,

    /// <summary>Default output expression; null removes the optional default.</summary>
    DefaultOutputText,

    /// <summary>Default output expression type reference.</summary>
    DefaultOutputTypeRef,

    /// <summary>Default output expression language.</summary>
    DefaultOutputLanguage,
}
