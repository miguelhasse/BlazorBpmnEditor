using System.Text;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;
using DmnDiagramModel = Hasseware.AspNetCore.Components.Dmn.Model.Di.DmnDiagram;

namespace Hasseware.AspNetCore.Components.Dmn.Tests.Editing;

internal static class DiagramTestData
{
    internal const string ModelNamespace = "urn:diagram-tests";

    internal static DmnDocument Empty(params DmnDrgElement[] nodes) => new()
    {
        Definitions = new DmnDefinitions { Name = "DRD", Namespace = ModelNamespace },
        DrgElements = [.. nodes],
    };

    internal static DmnDocument WithDiagram(DmnDocument document, params DmnDiagramElement[] elements) =>
        document with { DiagramInterchange = new DmnDiagramInterchange { Diagrams = [new DmnDiagramModel { Elements = [.. elements] }] } };

    internal static DmnDocument Fixture(string name) =>
        DmnXmlReader.Read(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name)).AsMemory()).Document;

    internal static string Export(DmnDocument document)
    {
        var export = DmnXmlWriter.Write(document);
        Assert.True(export.Success, string.Join("; ", export.Diagnostics.Select(static item => item.Message)));
        return Encoding.UTF8.GetString(export.Bytes!);
    }

    internal static DmnQualifiedName Reference(string id) => new($"tns:{id}", ModelNamespace);
}
