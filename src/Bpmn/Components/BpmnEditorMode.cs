using System.Text.Json.Serialization;

namespace Hasseware.AspNetCore.Components.Bpmn;

/// <summary>What an editor session is being used for.</summary>
/// <remarks>
/// A mode is a session-level switch, not a document property: it is never serialized, never
/// recorded in history and never makes the editor dirty.
/// </remarks>
[JsonConverter(typeof(JsonStringEnumConverter<BpmnEditorMode>))]
public enum BpmnEditorMode
{
    /// <summary>The document can be edited, subject to <c>IsReadOnly</c>. The default.</summary>
    Modeling,

    /// <summary>
    /// The document is being simulated. Every mutation surface is closed exactly as in read-only,
    /// while selection, navigation, zoom, inspection and execution overlays stay available.
    /// </summary>
    Simulation,
}
