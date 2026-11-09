using Hasseware.AspNetCore.Components.Bpmn.Model;

namespace Bpmn.Demo.Shared;

/// <summary>A named notation sheet built from a hand-written model.</summary>
/// <param name="Title">Invariant sheet identifier used as the option value.</param>
/// <param name="TitleResourceKey">Resource key describing what the sheet shows.</param>
/// <param name="Build">Builds a fresh document when a sheet is selected.</param>
public sealed record GallerySheet(string Title, string TitleResourceKey, Func<BpmnDocument> Build);
