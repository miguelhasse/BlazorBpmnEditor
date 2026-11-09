namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>Metadata editable on a standard DRD element.</summary>
public enum DiagramElementProperty
{
    /// <summary>The name of a DRG node.</summary>
    Name,

    /// <summary>The DMN label.</summary>
    Label,

    /// <summary>The DMN description.</summary>
    Description,

    /// <summary>The name of a decision, input, business knowledge, or service variable.</summary>
    VariableName,

    /// <summary>The lexical type reference of such a variable.</summary>
    VariableType,

    /// <summary>The knowledge-source type text.</summary>
    KnowledgeSourceType,

    /// <summary>The knowledge-source location URI; it is not fetched.</summary>
    KnowledgeSourceLocation,

    /// <summary>The text of an annotation.</summary>
    AnnotationText,

    /// <summary>The annotation's text-format value.</summary>
    AnnotationFormat,

    /// <summary>The association direction: None, One, or Both.</summary>
    AssociationDirection,
}
