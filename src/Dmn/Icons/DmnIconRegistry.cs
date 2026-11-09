using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hasseware.AspNetCore.Components.Dmn.Editing;

namespace Hasseware.AspNetCore.Components.Dmn.Icons;

/// <summary>One DMN notation glyph from the shared icon manifest.</summary>
/// <param name="IconId">Stable identifier.</param>
/// <param name="PathData">SVG path data in the manifest's 24x24 view box.</param>
/// <param name="Fill">One of <c>foreground</c> (filled font outline, no stroke), <c>surface</c>, or <c>none</c>.</param>
/// <param name="StrokeDasharray">Optional dash pattern.</param>
/// <param name="StrokeWidth">Optional stroke width; defaults to 1.5.</param>
public sealed record DmnIcon(
    string IconId,
    string PathData,
    string Fill,
    string? StrokeDasharray = null,
    double? StrokeWidth = null)
{
    /// <summary>Whether the glyph is filled with the shape surface color.</summary>
    [JsonIgnore]
    public bool IsFilled => string.Equals(Fill, "surface", StringComparison.Ordinal);
}

/// <summary>Which glyph renders which DMN construct.</summary>
/// <param name="Kind">One of <c>shape</c>, <c>edge</c>, or <c>logic</c>.</param>
/// <param name="Type">Enum member name of the corresponding DMN kind.</param>
/// <param name="IconId">The glyph to use.</param>
public sealed record DmnIconAssignment(string Kind, string Type, string IconId);

/// <summary>The shared DMN icon manifest with DMN paint defaults applied.</summary>
/// <param name="ManifestVersion">Manifest schema version.</param>
/// <param name="ViewBox">The view box every glyph is expressed in.</param>
/// <param name="Icons">Every glyph, in manifest order.</param>
/// <param name="Assignments">Notation-to-glyph assignments.</param>
public sealed record DmnIconManifest(
    string ManifestVersion,
    string ViewBox,
    IReadOnlyList<DmnIcon> Icons,
    IReadOnlyList<DmnIconAssignment> Assignments);

/// <summary>
/// Resolves DMN glyphs from <c>icons/dmn-icons.json</c>, the same file the canvas bundle imports, so the
/// stencil and the canvas draw the same notation.
/// </summary>
public sealed class DmnIconRegistry
{
    private const string ResourceName = "Hasseware.AspNetCore.Components.Dmn.dmn-icons.json";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<DmnIconRegistry> LazyDefault = new(Load, isThreadSafe: true);

    private readonly FrozenDictionary<string, DmnIcon> _icons;
    private readonly FrozenDictionary<string, string> _assignments;

    private DmnIconRegistry(DmnIconManifest manifest)
    {
        Manifest = manifest;
        _icons = manifest.Icons.ToFrozenDictionary(icon => icon.IconId, StringComparer.Ordinal);
        _assignments = manifest.Assignments.ToFrozenDictionary(
            assignment => $"{assignment.Kind}/{assignment.Type}",
            assignment => assignment.IconId,
            StringComparer.Ordinal);
    }

    /// <summary>The registry over the manifest embedded in this assembly.</summary>
    public static DmnIconRegistry Default => LazyDefault.Value;

    /// <summary>The manifest this registry was built from.</summary>
    public DmnIconManifest Manifest { get; }

    /// <summary>The SVG view box every glyph is expressed in.</summary>
    public string ViewBox => Manifest.ViewBox;

    /// <summary>Gets a glyph by id.</summary>
    public DmnIcon? Find(string iconId) => _icons.GetValueOrDefault(iconId);

    /// <summary>Glyph for a DRD shape kind.</summary>
    public DmnIcon? ForShape(DmnDiagramShapeKind kind) => Resolve("shape", kind.ToString());

    /// <summary>Glyph for a DRD edge kind.</summary>
    public DmnIcon? ForEdge(DmnDiagramEdgeKind kind) => Resolve("edge", kind.ToString());

    /// <summary>Glyph for a decision logic kind.</summary>
    public DmnIcon? ForLogic(DmnDecisionLogicKind kind) => Resolve("logic", kind.ToString());

    private DmnIcon? Resolve(string kind, string type) =>
        _assignments.TryGetValue($"{kind}/{type}", out var iconId) ? Find(iconId) : null;

    private static DmnIconRegistry Load()
    {
        using var stream = typeof(DmnIconRegistry).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded resource '{ResourceName}' was not found. The build did not embed icons/dmn-icons.json.");
        var data = JsonSerializer.Deserialize<ManifestData>(stream, SerializerOptions)
            ?? throw new InvalidOperationException("icons/dmn-icons.json is empty.");
        if (data.Icons.Count == 0 || string.IsNullOrEmpty(data.Icons[0].ViewBox) ||
            data.Icons.Any(icon => icon.ViewBox != data.Icons[0].ViewBox))
        {
            throw new InvalidOperationException("DMN icons must share one SVG view box.");
        }

        var manifest = new DmnIconManifest(
            data.ManifestVersion,
            data.Icons[0].ViewBox,
            data.Icons.Select(ToIcon).ToArray(),
            data.Assignments);
        return new DmnIconRegistry(manifest);
    }

    private static DmnIcon ToIcon(IconData icon) => icon switch
    {
        { UpstreamName: not null } => new(icon.IconId, icon.PathData, "foreground"),
        { IconId: "decision-service" } => new(icon.IconId, icon.PathData, "surface", StrokeWidth: 2),
        { IconId: "knowledge-requirement" or "authority-requirement" } => new(icon.IconId, icon.PathData, "none", "3 2"),
        { IconId: "association" } => new(icon.IconId, icon.PathData, "none", "1 2"),
        _ => new(icon.IconId, icon.PathData, "none"),
    };

    private sealed record ManifestData(
        string ManifestVersion,
        IReadOnlyList<IconData> Icons,
        IReadOnlyList<DmnIconAssignment> Assignments);

    private sealed record IconData(string IconId, string PathData, string ViewBox, string? UpstreamName);
}
