namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Editable literal-expression or unary-test metadata.</summary>
public enum DmnExpressionProperty
{
    /// <summary>Exact expression text.</summary>
    Text,

    /// <summary>Optional type reference.</summary>
    TypeRef,

    /// <summary>Optional expression-language URI.</summary>
    ExpressionLanguage,
}
