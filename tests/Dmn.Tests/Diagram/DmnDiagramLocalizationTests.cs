using System.Globalization;

using Bunit;

using Hasseware.AspNetCore.Components.Dmn.Resources;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Diagram;

public sealed class DmnDiagramLocalizationTests : BunitContext
{
    [Fact]
    public void LabelsUseHostTranslationsAndFallBackForMissingKeys()
    {
        var labels = DmnDiagramLabels.FromLocalizer(new TestLocalizer());

        Assert.Equal("Diagrama", labels.Diagram);
        Assert.Equal("Decisao", labels.Decision);
        Assert.Equal("Unknown relationship", labels.UnknownEdge);
    }

    [Fact]
    public void DiagramUsesRegisteredLocalizerForVisibleAndAccessibleText()
    {
        Services.AddSingleton<IStringLocalizer<DmnStrings>>(new TestLocalizer());
        var view = new DmnDiagramView
        {
            Shapes =
            [
                new DmnDiagramShape
                {
                    Key = "decision",
                    Kind = DmnDiagramShapeKind.Decision,
                    Name = "Approval",
                    Bounds = new DmnDiagramBounds(0, 0, 100, 50),
                },
            ],
        };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Diagram, view));

        Assert.Equal("Diagrama", diagram.Find("svg").GetAttribute("aria-label"));
        Assert.Equal("Decisao: Approval", diagram.Find("[data-dmn-key='decision']").GetAttribute("aria-label"));
    }

    [Fact]
    public void ExplicitLabelsOverrideRegisteredLocalizer()
    {
        Services.AddSingleton<IStringLocalizer<DmnStrings>>(new TestLocalizer());
        var labels = new DmnDiagramLabels { Empty = "Explicit empty message" };

        var diagram = Render<DmnDiagram>(parameters => parameters.Add(component => component.Labels, labels));

        Assert.Equal("Explicit empty message", diagram.Find("[role='status']").TextContent);
    }

    [Fact]
    public void ClearingExplicitLabelsRestoresRegisteredLocalizer()
    {
        Services.AddSingleton<IStringLocalizer<DmnStrings>>(new TestLocalizer());
        var view = new DmnDiagramView
        {
            Shapes = [new DmnDiagramShape { Key = "decision", Bounds = new DmnDiagramBounds(0, 0, 100, 50) }],
        };
        var labels = new DmnDiagramLabels { Diagram = "Explicit diagram" };
        var diagram = Render<DmnDiagram>(parameters => parameters
            .Add(component => component.Diagram, view)
            .Add(component => component.Labels, labels));

        diagram.Render(parameters => parameters.Add(component => component.Labels, null));

        Assert.Equal("Diagrama", diagram.Find("svg").GetAttribute("aria-label"));
    }

    private sealed class TestLocalizer : IStringLocalizer<DmnStrings>
    {
        private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal)
        {
            ["Diagram.Diagram"] = "Diagrama",
            ["Diagram.Decision"] = "Decisao",
        };

        public LocalizedString this[string name] => _values.TryGetValue(name, out var value)
            ? new LocalizedString(name, value)
            : new LocalizedString(name, name, resourceNotFound: true);

        public LocalizedString this[string name, params object[] arguments]
        {
            get
            {
                var value = this[name];
                return value.ResourceNotFound
                    ? value
                    : new LocalizedString(name, string.Format(CultureInfo.CurrentCulture, value.Value, arguments));
            }
        }

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
            _values.Select(pair => new LocalizedString(pair.Key, pair.Value));
    }
}
