namespace Hasseware.AspNetCore.Components.Bpmn.Serialization;

/// <summary>Whether XML Schema validation ran against the supplied schema set.</summary>
public enum BpmnSchemaValidationStatus
{
    /// <summary>No non-empty schema set was provided; XML Schema validation did not run.</summary>
    NotRun,

    /// <summary>The document passed the schema set the caller supplied.</summary>
    Passed,

    /// <summary>The document produced one or more errors against the supplied schema set.</summary>
    Failed,
}
