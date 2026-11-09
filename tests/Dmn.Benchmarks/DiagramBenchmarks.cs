using System.Text.Json;
using BenchmarkDotNet.Attributes;
using Hasseware.AspNetCore.Components.Dmn.Editing;
using Hasseware.AspNetCore.Components.Dmn.Model;
using Hasseware.AspNetCore.Components.Dmn.Model.Di;
using Hasseware.AspNetCore.Components.Dmn.Serialization;

namespace Hasseware.AspNetCore.Components.Dmn.Benchmarks;

/// <summary>Measures the managed cost of one DRD edit round trip: command commit, projection, and view payload.</summary>
[MemoryDiagnoser]
public class DiagramBenchmarks
{
    private DmnDocument _document = null!;
    private DmnDiagramView _view = null!;
    private DmnDiagramMoveShapeCommand _move = null!;

    [Params(50, 250, 500)]
    public int DecisionCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _document = DmnXmlReader.Read(SyntheticDrd.Create(DecisionCount)).Document;
        var diagram = _document.DiagramInterchange!.Diagrams[0];
        var shape = diagram.Elements.OfType<DmnShape>().First();
        var bounds = shape.Bounds!;
        _move = new DmnDiagramMoveShapeCommand(diagram.Handle, shape.Handle, bounds.X.GetValueOrDefault() + 10, bounds.Y.GetValueOrDefault());
        _view = DmnDiagramProjector.Project(_document).View;
    }

    [Benchmark]
    public DmnDiagramProjection Project() => DmnDiagramProjector.Project(_document);

    [Benchmark]
    public DmnEditResult MoveCommit() => _move.Apply(_document);

    [Benchmark]
    public DmnExportResult Export() => DmnXmlWriter.Write(_document);

    [Benchmark]
    public string SerializeView() => JsonSerializer.Serialize(_view, JsonSerializerOptions.Web);

    /// <summary>Prints the view payload size that every full canvas update sends across interop.</summary>
    public static void Report()
    {
        foreach (var count in new[] { 50, 250, 500 })
        {
            var document = DmnXmlReader.Read(SyntheticDrd.Create(count)).Document;
            var view = DmnDiagramProjector.Project(document).View;
            var json = JsonSerializer.SerializeToUtf8Bytes(view, JsonSerializerOptions.Web);
            Console.WriteLine($"{count} decisions: {view.Shapes.Length} shapes, {view.Edges.Length} edges, view payload {json.Length / 1024.0:F1} KiB");
        }
    }
}
