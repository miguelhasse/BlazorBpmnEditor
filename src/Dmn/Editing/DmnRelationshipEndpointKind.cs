namespace Hasseware.AspNetCore.Components.Dmn.Editing;

/// <summary>A semantic DRD element or artifact that can be a relationship endpoint.</summary>
public enum DmnRelationshipEndpointKind
{
    /// <summary>An unknown or unsupported endpoint.</summary>
    Unknown,

    /// <summary>A decision.</summary>
    Decision,

    /// <summary>Input data.</summary>
    InputData,

    /// <summary>A business knowledge model.</summary>
    BusinessKnowledgeModel,

    /// <summary>A knowledge source.</summary>
    KnowledgeSource,

    /// <summary>A decision service.</summary>
    DecisionService,

    /// <summary>A text annotation artifact.</summary>
    TextAnnotation,

    /// <summary>Another known DMN element, such as a relationship, that can participate in an association.</summary>
    OtherDmnElement,
}
