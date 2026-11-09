using System.Globalization;
using System.Resources;

using Hasseware.AspNetCore.Components.Dmn.Resources;

using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn;

/// <summary>Replaceable UI and accessibility strings shared by both editor kits.</summary>
public sealed record DmnDiagramLabels
{
    private static readonly ResourceManager Resources = new(typeof(DmnStrings));

    /// <summary>Creates labels from the built-in resources for the current UI culture.</summary>
    public DmnDiagramLabels()
        : this(ResourceText)
    {
    }

    private DmnDiagramLabels(Func<string, string> text)
    {
        Diagram = text(nameof(Diagram));
        Empty = text(nameof(Empty));
        NoGeometry = text(nameof(NoGeometry));
        MissingGeometryHeading = text(nameof(MissingGeometryHeading));
        ListedInputsHeading = text(nameof(ListedInputsHeading));
        ListedInputWithoutDecision = text(nameof(ListedInputWithoutDecision));
        ListedRequirement = text(nameof(ListedRequirement));
        MissingShapeGeometry = text(nameof(MissingShapeGeometry));
        MissingEdgeGeometry = text(nameof(MissingEdgeGeometry));
        InvalidDivider = text(nameof(InvalidDivider));
        MissingDivider = text(nameof(MissingDivider));
        InvalidLabelBounds = text(nameof(InvalidLabelBounds));
        Unnamed = text(nameof(Unnamed));
        Decision = text(nameof(Decision));
        InputData = text(nameof(InputData));
        BusinessKnowledgeModel = text(nameof(BusinessKnowledgeModel));
        KnowledgeSource = text(nameof(KnowledgeSource));
        DecisionService = text(nameof(DecisionService));
        Collapsed = text(nameof(Collapsed));
        TextAnnotation = text(nameof(TextAnnotation));
        UnknownShape = text(nameof(UnknownShape));
        InformationRequirement = text(nameof(InformationRequirement));
        KnowledgeRequirement = text(nameof(KnowledgeRequirement));
        AuthorityRequirement = text(nameof(AuthorityRequirement));
        Association = text(nameof(Association));
        UnknownEdge = text(nameof(UnknownEdge));
    }

    /// <summary>Default accessible diagram name.</summary>
    public string Diagram { get; init; }

    /// <summary>Message for a diagram without elements.</summary>
    public string Empty { get; init; }

    /// <summary>Message when no positioned elements are available.</summary>
    public string NoGeometry { get; init; }

    /// <summary>Heading for elements without usable geometry.</summary>
    public string MissingGeometryHeading { get; init; }

    /// <summary>Heading for listed inputs and their requirements.</summary>
    public string ListedInputsHeading { get; init; }

    /// <summary>Explanation when no requiring decision was supplied for a listed input.</summary>
    public string ListedInputWithoutDecision { get; init; }

    /// <summary>Explanation for a requirement represented by a listed input.</summary>
    public string ListedRequirement { get; init; }

    /// <summary>Explanation for missing or invalid shape bounds.</summary>
    public string MissingShapeGeometry { get; init; }

    /// <summary>Explanation for missing or invalid edge waypoints.</summary>
    public string MissingEdgeGeometry { get; init; }

    /// <summary>Explanation for an unusable decision-service divider.</summary>
    public string InvalidDivider { get; init; }

    /// <summary>Explanation for a required decision-service divider that was not supplied.</summary>
    public string MissingDivider { get; init; }

    /// <summary>Explanation for invalid label bounds.</summary>
    public string InvalidLabelBounds { get; init; }

    /// <summary>Fallback for an element without a name or ID.</summary>
    public string Unnamed { get; init; }

    /// <summary>Decision type name.</summary>
    public string Decision { get; init; }

    /// <summary>Input data type name.</summary>
    public string InputData { get; init; }

    /// <summary>Business knowledge model type name.</summary>
    public string BusinessKnowledgeModel { get; init; }

    /// <summary>Knowledge source type name.</summary>
    public string KnowledgeSource { get; init; }

    /// <summary>Decision service type name.</summary>
    public string DecisionService { get; init; }

    /// <summary>Accessible state for a collapsed decision service.</summary>
    public string Collapsed { get; init; }

    /// <summary>Text annotation type name.</summary>
    public string TextAnnotation { get; init; }


    /// <summary>Unknown shape type name.</summary>
    public string UnknownShape { get; init; }

    /// <summary>Information requirement type name.</summary>
    public string InformationRequirement { get; init; }

    /// <summary>Knowledge requirement type name.</summary>
    public string KnowledgeRequirement { get; init; }

    /// <summary>Authority requirement type name.</summary>
    public string AuthorityRequirement { get; init; }

    /// <summary>Association type name.</summary>
    public string Association { get; init; }

    /// <summary>Unknown relationship type name.</summary>
    public string UnknownEdge { get; init; }

    /// <summary>Uses host translations, falling back to built-in resources for missing keys.</summary>
    public static DmnDiagramLabels FromLocalizer(IStringLocalizer<DmnStrings> localizer)
    {
        ArgumentNullException.ThrowIfNull(localizer);
        return new DmnDiagramLabels(key =>
        {
            var localized = localizer[$"Diagram.{key}"];
            return localized.ResourceNotFound ? ResourceText(key) : localized.Value;
        });
    }

    private static string ResourceText(string key) =>
        Resources.GetString($"Diagram.{key}", CultureInfo.CurrentUICulture)
        ?? throw new MissingManifestResourceException($"The DMN diagram resource '{key}' is missing.");
}
