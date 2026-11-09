namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Standard DRD node and artifact notations.</summary>
public enum DmnDiagramShapeKind
{
    /// <summary>An unknown or unsupported element.</summary>
    Unknown,
    /// <summary>A decision.</summary>
    Decision,
    /// <summary>An input data element.</summary>
    InputData,
    /// <summary>A business knowledge model.</summary>
    BusinessKnowledgeModel,
    /// <summary>A knowledge source.</summary>
    KnowledgeSource,
    /// <summary>A decision service.</summary>
    DecisionService,
    /// <summary>A text annotation artifact.</summary>
    TextAnnotation,
}
