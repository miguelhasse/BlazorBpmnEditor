namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>The kind of an editable decision-table column.</summary>
public enum DmnTableColumnKind
{
    /// <summary>An input clause and its unary-test cells.</summary>
    Input,

    /// <summary>An output clause and its expression cells.</summary>
    Output,

    /// <summary>An annotation clause and its annotation cells.</summary>
    Annotation,
}
